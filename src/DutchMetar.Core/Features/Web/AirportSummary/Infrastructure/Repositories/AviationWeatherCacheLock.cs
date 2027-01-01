namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Repositories;

public class AviationWeatherCacheLock
{
    public SemaphoreSlim Semaphore { get; } = new(1, 1);
}
