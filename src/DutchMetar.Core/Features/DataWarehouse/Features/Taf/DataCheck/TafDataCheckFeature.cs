using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.DataCheck;

public class TafDataCheckFeature : ITafDataCheckFeature
{
    private readonly DutchMetarContext _context;
    private readonly IRawTafFileParser _tafFileParser;
    private readonly ILogger<TafDataCheckFeature> _logger;

    public TafDataCheckFeature(DutchMetarContext context, IRawTafFileParser tafFileParser, ILogger<TafDataCheckFeature> logger)
    {
        _context = context;
        _tafFileParser = tafFileParser;
        _logger = logger;
    }

    public async Task CheckTafEntitiesAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Beginning TAF Data Check");
        const int batchSize = 10000;
        const int batchIntervalSeconds = 1;

        while (!cancellationToken.IsCancellationRequested)
        {
            var tafs = await _context.Tafs
                .Where(taf => taf.IsReprocessingRequired)
                .OrderByDescending(taf => taf.IssuedAt)
                .ThenByDescending(taf => taf.Id)
                .Take(batchSize)
                .Include(taf => taf.Forecasts)
                .ThenInclude(forecast => forecast.CloudLayers)
                .ToListAsync(cancellationToken);

            if (tafs.Count == 0)
            {
                _logger.LogDebug("No suitable TAFs found; finishing data check");
                return;
            }

            foreach (var taf in tafs)
            {
                _logger.LogTrace("TAF Data check: handling entity ID = {Id}", taf.Id);
                cancellationToken.ThrowIfCancellationRequested();
                var parsedTaf = _tafFileParser.ParseRawTafToEntity(taf.RawTaf, taf.CreatedAt);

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
            _context.ChangeTracker.Clear();
            await Task.Delay(TimeSpan.FromSeconds(batchIntervalSeconds), cancellationToken);
        }
    }
}
