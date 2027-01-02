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
                client.GetTafsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns(
                [
                        JsonSerializer.Deserialize<AviationWeatherTaf>(
                                """
                                {"icaoId":"EHWO","name":"Woensdrecht","issueTime":"2026-12-30T19:00:00Z",
                                 "validTimeFrom":1798657200,"validTimeTo":1798761600,
                                 "rawTAF":"TAF EHWO 301900Z 3020/3120 26010KT 9999 SCT020 TEMPO 3020/3102 5000 SHRA",
                                 "fcsts":[
                                     {"timeFrom":1798657200,"timeTo":1798700400,"fcstChange":null,"wdir":260,"wspd":10,"visib":"6+","clouds":[{"cover":"SCT","base":2000}]},
                                     {"timeFrom":1798657200,"timeTo":1798700400,"fcstChange":"TEMPO","probability":30,"wdir":300,"wspd":12,"visib":3.73,"wxString":"SHRA","clouds":[{"cover":"BKN","base":1000,"type":"CB"}]}
                                 ]}
                                """)!
                ]);
        var repository = CreateRepository(client, cache);

        var summary = Assert.Single(await repository.GetAirportSummariesAsync());
        var cached = Assert.Single(await repository.GetAirportSummariesAsync());

        Assert.Equal("EHWO", summary.Icao);
        Assert.Equal(summary.Icao, cached.Icao);
        Assert.Equal("AviationWeather.gov", summary.Source);
        Assert.False(summary.HasHistory);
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
        var forecast = summary.LatestForecast!;
        Assert.Equal("TAF EHWO 301900Z 3020/3120 26010KT 9999 SCT020 TEMPO 3020/3102 5000 SHRA", forecast.RawTaf);
        Assert.Equal(DateTimeOffset.Parse("2026-12-30T19:00:00Z"), forecast.IssuedAt);
        Assert.Equal(2, forecast.Forecasts.Count);
        var initialForecast = forecast.Forecasts.First();
        Assert.True(initialForecast.IsHeaderSegment);
        var tempoForecast = forecast.Forecasts.Last();
        Assert.Equal(TafForecastType.Tempo, tempoForecast.ForecastType);
        Assert.Equal(30, tempoForecast.ProbabilityPercent);
        Assert.Equal("SHRA", tempoForecast.WeatherTokens);
        Assert.Equal(CloudLayerType.Broken, Assert.Single(tempoForecast.Ceilings).Type);
        Assert.True(tempoForecast.Ceilings.Single().IsCumulonimbus);
        Assert.Equal(1000, tempoForecast.Ceilings.Single().Height);
        await client.Received(1).GetMetarsAsync(Arg.Is<IReadOnlyCollection<string>>(
            stations => stations.SequenceEqual(Constants.AviationWeatherStationIcaos)));
        await client.Received(1).GetTafsAsync(Arg.Is<IReadOnlyCollection<string>>(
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
    public async Task GetAirportSummariesAsync_WhenTafRequestFails_StillReturnsMetarSummaries()
    {
        var client = Substitute.For<IAviationWeatherClient>();
        client.GetMetarsAsync(Arg.Any<IReadOnlyCollection<string>>()).Returns(
            [new AviationWeatherMetar { Icao = "EHDL", RawObservation = "METAR EHDL", ObservationTime = 1798658700 }]);
        client.GetTafsAsync(Arg.Any<IReadOnlyCollection<string>>())
            .Returns<AviationWeatherTaf[]>(_ => throw new HttpRequestException("TAF service unavailable"));
        var cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

        var summary = Assert.Single(await CreateRepository(client, cache).GetAirportSummariesAsync());

        Assert.Equal("EHDL", summary.Icao);
        Assert.Equal("METAR EHDL", summary.LatestWeather!.RawMetar);
        Assert.Null(summary.LatestForecast);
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
        var api = new AviationWeatherClient(client, Substitute.For<ILogger<AviationWeatherClient>>());

        var result = await api.GetMetarsAsync(["KJFK", "KLAX"]);

        Assert.Empty(result);
        var query = handler.RequestUri!.Query;
        Assert.Contains("KJFK", query);
        Assert.Contains("KLAX", query);
        Assert.DoesNotContain("EHWO", query);
    }

    [Fact]
    public async Task GetTafsAsync_WithNoContent_RequestsTheTafEndpointForSelectedStations()
    {
        var handler = new StubHandler();
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://aviationweather.gov/") };
        var api = new AviationWeatherClient(client, Substitute.For<ILogger<AviationWeatherClient>>());

        var result = await api.GetTafsAsync(["EHAM", "EHWO"]);

        Assert.Empty(result);
        Assert.Contains("/api/data/taf", handler.RequestUri!.AbsolutePath);
        Assert.Contains("EHAM", handler.RequestUri.Query);
        Assert.Contains("EHWO", handler.RequestUri.Query);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadGateway, "{\"status\":\"error\",\"error\":\"upstream failed\"}", "upstream failed")]
    [InlineData(HttpStatusCode.BadGateway, "unparseable response", "unparseable response")]
    public async Task GetMetarsAsync_WithErrorResponse_LogsStatusCodeAndError(
        HttpStatusCode statusCode,
        string responseBody,
        string expectedError)
    {
        var handler = new StubHandler(statusCode, responseBody);
        using var client = new HttpClient(handler) { BaseAddress = new Uri("https://aviationweather.gov/") };
        var logger = new RecordingLogger<AviationWeatherClient>();
        var api = new AviationWeatherClient(client, logger);

        var exception = await Assert.ThrowsAsync<HttpRequestException>(() => api.GetMetarsAsync(["EHAM"]));

        Assert.Equal(statusCode, exception.StatusCode);
        var log = Assert.Single(logger.Messages);
        Assert.Contains(((int)statusCode).ToString(), log);
        Assert.Contains(expectedError, log);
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
        private readonly HttpStatusCode _statusCode;
        private readonly string? _responseBody;

        public StubHandler(
            HttpStatusCode statusCode = HttpStatusCode.NoContent,
            string? responseBody = null)
        {
            _statusCode = statusCode;
            _responseBody = responseBody;
        }

        public Uri? RequestUri { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestUri = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(_statusCode)
            {
                Content = _responseBody is null ? null : new StringContent(_responseBody)
            });
        }
    }

    private sealed class RecordingLogger<T> : ILogger<T>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
        }
    }
}
