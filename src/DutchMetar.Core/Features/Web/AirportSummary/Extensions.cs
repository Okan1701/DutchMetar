using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Clients;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Interfaces;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Options;
using DutchMetar.Core.Features.Web.AirportSummary.Infrastructure.Repositories;
using DutchMetar.Core.Features.Web.AirportSummary.Interfaces;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DutchMetar.Core.Features.Web.AirportSummary;

public static class Extensions
{
    public static void AddAirportSummaryFeature(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AviationWeatherApiOptions>(configuration.GetSection(nameof(AviationWeatherApiOptions)));
        services.AddScoped<IAviationWeatherRepository, AviationWeatherRepository>();
        services.AddSingleton<AviationWeatherCacheLock>();
        services.AddHttpClient<IAviationWeatherClient, AviationWeatherClient>(client =>
        {
            client.BaseAddress = new Uri("https://aviationweather.gov/");
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DutchMetar/1.0");
        });
        services.AddScoped<IGetAirportSummariesFeature, GetAirportSummariesFeature>();
    }
}