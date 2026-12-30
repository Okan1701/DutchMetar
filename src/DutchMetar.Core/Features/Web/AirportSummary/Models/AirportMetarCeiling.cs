using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Features.Web.AirportSummary.Models;

public class AirportMetarCeiling
{
    public CloudLayerType Type { get; set; }
    
    public int Height { get; set; }
}