using System.Text.Json;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Interfaces;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Mappers;
using DutchMetar.Core.Features.Web.AirportSummary.Models;
using DutchMetar.Core.Infrastructure.Cache;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Repositories;

public class AviationWeatherRepository : IAviationWeatherRepository
{
    private const string CacheKey = "Airport:AviationWeather:v1";
    private static readonly DistributedCacheEntryOptions CacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(30)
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

    public async Task<ICollection<SingleAirportSummary>> GetAirportSummariesAsync()
    {
        var cached = await _cache.TryGetJsonAsync<SingleAirportSummary[]>(CacheKey, _logger);
        if (cached != null)
        {
            return cached;
        }

        await _cacheLock.Semaphore.WaitAsync();
        try
        {
            cached = await _cache.TryGetJsonAsync<SingleAirportSummary[]>(CacheKey, _logger);
            if (cached != null)
            {
                return cached;
            }

            try
            {
                var reports = await _client.GetMetarsAsync();
                var summaries = reports
                    .Select(AviationWeatherSummaryMapper.Map)
                    .OrderByDescending(x => x.LatestWeather!.IssuedAt)
                    .DistinctBy(x => x.Icao, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                await _cache.TrySetJsonAsync(CacheKey, summaries, CacheOptions, _logger);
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
}
