using System.Text.Json;
using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients.Contracts;

public class AviationWeatherMetar
{
    [JsonPropertyName("icaoId")]
    public string? Icao { get; set; }

    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("obsTime")]
    public long? ObservationTime { get; set; }

    [JsonPropertyName("receiptTime")]
    public DateTimeOffset? ReceiptTime { get; set; }

    [JsonPropertyName("rawOb")]
    public string? RawObservation { get; set; }

    [JsonPropertyName("temp")]
    public decimal? Temperature { get; set; }

    [JsonPropertyName("dewp")]
    public decimal? Dewpoint { get; set; }

    [JsonPropertyName("wdir")]
    public JsonElement WindDirection { get; set; }

    [JsonPropertyName("wspd")]
    public int? WindSpeed { get; set; }

    [JsonPropertyName("wgst")]
    public int? WindGust { get; set; }

    [JsonPropertyName("visib")]
    public JsonElement Visibility { get; set; }

    [JsonPropertyName("altim")]
    public decimal? Altimeter { get; set; }

    [JsonPropertyName("cover")]
    public string? Cover { get; set; }

    [JsonPropertyName("clouds")]
    public AviationWeatherCloud[]? Clouds { get; set; }
}
