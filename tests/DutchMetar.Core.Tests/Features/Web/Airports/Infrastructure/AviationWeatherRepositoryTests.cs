using System.Net;
using System.Text.Json;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Features.Web.Airports;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;
using DutchMetar.Core.Helpers.Enums;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace DutchMetar.Core.Tests.Features.Web.Airports.Infrastructure;

public class AviationWeatherRepositoryTests
{
    [Fact]
    public async Task GetAirportSummariesAsync_WithDecodedReports_MapsLatestAndCachesResults()
    {
        var client = Substitute.For<IAviationWeatherClient>();
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var report = JsonSerializer.Deserialize<AviationWeatherMetar>(
            """
            {"icaoId":"EHWO","name":"Woensdrecht","obsTime":1798658700,
             "receiptTime":"2026-12-30T19:30:31Z","rawOb":"METAR EHWO AUTO CAVOK",
             "temp":7.6,"dewp":5.2,"wdir":"VRB","wspd":9,"wgst":14,
             "visib":"6+","altim":997.6,"cover":"BKN","clouds":[{"cover":"BKN","base":900}]}
            """)!;
        client.GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns(
        [
            new AviationWeatherMetar { Icao = "ehwo", RawObservation = "OLDER", ObservationTime = report.ObservationTime - 3600 },
            report
        ]);
        var repository = CreateRepository(client, cache);

        var summary = Assert.Single(await repository.GetAirportSummariesAsync());
        var cached = Assert.Single(await repository.GetAirportSummariesAsync());

        Assert.Equal("EHWO", summary.Icao);
        Assert.Equal(summary.Icao, cached.Icao);
        Assert.Equal("AviationWeather.gov", summary.Source);
        Assert.False(summary.HasHistory);
        Assert.Null(summary.LatestForecast);
        Assert.Equal(MetarMeteoCondition.Imc, summary.MeteoCondition);
        var weather = Assert.IsType<DutchMetar.Core.Features.Web.Airports.Models.AirportCurrentMetar>(summary.LatestWeather);
        Assert.Equal("METAR EHWO AUTO CAVOK", weather.RawMetar);
        Assert.False(weather.IsAuto);
        Assert.False(weather.IsCavok);
        Assert.Null(weather.WindDirection);
        Assert.Equal(9, weather.WindSpeedKnots);
        Assert.Equal(14, weather.WindSpeedGustsKnots);
        Assert.Null(weather.VisibilityMeters);
        Assert.Equal(8, weather.TemperatureCelsius);
        Assert.Equal(5, weather.DewpointCelsius);
        Assert.Equal(998, weather.AltimeterValue);
        Assert.Equal(CloudLayerType.Broken, Assert.Single(weather.Ceilings).Type);
        Assert.Equal(900, Assert.Single(weather.Ceilings).Height);
        await client.Received(1).GetMetarsAsync(Arg.Is<IReadOnlyCollection<string>>(
            stations => stations.SequenceEqual(Constants.AviationWeatherStationIcaos)));
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithConcurrentCacheMisses_CoalescesRequests()
    {
        var client = Substitute.For<IAviationWeatherClient>();
        var pending = new TaskCompletionSource<AviationWeatherMetar[]>(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns(_ =>
        {
            started.TrySetResult(true);
            return pending.Task;
        });
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        var repository = CreateRepository(client, cache);

        var first = repository.GetAirportSummariesAsync();
        await started.Task;
        var second = repository.GetAirportSummariesAsync();
        pending.SetResult([]);
        await Task.WhenAll(first, second);

        await client.Received(1).GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>());
    }

    [Fact]
    public async Task GetAirportSummariesAsync_WithNumericVisibility_ConvertsMilesToMeters()
    {
        var client = Substitute.For<IAviationWeatherClient>();
        var report = JsonSerializer.Deserialize<AviationWeatherMetar>(
            """{"icaoId":"EHDL","obsTime":1798658700,"rawOb":"METAR EHDL","visib":2.5,"wdir":210}""")!;
        client.GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns([report]);
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

        var summary = Assert.Single(await CreateRepository(client, cache).GetAirportSummariesAsync());

        Assert.Equal(4023, summary.LatestWeather!.VisibilityMeters);
        Assert.Equal(210, summary.LatestWeather.WindDirection);
        Assert.Equal(MetarMeteoCondition.Imc, summary.MeteoCondition);
    }

    [Fact]
    public async Task GetAirportSummariesAsync_OnFailure_RetriesNextRequestAndCachesForFiveMinutes()
    {
        var client = Substitute.For<IAviationWeatherClient>();
        client.GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns(
            _ => throw new HttpRequestException("Service unavailable"),
            _ => Task.FromResult(Array.Empty<AviationWeatherMetar>()));
        var cache = Substitute.For<IDistributedCache>();
        cache.GetAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((byte[]?)null);
        DistributedCacheEntryOptions? options = null;
        cache.SetAsync(Arg.Any<string>(), Arg.Any<byte[]>(),
                Arg.Do<DistributedCacheEntryOptions>(x => options = x), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        var repository = CreateRepository(client, cache);

        Assert.Empty(await repository.GetAirportSummariesAsync());
        Assert.Null(options);
        Assert.Empty(await repository.GetAirportSummariesAsync());

        Assert.Equal(TimeSpan.FromMinutes(5), options!.AbsoluteExpirationRelativeToNow);
        await client.Received(2).GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>());
    }

    [Fact]
    public async Task GetMetarsAsync_WithNoContent_ReturnsEmptyAndUsesRequestedStations()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://aviationweather.gov/") };
        var api = new AviationWeatherClient(client);

        var result = await api.GetMetarsAsync(["KJFK", "KLAX"]);

        Assert.Empty(result);
        var query = handler.RequestUri!.Query;
        Assert.Contains("KJFK", query);
        Assert.Contains("KLAX", query);
        Assert.DoesNotContain("EHWO", query);
    }

    private static AviationWeatherRepository CreateRepository(
        IAviationWeatherClient client,
        IDistributedCache cache) =>
        new(
            client,
            cache,
            new AviationWeatherCacheLock(),
            Substitute.For<ILogger<AviationWeatherRepository>>());

    private sealed class StubHandler : HttpMessageHandler
    {
        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NoContent));
        }
    }
}
