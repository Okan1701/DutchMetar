using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

public class AviationWeatherCloud
{
    [JsonPropertyName("cover")]
    public string? Cover { get; set; }

    [JsonPropertyName("base")]
    public int? Base { get; set; }

    [JsonPropertyName("type")]
    public string? Type { get; set; }
}
