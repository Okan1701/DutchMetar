namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.DataCheck;

public interface ITafDataCheckFeature
{
    /// <summary>
    /// Checks all stored TAF (and its child entities) and reprocesses them if required.
    /// Processes newest-issued TAFs first in batches with a delay between batches.
    /// </summary>
    Task CheckTafEntitiesAsync(CancellationToken cancellationToken = default);
}
