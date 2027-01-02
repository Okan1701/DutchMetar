namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;

public class AviationWeatherCacheLock
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
