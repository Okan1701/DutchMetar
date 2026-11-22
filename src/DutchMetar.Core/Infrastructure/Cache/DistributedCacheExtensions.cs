using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Infrastructure.Cache;

public static class DistributedCacheExtensions
{
    /// <summary>
    /// Reads a JSON value from distributed cache and deserializes it to <typeparamref name="T"/>.
    /// </summary>
    /// <typeparam name="T">Reference type to deserialize.</typeparam>
    /// <param name="cache">Distributed cache instance.</param>
    /// <param name="key">Cache key.</param>
    /// <param name="logger">Logger used for warning logs when cache access fails.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The deserialized value, or <see langword="null"/> when the key is missing or when an exception occurs.</returns>
    public static async Task<T?> TryGetJsonAsync<T>(
        this IDistributedCache cache,
        string key,
        ILogger logger,
        CancellationToken cancellationToken = default)
        where T : class
    {
        try
        {
            var rawCache = await cache.GetStringAsync(key, cancellationToken);
            if (rawCache == null)
            {
                return null;
            }

            return JsonSerializer.Deserialize<T>(rawCache);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not read cache key {CacheKey} from distributed cache.", key);
            return null;
        }
    }

    /// <summary>
    /// Serializes <paramref name="value"/> as JSON and stores it in distributed cache.
    /// </summary>
    /// <typeparam name="T">Type of value to serialize.</typeparam>
    /// <param name="cache">Distributed cache instance.</param>
    /// <param name="key">Cache key.</param>
    /// <param name="value">Value to store.</param>
    /// <param name="options">Cache entry options.</param>
    /// <param name="logger">Logger used for warning logs when cache access fails.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <remarks>Exceptions are caught and logged; no exception is rethrown.</remarks>
    public static async Task TrySetJsonAsync<T>(
        this IDistributedCache cache,
        string key,
        T value,
        DistributedCacheEntryOptions options,
        ILogger logger,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var json = JsonSerializer.Serialize(value);
            await cache.SetStringAsync(key, json, options, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not write cache key {CacheKey} to distributed cache.", key);
        }
    }
}





