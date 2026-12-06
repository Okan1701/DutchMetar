using System.ComponentModel.DataAnnotations;
using DutchMetar.Core.Domain.Constants;
using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Domain.Entities;

public class TafForecast : Entity
{
    public int TafId { get; set; }

    public Taf? Taf { get; set; }

    public int Sequence { get; set; }

    public bool IsHeaderSegment { get; set; }

    public TafForecastType ForecastType { get; set; }

    public int? ProbabilityPercent { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsCavok { get; set; }

    public bool NoCloudsDetected { get; set; }

    public int? WindDirection { get; set; }

    public int? WindSpeedKnots { get; set; }

    public int? WindSpeedGustsKnots { get; set; }

    public int? VisibilityMeters { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? WeatherTokens { get; set; }

    public ICollection<TafForecastCloudLayer> CloudLayers { get; set; } = [];
}
