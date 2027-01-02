using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

public class AviationWeatherTaf
{
    [JsonPropertyName("icaoId")]
    public string? Icao { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("issueTime")]
    public DateTimeOffset? IssueTime { get; set; }

    [JsonPropertyName("validTimeFrom")]
    public long? ValidTimeFrom { get; set; }

    [JsonPropertyName("validTimeTo")]
    public long? ValidTimeTo { get; set; }

    [JsonPropertyName("rawTAF")]
    public string? RawTaf { get; set; }

    [JsonPropertyName("fcsts")]
    public AviationWeatherTafForecast[]? Forecasts { get; set; }
}