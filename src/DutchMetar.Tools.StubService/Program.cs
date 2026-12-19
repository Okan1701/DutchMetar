using DutchMetar.Core.Infrastructure;
using DutchMetar.Tools.StubService.Services;

namespace DutchMetar.Tools.StubService;

public class Program
{
    public static void Main(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);
        builder.Services.AddWindowsService();
        builder.Services.AddHostedService<MetarWorker>();
        builder.Services.AddHostedService<TafWorker>();
        builder.Services.AddDutchMetarDatabaseContext(builder.Configuration);
        builder.Services.AddScoped<IMetarStubDataService, MetarStubDataService>();
        builder.Services.AddScoped<ITafStubDataService, TafStubDataService>();

        var host = builder.Build();
        host.Run();
    }
}