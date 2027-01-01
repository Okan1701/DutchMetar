using DutchMetar.Core.Helpers.Enums;

namespace DutchMetar.Core.Features.Web.AirportSummary.Models;

public class SingleAirportSummary
{
    public required Guid Id { get; set; }

    public required string Icao  { get; set; }

    public string? Name { get; set; }

    public string Source { get; set; } = string.Empty;

    public bool HasHistory { get; set; }

    public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.MinValue;

    public AirportCurrentMetar? LatestWeather { get; set; }

    public AirportForecast? LatestForecast { get; set; }
    
    public DateTimeOffset LastIssuedMetarDate { get; set; }
    
    public bool IsAuto { get; set; }
    
    public bool IsCavok { get; set; }
    
    public bool IsCorrected { get; set; }

    public MetarMeteoCondition MeteoCondition { get; set; } = MetarMeteoCondition.None;
    
    public int? WindDirection { get; set; }
    
    public int? WindSpeedKnots { get; set; }
}