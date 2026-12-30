using System.Globalization;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Exceptions;
using DutchMetar.Core.Features.Web.TafHistory.Interfaces;
using DutchMetar.Core.Features.Web.TafHistory.Models;
using DutchMetar.Core.Infrastructure.Cache;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.Web.TafHistory;

public class GetTafHistoryFeature : IGetTafHistoryFeature
{
    public const int DefaultPageSize = 50;

    private readonly DutchMetarContext _context;
    private readonly ILogger<GetTafHistoryFeature> _logger;
    private readonly IDistributedCache _cache;

    public GetTafHistoryFeature(ILogger<GetTafHistoryFeature> logger, DutchMetarContext context, IDistributedCache cache)
    {
        _logger = logger;
        _context = context;
        _cache = cache;
    }

    public async Task<GetTafHistoryResult> GetHistoryAsync(
        GetTafHistoryRequest request,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrieving TAF history for Airport {ICAO}", request.Icao);
        Validate(request);

        var normalizedIcao = request.Icao.ToUpperInvariant();
        var pageSize = request.PageSize ?? DefaultPageSize;
        var cacheKey = string.Format(CultureInfo.InvariantCulture, CacheConstants.TafHistoryCacheKey,
            normalizedIcao, request.Page, pageSize, request.StartDate, request.EndDate);
        var existingCache = await _cache.TryGetJsonAsync<GetTafHistoryResult>(cacheKey, _logger, cancellationToken);
        if (existingCache != null)
        {
            return existingCache;
        }

        var airport = await _context.Airports
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Icao == normalizedIcao, cancellationToken);

        if (airport == null)
        {
            throw new EntityNotFoundException(nameof(Airport), normalizedIcao);
        }

        var query = _context.Tafs
            .AsNoTracking()
            .Where(x => x.AirportId == airport.Id);

        if (request.StartDate.HasValue)
        {
            var startDate = new DateTimeOffset(
                request.StartDate.Value.Year,
                request.StartDate.Value.Month,
                request.StartDate.Value.Day,
                0,
                0,
                0,
                request.StartDate.Value.Offset);
            query = query.Where(x => x.IssuedAt >= startDate);
        }

        if (request.EndDate.HasValue)
        {
            var endDate = new DateTimeOffset(
                request.EndDate.Value.Year,
                request.EndDate.Value.Month,
                request.EndDate.Value.Day,
                23,
                59,
                59,
                request.EndDate.Value.Offset);
            query = query.Where(x => x.IssuedAt <= endDate);
        }

        var totalData = await query.CountAsync(cancellationToken);
        var tafData = await query
            .OrderByDescending(x => x.IssuedAt)
            .ThenByDescending(x => x.Id)
            .Skip(request.Page * pageSize)
            .Take(pageSize)
            .ToArrayAsync(cancellationToken);

        var result = new GetTafHistoryResult
        {
            Id = Guid.NewGuid(),
            Icao = airport.Icao,
            AirportName = airport.Name,
            CurrentPage = request.Page,
            MaxPages = totalData == 0 ? 0 : (int)Math.Ceiling(totalData / (double)pageSize),
            TotalItems = totalData,
            TafReports =
            [
                .. tafData.Select(x => new GetTafHistoryResultReport
                {
                    TafId = x.Id,
                    RawTaf = x.RawTaf,
                    IssuedAt = x.IssuedAt,
                    ValidFrom = x.ValidFrom,
                    ValidTo = x.ValidTo,
                    IsAmended = x.IsAmended,
                    IsCorrected = x.IsCorrected
                })
            ]
        };

        await _cache.TrySetJsonAsync(cacheKey, result, CacheConstants.DefaultCacheOptions, _logger, cancellationToken);
        return result;
    }

    private static void Validate(GetTafHistoryRequest request)
    {
        if (request.Page < 0)
        {
            throw new RequestValidationException("Page cannot be negative");
        }

        if (request.PageSize.GetValueOrDefault() <= 0)
        {
            throw new RequestValidationException("PageSize cannot be zero or negative");
        }

        if (string.IsNullOrWhiteSpace(request.Icao) || request.Icao.Length != 4)
        {
            throw new RequestValidationException("Invalid ICAO.");
        }
    }
}
