using System.Text.Json;
using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

public class AviationWeatherTafForecast
{
    [JsonPropertyName("timeFrom")]
    public long? ValidFrom { get; set; }

    [JsonPropertyName("timeTo")]
    public long? ValidTo { get; set; }

    [JsonPropertyName("fcstChange")]
    public string? ChangeIndicator { get; set; }

    [JsonPropertyName("probability")]
    public int? ProbabilityPercent { get; set; }

    [JsonPropertyName("wdir")]
    public JsonElement WindDirection { get; set; }

    [JsonPropertyName("wspd")]
    public int? WindSpeed { get; set; }

    [JsonPropertyName("wgst")]
    public int? WindGust { get; set; }

    [JsonPropertyName("visib")]
    public JsonElement Visibility { get; set; }

    [JsonPropertyName("wxString")]
    public string? WeatherTokens { get; set; }

    [JsonPropertyName("clouds")]
    public AviationWeatherCloud[]? Clouds { get; set; }
}