using System;

namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.DataCheck;

public interface ITafDataCheckFeature
{
    /// <summary>
    /// Checks all stored TAF (and its child) entities and reprocesses them if required.
    /// </summary>
    Task CheckTafEntitiesAsync(CancellationToken cancellationToken = default);
}
