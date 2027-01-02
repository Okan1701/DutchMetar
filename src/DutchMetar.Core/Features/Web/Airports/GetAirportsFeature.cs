using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Options;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Repositories;
using DutchMetar.Core.Features.Web.Airports.Interfaces;
using DutchMetar.Core.Features.Web.Airports.Models;
using DutchMetar.Core.Helpers;
using DutchMetar.Core.Infrastructure.Cache;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using AirportSummaryModel = DutchMetar.Core.Features.Web.Airports.Models.Airport;

namespace DutchMetar.Core.Features.Web.Airports;

public class GetAirportsFeature : IGetAirportsFeature
{
    private readonly DutchMetarContext _dbContext;
    private readonly IDistributedCache _cache;
    private readonly ILogger<GetAirportsFeature> _logger;
    private readonly IAirportSummaryRepository _airportSummaryRepository;
    private readonly AviationWeatherApiOptions _options;

    private readonly DistributedCacheEntryOptions _cacheOptions = new()
    {
        AbsoluteExpirationRelativeToNow = new TimeSpan(0, 1, 0)
    };
    
    public GetAirportsFeature(
        DutchMetarContext dbContext,
        IDistributedCache cache,
        ILogger<GetAirportsFeature> logger,
        IAirportSummaryRepository airportSummaryRepository,
        IOptions<AviationWeatherApiOptions> options)
    {
        _dbContext = dbContext;
        _cache = cache;
        _logger = logger;
        _airportSummaryRepository = airportSummaryRepository;
        _options = options.Value;
    }

    public async Task<AirportsResult> GetAirportSummariesAsync()
    {
        var existingCachedData = await _cache.TryGetJsonAsync<AirportsResult>(
            CacheConstants.AirportCacheKey,
            _logger);
        if (existingCachedData != null)
        {
            _logger.LogDebug("Using existing airport data from cache.");
            return existingCachedData;
        }

        var local = await GetLocalAirportSummariesAsync();
        IEnumerable<AirportSummaryModel> summaries = local;
        if (_options.Enabled)
        {
            var additionalAirports = await _airportSummaryRepository.GetAirportSummariesAsync();
            summaries = summaries.Concat(additionalAirports);
        }

        var result = new AirportsResult
        {
            RequestId = Guid.NewGuid(),
            Airports = summaries
            .DistinctBy(x => x.Icao, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Icao, StringComparer.OrdinalIgnoreCase)
            .ToArray()
        };

        await _cache.TrySetJsonAsync(
            CacheConstants.AirportCacheKey,
            result,
            _cacheOptions,
            _logger);

        return result;
    }

    private async Task<ICollection<AirportSummaryModel>> GetLocalAirportSummariesAsync()
    {
        var allAirports = await _dbContext.Airports
            .AsNoTracking()
            .Where(x => x.MetarReports.Any())
            .OrderBy(x => x.Icao)
            .Take(100)
            .Include(x => x.MetarReports
                .OrderByDescending(m => m.IssuedAt)
                .Take(1)
            )
            .ThenInclude(x => x.CloudLayers)
            .Include(x => x.TafReports
                .OrderByDescending(t => t.IssuedAt)
                .Take(1)
            )
            .ThenInclude(x => x.Forecasts)
            .ThenInclude(x => x.CloudLayers)
            .ToArrayAsync();

        var mappedAirports = allAirports.Select(airport =>
        {
            var latestMetar = airport.MetarReports
                .OrderByDescending(m => m.IssuedAt)
                .First();
            var summary = new AirportSummaryModel
            {
                Icao = airport.Icao,
                Name = airport.Name,
                Source = Constants.KnmiSource,
                HasHistory = true,
                MeteoCondition = MeteoConditionsHelper.GetMeteoCondition(latestMetar),
                LatestWeather = MapMetarEntityToModel(latestMetar)
            };

            var latestTaf = airport.TafReports
                .OrderByDescending(t => t.IssuedAt)
                .FirstOrDefault();
            if (latestTaf != null)
            {
                summary.LatestForecast = MapTafEntityToModel(latestTaf);
            }

            summary.LastUpdated = latestMetar.LastUpdatedAt;
            return summary;
        }).ToArray();

        return mappedAirports;
    }

    private AirportCurrentMetar MapMetarEntityToModel(Metar metar) => new()
    {
        IssuedAt = metar.IssuedAt,
        IsAuto = metar.IsAuto,
        IsCavok = metar.IsCavok,
        IsCorrected = metar.IsCorrected,
        WindDirection = metar.WindDirection,
        WindSpeedKnots = metar.WindSpeedKnots,
        WindSpeedGustsKnots = metar.WindSpeedGustsKnots,
        NoCloudsDetected = metar.NoCloudsDetected,
        VisibilityMeters = metar.VisibilityMeters,
        RawMetar = metar.RawMetar,
        TemperatureCelsius = metar.TemperatureCelsius,
        DewpointCelsius = metar.DewpointCelsius,
        AltimeterValue = metar.AltimeterValue,
        Remarks = metar.Remarks,
        Ceilings = metar.CloudLayers?.Select(layer => new AirportMetarCeiling
        {
            Type = layer.Type,
            Height = layer.Height
        }).ToArray() ?? []
    };

    private AirportForecast MapTafEntityToModel(Taf taf) => new()
    {
        RawTaf = taf.RawTaf,
        IssuedAt = taf.IssuedAt ?? DateTimeOffset.MinValue,
        ValidFrom = taf.ValidFrom,
        ValidTo = taf.ValidTo,
        IsAmended = taf.IsAmended,
        IsCorrected = taf.IsCorrected,
        IsNil = taf.IsNil,
        Forecasts = taf.Forecasts
            .OrderBy(f => f.Sequence)
            .Select(f => new AirportForecastDetail
            {
                IsHeaderSegment = f.IsHeaderSegment,
                ForecastType = f.ForecastType,
                ProbabilityPercent = f.ProbabilityPercent,
                ValidFrom = f.ValidFrom,
                ValidTo = f.ValidTo,
                IsCavok = f.IsCavok,
                NoCloudsDetected = f.NoCloudsDetected,
                WindDirection = f.WindDirection,
                WindSpeedKnots = f.WindSpeedKnots,
                WindSpeedGustsKnots = f.WindSpeedGustsKnots,
                VisibilityMeters = f.VisibilityMeters,
                WeatherTokens = f.WeatherTokens,
                Ceilings = f.CloudLayers.Select(c => new AirportForecastCeiling
                {
                    Type = c.Type,
                    Height = c.Height,
                    IsCumulonimbus = c.IsCumulonimbus
                }).ToArray()
            }).ToArray()
    };
}