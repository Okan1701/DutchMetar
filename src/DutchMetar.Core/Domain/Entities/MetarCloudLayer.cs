using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Domain.Entities;

public class MetarCloudLayer : Entity
{
    public int MetarId { get; set; }
    
    public Metar? Metar { get; set; }
    
    public required CloudLayerType Type { get; set; }
    
    public int Height { get; set; }
}