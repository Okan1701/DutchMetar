using DutchMetar.Core.Features.Web.AirportSummary.Models;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Interfaces;

public interface IAviationWeatherRepository
{
    Task<ICollection<SingleAirportSummary>> GetAirportSummariesAsync();
}
