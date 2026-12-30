using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Exceptions;
using DutchMetar.Core.Features.Web.MetarHistory;
using DutchMetar.Core.Features.Web.MetarHistory.Models;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DutchMetar.Core.Tests.Features.Web.MetarHistory;

public class GetMetarHistoryFeatureTests : TestsWithContext
{
    private readonly Airport _testAirport;
    private readonly GetMetarHistoryFeature _feature;
    private readonly MemoryDistributedCache _cache = new(Options.Create(new MemoryDistributedCacheOptions()));
    
    public GetMetarHistoryFeatureTests() : base()
    {
        _testAirport = new Airport
        {
            Icao = "EHXX",
            Name = "TEST"
        };
        
        Context.Airports.Add(_testAirport);
        Context.SaveChanges();

        _feature = new GetMetarHistoryFeature(Substitute.For<ILogger<GetMetarHistoryFeature>>(), Context, _cache);
    }

    [Fact]
    public async Task GetHistory_ExistingIcaoWithMetars_ReturnsResultWithMetar()
    {
        Context.Metars.Add(new Metar
        {
            AirportId = _testAirport.Id,
            Airport = _testAirport,
            RawMetar = "XYZ",
        });
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 0
        });

        Assert.NotNull(result);
        Assert.Equal(_testAirport.Icao, result.Icao);
        Assert.Equal(0, result.CurrentPage);
        Assert.Equal(1, result.MaxPages);
        Assert.Equal(1, result.TotalItems);
        Assert.Equal(_testAirport.Name, result.AirportName);
        Assert.Single(result.MetarReports);
        Assert.Equal("XYZ", result.MetarReports.First().RawMetar);
    }
    
    [Fact]
    public async Task GetHistory_ExistingIcaoWithMultiplePages_ReturnsPaginatedResult()
    {
        for (var i = 0; i < 101; i++)
        {
            Context.Metars.Add(new Metar
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawMetar = i.ToString(),
            });
        }
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            PageSize = 25,
            Page = 1
        });

        Assert.NotNull(result);
        Assert.Equal(_testAirport.Icao, result.Icao);
        Assert.Equal(1, result.CurrentPage);
        Assert.Equal(5, result.MaxPages);
        Assert.Equal(101, result.TotalItems);
        Assert.Equal(25, result.MetarReports.Count);
    }

    [Fact]
    public async Task GetHistory_ExistingIcaoWithSecondPage_ReturnsCorrectSubset()
    {
        for (var i = 0; i < 5; i++)
        {
            Context.Metars.Add(new Metar
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                IssuedAt = DateTimeOffset.UtcNow.AddMinutes(i),
                RawMetar = $"METAR-{i}"
            });
        }
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            PageSize = 2,
            Page = 1
        });

        Assert.Equal(1, result.CurrentPage);
        Assert.Equal(3, result.MaxPages);
        Assert.Equal(5, result.TotalItems);
        Assert.Equal(2, result.MetarReports.Count);
        Assert.Equal("METAR-2", result.MetarReports.First().RawMetar);
        Assert.Equal("METAR-1", result.MetarReports.Last().RawMetar);
    }

    [Fact]
    public async Task GetHistory_ExistingIcaoWithLastPartialPage_ReturnsRemainingItems()
    {
        for (var i = 0; i < 5; i++)
        {
            Context.Metars.Add(new Metar
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                IssuedAt = DateTimeOffset.UtcNow.AddMinutes(i),
                RawMetar = $"REPORT-{i}"
            });
        }
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            PageSize = 4,
            Page = 1
        });

        Assert.Equal(1, result.CurrentPage);
        Assert.Equal(2, result.MaxPages);
        Assert.Equal(5, result.TotalItems);
        Assert.Single(result.MetarReports);
        Assert.Equal("REPORT-0", result.MetarReports.First().RawMetar);
    }
    
    [Fact]
    public async Task GetHistory_NonExistingIcao_ThrowsEntityNotFoundException()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(async () => await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = "XXXX",
            Page = 1
        }));
    }
    
    [Fact]
    public async Task GetHistory_ExistingIcaoWithNoMetars_ReturnsEmptyResult()
    {
        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 1
        });

        Assert.NotNull(result);
        Assert.Empty(result.MetarReports);
    }

    [Fact]
    public async Task GetHistory_EndDate_IncludesReportsUpToEndOfSpecifiedSecond()
    {
        var date = new DateTimeOffset(2026, 10, 4, 0, 0, 0, TimeSpan.Zero);
        Context.Metars.AddRange(
            new Metar
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawMetar = "END OF END SECOND",
                IssuedAt = date.AddHours(23).AddMinutes(59).AddSeconds(59)
            },
            new Metar
            {
                AirportId = _testAirport.Id,
                Airport = _testAirport,
                RawMetar = "AFTER END SECOND",
                IssuedAt = date.AddDays(1).AddTicks(-1)
            });
        await Context.SaveChangesAsync();

        var result = await _feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao,
            Page = 0,
            EndDate = date
        });

        Assert.Single(result.MetarReports);
        Assert.Equal("END OF END SECOND", result.MetarReports.Single().RawMetar);
    }

    [Fact]
    public async Task GetHistoryAsync_WithCachedHistory_ReturnsCachedReportsForLowercaseIcao()
    {
        var metar = new Metar
        {
            Airport = _testAirport,
            RawMetar = "EHXX METAR",
            IssuedAt = new DateTimeOffset(2026, 10, 4, 10, 0, 0, TimeSpan.Zero)
        };
        Context.Metars.Add(metar);
        await Context.SaveChangesAsync();
        var request = new GetMetarHistoryRequest { Icao = _testAirport.Icao, Page = 0 };
        await _feature.GetHistoryAsync(request);

        metar.RawMetar = "UPDATED METAR";
        await Context.SaveChangesAsync();
        request.Icao = _testAirport.Icao.ToLowerInvariant();

        var result = await _feature.GetHistoryAsync(request);

        Assert.Equal(_testAirport.Icao, result.Icao);
        Assert.Equal(_testAirport.Name, result.AirportName);
        Assert.Equal(0, result.CurrentPage);
        Assert.Equal(1, result.MaxPages);
        Assert.Equal(1, result.TotalItems);
        var report = Assert.Single(result.MetarReports);
        Assert.Equal(metar.Id, report.MetarId);
        Assert.Equal(metar.IssuedAt, report.IssuedAt);
        Assert.Equal("EHXX METAR", report.RawMetar);
    }

    [Theory]
    [InlineData("Airport", 1, 1, "EHRD METAR")]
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
        Context.Metars.AddRange(
            new Metar { Airport = _testAirport, RawMetar = "OLDER", IssuedAt = date.AddHours(10) },
            new Metar { Airport = _testAirport, RawMetar = "NEWER", IssuedAt = date.AddDays(1).AddHours(10) },
            new Metar { Airport = _testAirport, RawMetar = "LATEST", IssuedAt = date.AddDays(1).AddHours(23.5) },
            new Metar
            {
                Airport = new Airport { Icao = "EHRD", Name = "Rotterdam" },
                RawMetar = "EHRD METAR",
                IssuedAt = date.AddHours(10)
            });
        await Context.SaveChangesAsync();
        var request = new GetMetarHistoryRequest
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
        Assert.Equal(expectedCount, result.MetarReports.Count);
        Assert.Equal(expectedFirstReport, result.MetarReports.First().RawMetar);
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
        var feature = new GetMetarHistoryFeature(
            Substitute.For<ILogger<GetMetarHistoryFeature>>(), Context, cache);
        Context.Metars.Add(new Metar { Airport = _testAirport, RawMetar = "EHXX METAR" });
        await Context.SaveChangesAsync();

        var result = await feature.GetHistoryAsync(new GetMetarHistoryRequest
        {
            Icao = _testAirport.Icao, Page = 0
        });

        Assert.Equal("EHXX METAR", Assert.Single(result.MetarReports).RawMetar);
    }
}