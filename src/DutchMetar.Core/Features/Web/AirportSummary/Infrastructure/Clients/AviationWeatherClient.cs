using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Interfaces;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients.Contracts;

namespace DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients;

public class AviationWeatherClient : IAviationWeatherClient
{
    private static readonly string[] StationIcaos =
    [
        "EHAK", "EHDB", "EHDL", "EHDV", "EHEH", "EHFD", "EHFS", "EHFZ", "EHGR",
        "EHHW", "EHJA", "EHJR", "EHKD", "EHKV", "EHLW", "EHMA", "EHMG", "EHPG",
        "EHQE", "EHQN", "EHQS", "EHQW", "EHSA", "EHSB", "EHSC", "EHSG", "EHTW",
        "EHVB", "EHVK", "EHVL", "EHWO"
    ];

    private readonly HttpClient _httpClient;

    public AviationWeatherClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<AviationWeatherMetar[]> GetMetarsAsync()
    {
        using var response = await _httpClient.GetAsync(
            $"api/data/metar?ids={string.Join(",", StationIcaos)}&format=json");
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<AviationWeatherMetar[]>()
               ?? throw new JsonException("AviationWeather returned a null METAR response.");
    }
}
