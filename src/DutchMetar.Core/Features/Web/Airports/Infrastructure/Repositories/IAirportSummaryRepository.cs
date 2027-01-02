using DutchMetar.Core.Features.Web.Airports.Models;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;

public interface IAirportSummaryRepository
{
    Task<ICollection<Airport>> GetAirportSummariesAsync();
}