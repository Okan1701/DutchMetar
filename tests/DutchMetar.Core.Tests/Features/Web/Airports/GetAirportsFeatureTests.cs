using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Features.Web.Airports;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Options;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;
using DutchMetar.Core.Features.Web.Airports.Models;
using DutchMetar.Core.Helpers.Enums;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using AirportEntity = DutchMetar.Core.Domain.Entities.Airport;
using AirportSummaryModel = DutchMetar.Core.Features.Web.Airports.Models.Airport;

namespace DutchMetar.Core.Tests.Features.Web.Airports;

public class GetAirportsFeatureTests : TestsWithContext
{
    [Fact]
    public async Task GetAirportSummariesAsync_WithReports_ReturnsLatestMappedReports()
    {
        var airport = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        var olderIssuedAt = new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.Zero);
        var latestIssuedAt = olderIssuedAt.AddHours(1);
        var latestMetar = new Metar
        {
            Airport = airport,
            RawMetar = "LATEST METAR",
            IssuedAt = latestIssuedAt,
            LastUpdatedAt = latestIssuedAt.AddMinutes(2),
            IsAuto = true,
            IsCavok = false,
            IsCorrected = true,
            WindDirection = 240,
            WindSpeedKnots = 12,
            WindSpeedGustsKnots = 20,
            NoCloudsDetected = false,
            VisibilityMeters = 6000,
            TemperatureCelsius = 15,
            DewpointCelsius = 10,
            AltimeterValue = 1013,
            Remarks = "remark",
            CloudLayers =
            [
                new MetarCloudLayer { Type = CloudLayerType.Overcast, Height = 900 },
                new MetarCloudLayer { Type = CloudLayerType.Few, Height = 300 }
            ]
        };
        Context.Airports.Add(airport);
        Context.Metars.AddRange(
            new Metar
            {
                Airport = airport,
                RawMetar = "OLDER METAR",
                IssuedAt = olderIssuedAt
            },
            latestMetar);
        Context.Tafs.AddRange(
            new Taf
            {
                Airport = airport,
                RawTaf = "OLDER TAF",
                IssuedAt = olderIssuedAt
            },
            new Taf
            {
                Airport = airport,
                RawTaf = "LATEST TAF",
                IssuedAt = latestIssuedAt,
                ValidFrom = latestIssuedAt,
                ValidTo = latestIssuedAt.AddHours(24),
                IsAmended = true,
                IsCorrected = false,
                IsNil = false,
                Forecasts =
                [
                    new TafForecast
                    {
                        Sequence = 2,
                        ForecastType = TafForecastType.Tempo,
                        ProbabilityPercent = 30,
                        ValidFrom = latestIssuedAt.AddHours(6),
                        ValidTo = latestIssuedAt.AddHours(9),
                        VisibilityMeters = 3000,
                        WeatherTokens = "RA"
                    },
                    new TafForecast
                    {
                        Sequence = 1,
                        IsHeaderSegment = true,
                        ForecastType = TafForecastType.None,
                        ValidFrom = latestIssuedAt,
                        ValidTo = latestIssuedAt.AddHours(24),
                        WindDirection = 240,
                        WindSpeedKnots = 12,
                        WindSpeedGustsKnots = 22,
                        VisibilityMeters = 9999,
                        CloudLayers =
                        [
                            new TafForecastCloudLayer
                                { Type = CloudLayerType.Broken, Height = 2500, IsCumulonimbus = true }
                        ]
                    }
                ]
            });
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var result = await CreateFeature().GetAirportSummariesAsync();

        var summary = Assert.Single(result.Airports);
        Assert.Equal("EHAM", summary.Icao);
        Assert.Equal("Schiphol", summary.Name);
        Assert.Equal("KNMI", summary.Source);
        Assert.True(summary.HasHistory);
        Assert.Equal(latestMetar.LastUpdatedAt, summary.LastUpdated);
        Assert.Equal(MetarMeteoCondition.Imc, summary.MeteoCondition);
        Assert.NotNull(summary.LatestWeather);
        Assert.Equal("LATEST METAR", summary.LatestWeather.RawMetar);
        Assert.Equal(latestIssuedAt, summary.LatestWeather.IssuedAt);
        Assert.True(summary.LatestWeather.IsAuto);
        Assert.False(summary.LatestWeather.IsCavok);
        Assert.True(summary.LatestWeather.IsCorrected);
        Assert.False(summary.LatestWeather.NoCloudsDetected);
        Assert.Equal(240, summary.LatestWeather.WindDirection);
        Assert.Equal(12, summary.LatestWeather.WindSpeedKnots);
        Assert.Equal(20, summary.LatestWeather.WindSpeedGustsKnots);
        Assert.Equal(6000, summary.LatestWeather.VisibilityMeters);
        Assert.Equal(15, summary.LatestWeather.TemperatureCelsius);
        Assert.Equal(10, summary.LatestWeather.DewpointCelsius);
        Assert.Equal(1013, summary.LatestWeather.AltimeterValue);
        Assert.Equal("remark", summary.LatestWeather.Remarks);
        Assert.Equal(
            new[] { (CloudLayerType.Overcast, 900), (CloudLayerType.Few, 300) },
            summary.LatestWeather.Ceilings.Select(x => (x.Type, x.Height)));
        Assert.NotNull(summary.LatestForecast);
        Assert.Equal("LATEST TAF", summary.LatestForecast.RawTaf);
        Assert.Equal(latestIssuedAt, summary.LatestForecast.IssuedAt);
        Assert.Equal(latestIssuedAt, summary.LatestForecast.ValidFrom);
        Assert.Equal(latestIssuedAt.AddHours(24), summary.LatestForecast.ValidTo);
        Assert.True(summary.LatestForecast.IsAmended);
        Assert.False(summary.LatestForecast.IsCorrected);
        Assert.False(summary.LatestForecast.IsNil);

