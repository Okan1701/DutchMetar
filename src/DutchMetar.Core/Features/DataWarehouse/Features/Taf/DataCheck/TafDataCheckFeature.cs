using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.DataCheck;

public class TafDataCheckFeature : ITafDataCheckFeature
{
    private readonly DutchMetarContext _context;
    private readonly IRawTafFileParser _tafFileParser;

    public TafDataCheckFeature(DutchMetarContext context, IRawTafFileParser tafFileParser)
    {
        _context = context;
        _tafFileParser = tafFileParser;
    }

    public async Task CheckTafEntitiesAsync(CancellationToken cancellationToken = default)
    {
        var tafs = await _context.Tafs
            .Where(taf => taf.IsReprocessingRequired)
            .Include(taf => taf.Forecasts)
            .ThenInclude(forecast => forecast.CloudLayers)
            .ToListAsync(cancellationToken);

        foreach (var taf in tafs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var parsedTaf = _tafFileParser.ParseRawTafToEntity(taf.RawTaf);

            taf.IssuedAt = parsedTaf.IssuedAt;
            taf.ValidFrom = parsedTaf.ValidFrom;
            taf.ValidTo = parsedTaf.ValidTo;
            taf.IsAmended = parsedTaf.IsAmended;
            taf.IsCorrected = parsedTaf.IsCorrected;
            taf.IsNil = parsedTaf.IsNil;

            taf.Forecasts.Clear();
            foreach (var forecast in parsedTaf.Forecasts)
            {
                taf.Forecasts.Add(forecast);
            }

            taf.IsReprocessingRequired = false;
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
