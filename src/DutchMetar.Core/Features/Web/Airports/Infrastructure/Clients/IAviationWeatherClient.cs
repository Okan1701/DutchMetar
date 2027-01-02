using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;

public interface IAviationWeatherClient
{
    Task<AviationWeatherMetar[]> GetMetarsAsync(IReadOnlyCollection<string> stationIcaos);

    Task<AviationWeatherTaf[]> GetTafsAsync(IReadOnlyCollection<string> stationIcaos);
}