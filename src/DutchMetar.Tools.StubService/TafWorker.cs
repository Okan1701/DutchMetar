using DutchMetar.Tools.StubService.Services;

namespace DutchMetar.Tools.StubService;

public class TafWorker : BackgroundService
{
    private readonly ILogger<TafWorker> _logger;
    private readonly IServiceScopeFactory _serviceScopeFactory;
    private static readonly TimeSpan IterationDelay = TimeSpan.FromHours(6);

    public TafWorker(ILogger<TafWorker> logger, IServiceScopeFactory serviceScopeFactory)
    {
        _logger = logger;
        _serviceScopeFactory = serviceScopeFactory;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Stub TAF worker started at: {time}", DateTimeOffset.Now);

        while (!stoppingToken.IsCancellationRequested)
        {
            using var scope = _serviceScopeFactory.CreateScope();
            var tafService = scope.ServiceProvider.GetRequiredService<ITafStubDataService>();

            try
            {
                await tafService.GenerateTafReportForAllAirportsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An exception occurred during TAF worker iteration: {message}", ex.Message);
            }
            finally
            {
                _logger.LogInformation("TAF worker iteration finished at: {time}", DateTimeOffset.Now);
            }

            await Task.Delay(IterationDelay, stoppingToken);
        }
    }
}
