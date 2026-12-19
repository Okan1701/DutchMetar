using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Exceptions;
using DutchMetar.Core.Features.Web.TafHistory;
using DutchMetar.Core.Features.Web.TafHistory.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DutchMetar.Core.Tests.Features.Web.TafHistory;

public class GetTafHistoryFeatureTests : TestsWithContext
{
    private readonly Airport _testAirport;
    private readonly GetTafHistoryFeature _feature;
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));

    public GetTafHistoryFeatureTests() : base()
    {
        _testAirport = new Airport
        {
            Icao = "EHXX",
            Name = "TEST"
        };

        Context.Airports.Add(_testAirport);
        Context.SaveChanges();

        _feature = new GetTafHistoryFeature(Substitute.For<ILogger<GetTafHistoryFeature>>(), Context, _cache);
    }

    [Fact]
    public async Task GetHistory_ExistingIcaoWithTafs_ReturnsPaginatedReportsIncludingUnissuedTaf()
    {
        Context.Tafs.AddRange(
            new Taf
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawTaf = "OLDER",
                IssuedAt = DateTimeOffset.UtcNow.AddHours(-1)
            },
            new Taf
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawTaf = "NEWER",
                IssuedAt = DateTimeOffset.UtcNow,
                ValidFrom = DateTimeOffset.UtcNow.AddHours(1),
                ValidTo = DateTimeOffset.UtcNow.AddHours(6),
                IsAmended = true,
                IsCorrected = false
            },
            new Taf
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawTaf = "NO ISSUE TIME",
                IssuedAt = null
            });
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetTafHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 0,
            PageSize = 2
        });

        Assert.Equal(_testAirport.Icao, result.Icao);
        Assert.Equal(_testAirport.Name, result.AirportName);
        Assert.Equal(0, result.CurrentPage);
        Assert.Equal(2, result.MaxPages);
        Assert.Equal(3, result.TotalItems);
        Assert.Equal(new[] { "NEWER", "OLDER" }, result.TafReports.Select(x => x.RawTaf));
        var latest = result.TafReports.First();
        Assert.True(latest.IsAmended);
        Assert.False(latest.IsCorrected);
        Assert.NotNull(latest.ValidFrom);
        Assert.NotNull(latest.ValidTo);
        Assert.Null((await _feature.GetHistoryAsync(new GetTafHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 1,
            PageSize = 2
        })).TafReports.Single().IssuedAt);
    }

    [Fact]
    public async Task GetHistory_DateRange_IncludesBoundaryDatesAndExcludesNullIssueTime()
    {
        var date = new DateTimeOffset(2026, 10, 4, 0, 0, 0, TimeSpan.Zero);
        Context.Tafs.AddRange(
            CreateTaf("BEFORE", date.AddTicks(-1)),
            CreateTaf("START", date),
            CreateTaf("END", date.AddHours(23).AddMinutes(59).AddSeconds(59)),
            CreateTaf("AFTER END", date.AddDays(1).AddTicks(-1)),
            CreateTaf("AFTER", date.AddDays(1)),
            CreateTaf("NULL", null));
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetTafHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 0,
            StartDate = date,
            EndDate = date
        });

        Assert.Equal(2, result.TotalItems);
        Assert.Equal(2, result.TafReports.Count);
        Assert.DoesNotContain(result.TafReports, x => x.RawTaf == "NULL");
        Assert.DoesNotContain(result.TafReports, x => x.RawTaf == "AFTER END");
    }

    [Fact]
    public async Task GetHistory_NonExistingIcao_ThrowsEntityNotFoundException()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _feature.GetHistoryAsync(new GetTafHistoryRequest
        {
            Icao = "XXXX",
            Page = 0
        }));
    }

    [Fact]
    public async Task GetHistoryAsync_WithCachedHistory_ReturnsCachedReportsForLowercaseIcao()
    {
        var taf = CreateTaf("EHXX TAF", null);
        Context.Tafs.Add(taf);
        await Context.SaveChangesAsync();
        var request = new GetTafHistoryRequest { Icao = _testAirport.Icao, Page = 0 };
        await _feature.GetHistoryAsync(request);

        taf.RawTaf = "UPDATED TAF";
        await Context.SaveChangesAsync();
        request.Icao = _testAirport.Icao.ToLowerInvariant();

        var result = await _feature.GetHistoryAsync(request);

        Assert.Equal(_testAirport.Icao, result.Icao);
        Assert.Equal(_testAirport.Name, result.AirportName);
        Assert.Equal(0, result.CurrentPage);
        Assert.Equal(1, result.MaxPages);
        Assert.Equal(1, result.TotalItems);
        var report = Assert.Single(result.TafReports);
        Assert.Equal(taf.Id, report.TafId);
        Assert.Null(report.IssuedAt);
        Assert.Equal("EHXX TAF", report.RawTaf);
    }

    [Theory]
    [InlineData("Airport", 1, 1, "EHRD TAF")]
    [InlineData("Page", 3, 1, "NEWER")]
    [InlineData("PageSize", 3, 2, "LATEST")]
    [InlineData("StartDate", 2, 1, "LATEST")]
    [InlineData("EndDate", 1, 1, "OLDER")]
    [InlineData("StartOffset", 2, 1, "LATEST")]
    [InlineData("EndOffset", 2, 1, "NEWER")]
    public async Task GetHistoryAsync_WithDifferentRequest_ReturnsSeparateHistory(
        string changedParameter, int expectedTotal, int expectedCount, string expectedFirstReport)
    {
        var date = new DateTimeOffset(2026, 10, 4, 0, 0, 0, TimeSpan.Zero);
        Context.Tafs.AddRange(
            CreateTaf("OLDER", date.AddHours(10)),
            CreateTaf("NEWER", date.AddDays(1).AddHours(10)),
            CreateTaf("LATEST", date.AddDays(1).AddHours(23.5)),
            new Taf
            {
                Airport = new Airport { Icao = "EHRD", Name = "Rotterdam" },
                RawTaf = "EHRD TAF",
                IssuedAt = date.AddHours(10)
            });
        await Context.SaveChangesAsync();
        var request = new GetTafHistoryRequest
        {
            Icao = _testAirport.Icao, Page = 0, PageSize = 1, StartDate = date, EndDate = date.AddDays(1)
        };
        await _feature.GetHistoryAsync(request);

        switch (changedParameter)
        {
            case "Airport": request.Icao = "EHRD"; break;
            case "Page": request.Page = 1; break;
            case "PageSize": request.PageSize = 2; break;
            case "StartDate": request.StartDate = date.AddDays(1); break;
            case "EndDate": request.EndDate = date; break;
            case "StartOffset":
                request.StartDate = new DateTimeOffset(date.DateTime, TimeSpan.FromHours(-12));
                break;
            case "EndOffset":
                request.EndDate = new DateTimeOffset(date.AddDays(1).DateTime, TimeSpan.FromHours(1));
                break;
        }

        var result = await _feature.GetHistoryAsync(request);

        Assert.Equal(request.Icao, result.Icao);
        Assert.Equal(request.Page, result.CurrentPage);
        Assert.Equal(expectedTotal, result.TotalItems);
        Assert.Equal(expectedCount, result.TafReports.Count);
        Assert.Equal(expectedFirstReport, result.TafReports.First().RawTaf);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GetHistoryAsync_WithCacheFailure_ReturnsDatabaseHistory(bool readFails)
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
        var feature = new GetTafHistoryFeature(
            Substitute.For<ILogger<GetTafHistoryFeature>>(), Context, cache);
        Context.Tafs.Add(CreateTaf("EHXX TAF", null));
        await Context.SaveChangesAsync();

        var result = await feature.GetHistoryAsync(new GetTafHistoryRequest
        {
            Icao = _testAirport.Icao, Page = 0
        });

        Assert.Equal("EHXX TAF", Assert.Single(result.TafReports).RawTaf);
    }

    private Taf CreateTaf(string rawTaf, DateTimeOffset? issuedAt)
    {
        return new Taf
        {
            AirportId = _testAirport.Id,
            Airport = _testAirport,
            RawTaf = rawTaf,
            IssuedAt = issuedAt
        };
    }
}
