using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients.Contracts;

public class AviationWeatherCloud
{
    [JsonPropertyName("cover")]
    public string? Cover { get; set; }

    [JsonPropertyName("base")]
    public int? Base { get; set; }
}
