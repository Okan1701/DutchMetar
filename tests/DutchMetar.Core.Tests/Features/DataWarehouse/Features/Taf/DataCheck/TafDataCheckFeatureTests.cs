using System.Diagnostics;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.DataCheck;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Exceptions;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using TafEntity = DutchMetar.Core.Domain.Entities.Taf;

namespace DutchMetar.Core.Tests.Features.DataWarehouse.Features.Taf.DataCheck;

public class TafDataCheckFeatureTests : TestsWithContext
{
    private readonly IRawTafFileParser _parser = Substitute.For<IRawTafFileParser>();

    [Fact]
    public async Task CheckTafEntitiesAsync_ReprocessesFlaggedTafsAndReplacesForecasts()
    {
        var airport = new Airport { Icao = "EHAM", Name = "Schiphol" };
        var oldForecast = new TafForecast
        {
            Sequence = 0,
            IsHeaderSegment = true,
            WeatherTokens = "RA",
            CloudLayers = [new TafForecastCloudLayer { Type = CloudLayerType.Broken, Height = 1000 }]
        };
        var taf = new TafEntity
        {
            Airport = airport,
            RawTaf = "original raw TAF",
            Source = "KNMI",
            SourceFileName = "taf.txt",
            IssuedAt = DateTimeOffset.UtcNow.AddDays(-1),
            ValidFrom = DateTimeOffset.UtcNow.AddDays(-1),
            ValidTo = DateTimeOffset.UtcNow,
            IsReprocessingRequired = true,
            Forecasts = [oldForecast]
        };
        var untouchedTaf = new TafEntity
        {
            Airport = airport,
            RawTaf = "untouched raw TAF",
            IsReprocessingRequired = false
        };
        Context.Tafs.AddRange(taf, untouchedTaf);
        await Context.SaveChangesAsync();

        var oldForecastId = oldForecast.Id;
        var oldCloudLayerId = oldForecast.CloudLayers.Single().Id;
        var newIssuedAt = DateTimeOffset.UtcNow;
        var newValidFrom = newIssuedAt.AddHours(1);
        var newValidTo = newValidFrom.AddHours(12);
        var parsedForecast = new TafForecast
        {
            Sequence = 0,
            IsHeaderSegment = true,
            ForecastType = TafForecastType.None,
            ValidFrom = newValidFrom,
            ValidTo = newValidTo,
            VisibilityMeters = 10000,
            WeatherTokens = "SHRA",
            CloudLayers = [new TafForecastCloudLayer { Type = CloudLayerType.Overcast, Height = 3000 }]
        };
        _parser.ParseRawTafToEntity("original raw TAF", taf.CreatedAt).Returns(new TafEntity
        {
            RawTaf = "normalized raw TAF",
            IssuedAt = newIssuedAt,
            ValidFrom = newValidFrom,
            ValidTo = newValidTo,
            IsAmended = true,
            IsCorrected = true,
            Forecasts = [parsedForecast]
        });

        var feature = new TafDataCheckFeature(Context, _parser, NullLogger<TafDataCheckFeature>.Instance);
        await feature.CheckTafEntitiesAsync();

        _parser.Received(1).ParseRawTafToEntity("original raw TAF", taf.CreatedAt);
        _parser.DidNotReceive().ParseRawTafToEntity("untouched raw TAF", Arg.Any<DateTimeOffset>());

        Context.ChangeTracker.Clear();
        var updatedTaf = await Context.Tafs
            .Include(x => x.Airport)
            .Include(x => x.Forecasts)
            .ThenInclude(x => x.CloudLayers)
            .SingleAsync(x => x.Id == taf.Id);
        Assert.Equal("original raw TAF", updatedTaf.RawTaf);
        Assert.Equal("KNMI", updatedTaf.Source);
        Assert.Equal("taf.txt", updatedTaf.SourceFileName);
        Assert.Equal(airport.Id, updatedTaf.AirportId);
        Assert.Equal(newIssuedAt, updatedTaf.IssuedAt);
        Assert.Equal(newValidFrom, updatedTaf.ValidFrom);
        Assert.Equal(newValidTo, updatedTaf.ValidTo);
        Assert.True(updatedTaf.IsAmended);
        Assert.True(updatedTaf.IsCorrected);
        Assert.False(updatedTaf.IsNil);
        Assert.False(updatedTaf.IsReprocessingRequired);

        var updatedForecast = Assert.Single(updatedTaf.Forecasts);
        Assert.Equal(10000, updatedForecast.VisibilityMeters);
        Assert.Equal("SHRA", updatedForecast.WeatherTokens);
        Assert.Equal(CloudLayerType.Overcast, Assert.Single(updatedForecast.CloudLayers).Type);
        Assert.False(await Context.TafForecasts.AnyAsync(x => x.Id == oldForecastId));
        Assert.False(await Context.TafForecastCloudLayers.AnyAsync(x => x.Id == oldCloudLayerId));

        var untouched = await Context.Tafs.SingleAsync(x => x.Id == untouchedTaf.Id);
        Assert.False(untouched.IsReprocessingRequired);
        Assert.Null(untouched.IssuedAt);
        Assert.Empty(untouched.Forecasts);
    }

