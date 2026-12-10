using DutchMetar.Tools.StubService.Services;

namespace DutchMetar.Tools.StubService;

public class MetarWorker : BackgroundService
{
    private readonly ILogger<MetarWorker> _logger;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private static readonly TimeSpan IterationDelay = TimeSpan.FromMinutes(30);

    public MetarWorker(ILogger<MetarWorker> logger, IServiceScopeFactory serviceScopeFactory)
    {
        _logger = logger;
        _serviceScopeFactory = serviceScopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Stub METAR worker started at: {time}", DateTimeOffset.Now);

        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var metarService = scope.ServiceProvider.GetRequiredService<IMetarStubDataService>();

            try
            {
                await metarService.GenerateMetarReportForAllAirportsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An exception occurred during METAR worker iteration: {message}", ex.Message);
            }
            finally
            {
                _logger.LogInformation("METAR worker iteration finished at: {time}", DateTimeOffset.Now);
            }

            await Task.Delay(IterationDelay, stoppingToken);
        }
    }
}
