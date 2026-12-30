using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Features.Web.AirportSummary.Models;

public class AirportForecastDetail
{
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

    public string? WeatherTokens { get; set; }

    public ICollection<AirportForecastCeiling> Ceilings { get; set; } = [];
}
