using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Features.Web.Airports.Models;

public class AirportMetarCeiling
{
    public CloudLayerType Type { get; set; }
    
    public int Height { get; set; }
}