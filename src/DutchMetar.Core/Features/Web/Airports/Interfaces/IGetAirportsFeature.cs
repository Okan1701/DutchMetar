namespace DutchMetar.Core.Features.Web.Airports.Interfaces;

public interface IGetAirportsFeature
{
    Task<Models.AirportsResult> GetAirportSummariesAsync();
}