    [Fact]
    public async Task CheckTafEntitiesAsync_MultipleBatches_ProcessesNewestFirstAndSavesEachBatch()
    {
        var issuedAt = new DateTimeOffset(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
        var tafs = Enumerable.Range(0, 10001)
            .Select(index => new TafEntity
            {
                RawTaf = $"TAF EHAM {index}",
                IssuedAt = issuedAt.AddMinutes(index),
                IsReprocessingRequired = true
            })
            .ToList();
        Context.Tafs.AddRange(tafs);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var processedCount = 0;
        var betweenBatches = new Stopwatch();
        _parser.ParseRawTafToEntity(Arg.Any<string>(), Arg.Any<DateTimeOffset>()).Returns(call =>
        {
            Assert.Equal(tafs[10000 - processedCount].RawTaf, call.Arg<string>());
            if (processedCount == 10000)
            {
                Assert.True(betweenBatches.Elapsed >= TimeSpan.FromSeconds(1));
                Assert.Equal(10000, Context.Tafs.AsNoTracking().Count(taf => !taf.IsReprocessingRequired));
                Assert.Single(Context.ChangeTracker.Entries<TafEntity>());
            }

            processedCount++;
            if (processedCount == 10000)
            {
                betweenBatches.Start();
            }

            return new TafEntity { RawTaf = call.Arg<string>() };
        });

        var feature = new TafDataCheckFeature(Context, _parser, NullLogger<TafDataCheckFeature>.Instance);
        await feature.CheckTafEntitiesAsync();

        Assert.Equal(10001, processedCount);
        Assert.False(await Context.Tafs.AnyAsync(taf => taf.IsReprocessingRequired));
        Assert.Empty(Context.ChangeTracker.Entries());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CheckTafEntitiesAsync_WhenCancelled_StopsProcessingAndKeepsUnsavedTafsFlagged(bool cancelBeforeStart)
    {
        Context.Tafs.AddRange(
            new TafEntity { RawTaf = "TAF EHAM", IsReprocessingRequired = true },
            new TafEntity { RawTaf = "TAF EHRD", IsReprocessingRequired = true });
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        using var cancellation = new CancellationTokenSource();
        if (cancelBeforeStart)
        {
            cancellation.Cancel();
        }

        _parser.ParseRawTafToEntity(Arg.Any<string>(), Arg.Any<DateTimeOffset>()).Returns(call =>
        {
            cancellation.Cancel();
            return new TafEntity { RawTaf = call.Arg<string>() };
        });

        var feature = new TafDataCheckFeature(Context, _parser, NullLogger<TafDataCheckFeature>.Instance);

        if (cancelBeforeStart)
        {
            await feature.CheckTafEntitiesAsync(cancellation.Token);
        }
        else
        {
            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => feature.CheckTafEntitiesAsync(cancellation.Token));
        }

        _parser.Received(cancelBeforeStart ? 0 : 1).ParseRawTafToEntity(Arg.Any<string>(), Arg.Any<DateTimeOffset>());
        Context.ChangeTracker.Clear();
        Assert.All(await Context.Tafs.ToListAsync(), taf => Assert.True(taf.IsReprocessingRequired));
    }

    [Fact]
    public async Task CheckTafEntitiesAsync_WhenParsingFails_PropagatesErrorAndKeepsTafFlagged()
    {
        var taf = new TafEntity { RawTaf = "invalid raw TAF", IsReprocessingRequired = true };
        Context.Tafs.Add(taf);
        await Context.SaveChangesAsync();
        _parser.ParseRawTafToEntity("invalid raw TAF", Arg.Any<DateTimeOffset>())
            .Returns(_ => throw new TafParsingException("invalid TAF"));

        var feature = new TafDataCheckFeature(Context, _parser, NullLogger<TafDataCheckFeature>.Instance);

        await Assert.ThrowsAsync<TafParsingException>(() => feature.CheckTafEntitiesAsync());

        Assert.True(taf.IsReprocessingRequired);
        _parser.Received(1).ParseRawTafToEntity("invalid raw TAF", Arg.Any<DateTimeOffset>());
    }
}
