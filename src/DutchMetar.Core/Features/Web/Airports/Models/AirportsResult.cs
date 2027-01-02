namespace DutchMetar.Core.Features.Web.Airports.Models;

public class AirportsResult
{
    public required Guid RequestId { get; set; }

    public required ICollection<Airport> Airports { get; set; }
}