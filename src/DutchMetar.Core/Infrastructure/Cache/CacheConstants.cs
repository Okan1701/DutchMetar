using Microsoft.Extensions.Caching.Distributed;

namespace DutchMetar.Core.Infrastructure.Cache;

public class CacheConstants
{
    public const string AirportCacheKey = "Airport:v3";

    public const string AirportAviationWeatherCacheKey = "Airport:AviationWeather:v1";

    public const string AirportDayHistoryCacheKey = "Airport:DayHistory:v1:{0}:{1:yyyy_MM_dd}";

    public const string MetarHistoryCacheKey = "Metar:History:v1:{0}:{1}:{2}:{3:O}:{4:O}";

    public const string TafHistoryCacheKey = "Taf:History:v1:{0}:{1}:{2}:{3:O}:{4:O}";

    public readonly static DistributedCacheEntryOptions DefaultCacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = new TimeSpan(0, 1, 0)
    };
}