using System.Text.Json.Serialization;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

public class AviationWeatherErrorResponse
{
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
