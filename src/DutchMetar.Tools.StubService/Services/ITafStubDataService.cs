namespace DutchMetar.Tools.StubService.Services;

public interface ITafStubDataService
{
    Task GenerateTafReportForAllAirportsAsync(CancellationToken cancellationToken);
}

