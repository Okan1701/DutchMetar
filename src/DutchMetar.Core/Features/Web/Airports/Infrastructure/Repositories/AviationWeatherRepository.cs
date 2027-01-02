using System.Text.Json;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Mappers;
using DutchMetar.Core.Features.Web.Airports.Models;
using DutchMetar.Core.Infrastructure.Cache;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;

public class AviationWeatherRepository : IAirportSummaryRepository
{
    private static readonly DistributedCacheEntryOptions CacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5)
    };

    private readonly IAviationWeatherClient _client;
    private readonly IDistributedCache _cache;
    private readonly AviationWeatherCacheLock _cacheLock;
    private readonly ILogger<AviationWeatherRepository> _logger;

    public AviationWeatherRepository(
        IAviationWeatherClient client,
        IDistributedCache cache,
        AviationWeatherCacheLock cacheLock,
        ILogger<AviationWeatherRepository> logger)
    {
        _client = client;
        _cache = cache;
        _cacheLock = cacheLock;
        _logger = logger;
    }

    public async Task<ICollection<Airport>> GetAirportSummariesAsync()
    {
        var cached = await _cache.TryGetJsonAsync<Airport[]>(CacheConstants.AirportAviationWeatherCacheKey, _logger);
        if (cached != null)
        {
            _logger.LogDebug("Using cached AviationWeather airport.");
            return cached;
        }

        _logger.LogDebug("AviationWeather airport cache miss; waiting for refresh lock.");
        await _cacheLock.Semaphore.WaitAsync();
        try
        {
            cached = await _cache.TryGetJsonAsync<Airport[]>(CacheConstants.AirportAviationWeatherCacheKey, _logger);
            if (cached != null)
            {
                _logger.LogDebug("Using AviationWeather airport cached by another request.");
                return cached;
            }

            _logger.LogDebug("AviationWeather airport cache is still empty; requesting API data.");
            try
            {
                var reports = await _client.GetMetarsAsync(Constants.AviationWeatherStationIcaos);
                var airports = reports
                    .Select(AviationWeatherMapper.Map)
                    .OrderByDescending(x => x.LatestWeather!.IssuedAt)
                    .DistinctBy(x => x.Icao, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(x => x.Icao, StringComparer.OrdinalIgnoreCase);

                var tafReports = await GetTafsOrEmptyAsync();
                foreach (var report in tafReports.OrderByDescending(x => x.IssueTime))
                {
                    try
                    {
                        if (string.IsNullOrWhiteSpace(report.Icao) ||
                            !airports.TryGetValue(report.Icao, out var airport) ||
                            airport.LatestForecast != null)
                        {
                            continue;
                        }

                        airport.LatestForecast = AviationWeatherMapper.Map(report);
                    }
                    catch (Exception ex) when (ex is JsonException or OverflowException)
                    {
                        _logger.LogWarning(ex, "Could not map AviationWeather TAF for station {Icao}.", report.Icao);
                    }
                }

                var summaries = airports.Values.ToArray();
                await _cache.TrySetJsonAsync(CacheConstants.AirportAviationWeatherCacheKey, summaries, CacheOptions, _logger);
                return summaries;
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or OverflowException)
            {
                _logger.LogWarning(ex, "Could not retrieve AviationWeather METARs.");
                return [];
            }
        }
        finally
        {
            _cacheLock.Semaphore.Release();
        }
    }

    private async Task<AviationWeatherTaf[]> GetTafsOrEmptyAsync()
    {
        try
        {
            return await _client.GetTafsAsync(Constants.AviationWeatherStationIcaos) ?? [];
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or OverflowException)
        {
            _logger.LogWarning(ex, "Could not retrieve AviationWeather TAFs; returning METAR summaries without forecasts.");
            return [];
        }
    }
}
