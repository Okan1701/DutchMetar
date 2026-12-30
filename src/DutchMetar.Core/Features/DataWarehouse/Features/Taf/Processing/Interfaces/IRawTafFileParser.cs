namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;

/// <summary>
/// Parses raw KNMI TAF payloads into domain entities.
/// </summary>
public interface IRawTafFileParser
{
    /// <summary>
    /// Maps the supplied raw TAF payload to a populated TAF entity.
    /// </summary>
    /// <param name="rawTaf">The raw TAF content received from KNMI.</param>
    /// <param name="referenceDate">
    /// A date close to the moment the TAF was issued (e.g. the file creation time).
    /// TAF times only contain day/hour/minute, so month and year are inferred from this date.
    /// </param>
    /// <returns>The parsed TAF entity.</returns>
    Domain.Entities.Taf ParseRawTafToEntity(string rawTaf, DateTimeOffset referenceDate);
}