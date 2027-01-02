using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;

public class AviationWeatherClient : IAviationWeatherClient
{
    private readonly HttpClient _httpClient;

    public AviationWeatherClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<AviationWeatherMetar[]> GetMetarsAsync(IReadOnlyCollection<string> stationIcaos)
    {
        using var response = await _httpClient.GetAsync(
            $"api/data/metar?ids={Uri.EscapeDataString(string.Join(",", stationIcaos))}&format=json");
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AviationWeatherMetar[]>()
               ?? throw new JsonException("AviationWeather returned a null METAR response.");
    }
}
