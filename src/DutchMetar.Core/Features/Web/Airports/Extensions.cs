using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Options;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;
using DutchMetar.Core.Features.Web.Airports.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DutchMetar.Core.Features.Web.Airports;

public static class Extensions
{
    public static void AddAirportsFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AviationWeatherApiOptions>(configuration.GetSection(nameof(AviationWeatherApiOptions)));
        services.AddScoped<IAirportSummaryRepository, AviationWeatherRepository>();
        services.AddSingleton<AviationWeatherCacheLock>();
        services.AddHttpClient<IAviationWeatherClient, AviationWeatherClient>(client =>
        {
            client.BaseAddress = new Uri("https://aviationweather.gov/");
        });
        services.AddScoped<IGetAirportsFeature, GetAirportsFeature>();
    }
}