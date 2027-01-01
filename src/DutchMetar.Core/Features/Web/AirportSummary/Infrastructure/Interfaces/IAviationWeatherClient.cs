using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients.Contracts;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Interfaces;

public interface IAviationWeatherClient
{
    Task<AviationWeatherMetar[]> GetMetarsAsync();
}
