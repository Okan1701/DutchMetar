using System.Globalization;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Exceptions;
using DutchMetar.Core.Features.Web.MetarHistory.Interfaces;
using DutchMetar.Core.Features.Web.MetarHistory.Models;
using DutchMetar.Core.Infrastructure.Cache;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace DutchMetar.Core.Features.Web.MetarHistory;

public class GetMetarHistoryFeature : IGetMetarHistoryFeature
{
    public const int DefaultPageSize = 50;
    
    private readonly DutchMetarContext _context;
    private readonly ILogger<GetMetarHistoryFeature> _logger;
    private readonly IDistributedCache _cache;

    public GetMetarHistoryFeature(ILogger<GetMetarHistoryFeature> logger, DutchMetarContext context, IDistributedCache cache)
    {
        _logger = logger;
        _context = context;
        _cache = cache;
    }

    public async Task<GetMetarHistoryResult> GetHistoryAsync(GetMetarHistoryRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrieving METAR history for Airport {ICAO}", request.Icao);
        Validate(request);

        var normalizedIcao = request.Icao.ToUpperInvariant();
        var pageSize = request.PageSize ?? DefaultPageSize;
        var cacheKey = string.Format(CultureInfo.InvariantCulture, CacheConstants.MetarHistoryCacheKey,
            normalizedIcao, request.Page, pageSize, request.StartDate, request.EndDate);
        var existingCache = await _cache.TryGetJsonAsync<GetMetarHistoryResult>(cacheKey, _logger, cancellationToken);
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

        var query = _context.Metars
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
        var metarData = await query
            .OrderByDescending(x => x.IssuedAt)
            .Skip(request.Page * pageSize)
            .Take(pageSize)
            .ToArrayAsync(cancellationToken);

        var result = new GetMetarHistoryResult
        {
            Id = Guid.NewGuid(),
            Icao = airport.Icao,
            AirportName = airport.Name,
            CurrentPage = request.Page,
            MaxPages = totalData == 0 ? 0 : (int)Math.Ceiling(totalData / (double)pageSize),
            TotalItems = totalData,
            MetarReports =
            [
                .. metarData.Select(x => new GetMetarHistoryResultReports
                {
                    MetarId = x.Id,
                    RawMetar = x.RawMetar,
                    IssuedAt = x.IssuedAt
                })
            ]
        };

        await _cache.TrySetJsonAsync(cacheKey, result, CacheConstants.DefaultCacheOptions, _logger, cancellationToken);
        return result;
    }

    private void Validate(GetMetarHistoryRequest request)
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