        var forecasts = summary.LatestForecast.Forecasts.ToArray();
        Assert.Equal(2, forecasts.Length);
        Assert.True(forecasts[0].IsHeaderSegment);
        Assert.Equal(TafForecastType.None, forecasts[0].ForecastType);
        Assert.Equal(240, forecasts[0].WindDirection);
        Assert.Equal(12, forecasts[0].WindSpeedKnots);
        Assert.Equal(22, forecasts[0].WindSpeedGustsKnots);
        Assert.Equal(9999, forecasts[0].VisibilityMeters);
        var ceiling = Assert.Single(forecasts[0].Ceilings);
        Assert.Equal(CloudLayerType.Broken, ceiling.Type);
        Assert.Equal(2500, ceiling.Height);
        Assert.True(ceiling.IsCumulonimbus);
        Assert.Equal(TafForecastType.Tempo, forecasts[1].ForecastType);
        Assert.Equal(30, forecasts[1].ProbabilityPercent);
        Assert.Equal("RA", forecasts[1].WeatherTokens);
        Assert.Empty(forecasts[1].Ceilings);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithoutMetars_ExcludesAirportAndLeavesForecastNull()
    {
        var airportWithMetar = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        var airportWithoutMetar = new AirportEntity { Icao = "EHRD", Name = "Rotterdam" };
        Context.Airports.AddRange(airportWithMetar, airportWithoutMetar);
        Context.Metars.Add(new Metar
        {
            Airport = airportWithMetar,
            RawMetar = "METAR",
            IssuedAt = DateTimeOffset.UtcNow
        });
        Context.Tafs.Add(new Taf
        {
            Airport = airportWithoutMetar,
            RawTaf = "TAF",
            IssuedAt = DateTimeOffset.UtcNow
        });
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var result = await CreateFeature().GetAirportSummariesAsync();

        var summary = Assert.Single(result.Airports);
        Assert.Equal("EHAM", summary.Icao);
        Assert.Null(summary.LatestForecast);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithTafWithoutIssueTime_UsesMinimumDate()
    {
        var airport = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        Context.Airports.Add(airport);
        Context.Metars.Add(new Metar
        {
            Airport = airport,
            RawMetar = "METAR",
            IssuedAt = DateTimeOffset.UtcNow
        });
        Context.Tafs.Add(new Taf { Airport = airport, RawTaf = "TAF", IssuedAt = null });
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var result = await CreateFeature().GetAirportSummariesAsync();

        Assert.Equal(DateTimeOffset.MinValue, Assert.Single(result.Airports).LatestForecast!.IssuedAt);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithMoreThanOneHundredAirports_ReturnsAtMostOneHundred()
    {
        for (var index = 0; index < 101; index++)
        {
            var airport = new AirportEntity { Icao = $"EH{index:00}", Name = $"Airport {index}" };
            Context.Airports.Add(airport);
            Context.Metars.Add(new Metar
            {
                Airport = airport,
                RawMetar = $"METAR {index}",
                IssuedAt = DateTimeOffset.UtcNow
            });
        }

        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        var result = await CreateFeature().GetAirportSummariesAsync();

        Assert.Equal(100, result.Airports.Count);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithCachedSummaries_ReturnsCachedWeatherAndForecast()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var airport = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        var issuedAt = new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.Zero);
        var metar = new Metar { Airport = airport, RawMetar = "EHAM METAR", IssuedAt = issuedAt };
        var taf = new Taf { Airport = airport, RawTaf = "EHAM TAF", IssuedAt = issuedAt };
        Context.Metars.Add(metar);
        Context.Tafs.Add(taf);
        await Context.SaveChangesAsync();
        var initialResult = await CreateFeature(cache).GetAirportSummariesAsync();
        Assert.NotEqual(Guid.Empty, initialResult.RequestId);

        metar.RawMetar = "UPDATED METAR";
        taf.RawTaf = "UPDATED TAF";
        await Context.SaveChangesAsync();

        var result = await CreateFeature(cache).GetAirportSummariesAsync();

        var summary = Assert.Single(result.Airports);
        Assert.Equal(initialResult.RequestId, result.RequestId);
        Assert.Equal("EHAM", summary.Icao);
        Assert.Equal("Schiphol", summary.Name);
        Assert.Equal("EHAM METAR", summary.LatestWeather!.RawMetar);
        Assert.Equal("EHAM TAF", summary.LatestForecast!.RawTaf);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetAirportSummariesAsync_WithCacheFailure_ReturnsDatabaseSummaries(bool readFails)
    {
        var cache = Substitute.For<IDistributedCache>();
        cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(readFails
                ? Task.FromException<byte[]?>(new InvalidOperationException("Cache unavailable"))
                : Task.FromResult<byte[]?>(null));
        cache.SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<DistributedCacheEntryOptions>(),
                Arg.Any<CancellationToken>())
            .Returns(readFails
                ? Task.CompletedTask
                : Task.FromException(new InvalidOperationException("Cache unavailable")));

        var airport = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        var issuedAt = new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.Zero);
        Context.Airports.Add(airport);
        Context.Metars.Add(new Metar { Airport = airport, RawMetar = "EHAM METAR", IssuedAt = issuedAt });
        await Context.SaveChangesAsync();

        var result = await CreateFeature(cache).GetAirportSummariesAsync();

        var summary = Assert.Single(result.Airports);
        Assert.Equal("EHAM", summary.Icao);
        Assert.Equal("EHAM METAR", summary.LatestWeather!.RawMetar);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithExternalSummaries_PrefersLocalAndCachesCombinedResult()
    {
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var external = Substitute.For<IAirportSummaryRepository>();
        var airport = new AirportEntity { Icao = "EHWO", Name = "Woensdrecht" };
        Context.Metars.Add(new Metar { Airport = airport, RawMetar = "LOCAL METAR", IssuedAt = DateTimeOffset.UtcNow });
        await Context.SaveChangesAsync();
        external.GetAirportSummariesAsync().Returns(
        [
            new AirportSummaryModel { Icao = "ehwo", Source = "AviationWeather.gov" },
            new AirportSummaryModel { Icao = "EHDL", Source = "AviationWeather.gov" }
        ]);
        var feature = CreateFeature(cache: cache, external: external, externalEnabled: true);

        var result = (await feature.GetAirportSummariesAsync()).Airports.ToArray();
        var cachedResult = await CreateFeature(cache: cache, external: external, externalEnabled: true)
            .GetAirportSummariesAsync();

        Assert.Equal(["EHDL", "EHWO"], result.Select(x => x.Icao));
        Assert.Equal(["EHDL", "EHWO"], cachedResult.Airports.Select(x => x.Icao));
        Assert.Equal("AviationWeather.gov", result[0].Source);
        Assert.False(result[0].HasHistory);
        Assert.Equal("KNMI", result[1].Source);
        Assert.True(result[1].HasHistory);
        Assert.Equal("LOCAL METAR", result[1].LatestWeather!.RawMetar);
        await external.Received(1).GetAirportSummariesAsync();
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WhenExternalDisabled_ReturnsOnlyLocalWithoutCallingSource()
    {
        var external = Substitute.For<IAirportSummaryRepository>();
        var airport = new AirportEntity { Icao = "EHAM", Name = "Schiphol" };
        Context.Metars.Add(new Metar { Airport = airport, RawMetar = "EHAM METAR", IssuedAt = DateTimeOffset.UtcNow });
        await Context.SaveChangesAsync();

        var result = await CreateFeature(external: external).GetAirportSummariesAsync();

        Assert.Equal("EHAM", Assert.Single(result.Airports).Icao);
        await external.DidNotReceive().GetAirportSummariesAsync();
    }

    private GetAirportsFeature CreateFeature(
        IDistributedCache? cache = null,
        IAirportSummaryRepository? external = null,
        bool externalEnabled = false)
    {
        cache ??= new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var airportSummaryRepository = external ?? Substitute.For<IAirportSummaryRepository>();
        if (external is null)
        {
            airportSummaryRepository.GetAirportSummariesAsync().Returns(Array.Empty<AirportSummaryModel>());
        }

        return new GetAirportsFeature(
            Context,
            cache,
            Substitute.For<ILogger<GetAirportsFeature>>(),
            airportSummaryRepository,
            Options.Create(new AviationWeatherApiOptions { Enabled = externalEnabled }));
    }
}
