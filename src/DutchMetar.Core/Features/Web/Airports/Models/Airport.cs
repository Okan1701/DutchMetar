using DutchMetar.Core.Helpers.Enums;

namespace DutchMetar.Core.Features.Web.Airports.Models;

public class Airport
{
    public required string Icao { get; set; }

    public string? Name { get; set; }

    public string Source { get; set; } = string.Empty;

    public bool HasHistory { get; set; }

    public DateTimeOffset LastUpdated { get; set; } = DateTimeOffset.MinValue;

    public AirportCurrentMetar? LatestWeather { get; set; }

    public AirportForecast? LatestForecast { get; set; }

    public MetarMeteoCondition MeteoCondition { get; set; } = MetarMeteoCondition.None;
}