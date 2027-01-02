using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;

public class AviationWeatherClient : IAviationWeatherClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<AviationWeatherClient> _logger;

    public AviationWeatherClient(HttpClient httpClient, ILogger<AviationWeatherClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public Task<AviationWeatherMetar[]> GetMetarsAsync(IReadOnlyCollection<string> stationIcaos) =>
        GetReportsAsync<AviationWeatherMetar>("metar", stationIcaos);

    public Task<AviationWeatherTaf[]> GetTafsAsync(IReadOnlyCollection<string> stationIcaos) =>
        GetReportsAsync<AviationWeatherTaf>("taf", stationIcaos);

    private async Task<TReport[]> GetReportsAsync<TReport>(
        string product,
        IReadOnlyCollection<string> stationIcaos)
    {
        using var response = await _httpClient.GetAsync(
            $"api/data/{product}?ids={Uri.EscapeDataString(string.Join(",", stationIcaos))}&format=json");
        if (response.StatusCode == HttpStatusCode.NoContent)
        {
            return [];
        }

        if (!response.IsSuccessStatusCode)
        {
            var responseBody = await response.Content.ReadAsStringAsync();
            AviationWeatherErrorResponse? errorResponse;
            try
            {
                errorResponse = JsonSerializer.Deserialize<AviationWeatherErrorResponse>(responseBody);
            }
            catch (JsonException)
            {
                errorResponse = null;
            }

            var error = string.IsNullOrWhiteSpace(errorResponse?.Error)
                ? responseBody
                : errorResponse.Error;
            _logger.LogError(
                "AviationWeather returned HTTP {StatusCode} for {Product}: {Error}",
                (int)response.StatusCode,
                product,
                error);
            response.EnsureSuccessStatusCode();
        }

        return await response.Content.ReadFromJsonAsync<TReport[]>()
               ?? throw new JsonException($"AviationWeather returned a null {product.ToUpperInvariant()} response.");
    }
}
