using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Domain.Entities;

public class TafForecastCloudLayer : Entity
{
    public int TafForecastId { get; set; }

    public TafForecast? TafForecast { get; set; }

    public CeilingType Type { get; set; }

    public int Height { get; set; }

    public bool IsCumulonimbus { get; set; }
}
