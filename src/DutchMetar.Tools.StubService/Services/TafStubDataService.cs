using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DutchMetar.Tools.StubService.Services;

public class TafStubDataService : ITafStubDataService
{
    // Dutch TAFs are issued every 6 hours at these UTC hours and are valid from the following hour.
    private static readonly int[] IssueHoursUtc = [5, 11, 17, 23];

    private static readonly (string Token, int MinVisibility, int MaxVisibility)[] WeatherCandidates =
    [
        ("-RA", 4000, 9999),
        ("RA", 3000, 7000),
        ("-DZ", 3000, 8000),
        ("-SHRA", 4000, 9999),
        ("SHRA", 3000, 8000),
        ("TSRA", 2000, 6000),
        ("-SN", 2000, 6000),
        ("SN", 800, 3000),
        ("BR", 1500, 4500),
        ("HZ", 3000, 6000),
        ("FG", 200, 900),
        ("BCFG", 300, 900),
        ("FZFG", 200, 800)
    ];

    private readonly DutchMetarContext _context;
    private readonly ILogger<TafStubDataService> _logger;

    public TafStubDataService(DutchMetarContext context, ILogger<TafStubDataService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task GenerateTafReportForAllAirportsAsync(CancellationToken cancellationToken)
    {
        var allAirports = await _context.Airports
            .OrderBy(x => x.Icao)
            .Take(100)
            .ToArrayAsync(cancellationToken);

        if (allAirports.Length == 0)
        {
            _logger.LogInformation("No Airports found. Skipping TAF generation.");
            return;
        }

        foreach (var airport in allAirports)
        {
            var taf = GenerateTafForAirport(airport);
            _context.Tafs.Add(taf);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static Taf GenerateTafForAirport(Airport airport)
    {
        var now = DateTimeOffset.UtcNow;
        var rng = new Random(airport.Id ^ now.Millisecond ^ now.Second);

        var isNil = rng.NextDouble() < 0.03;
        var isAmended = !isNil && rng.NextDouble() < 0.12;
        var isCorrected = !isNil && !isAmended && rng.NextDouble() < 0.03;

        var cycleIssuedAt = GetLatestIssueTime(now);
        var issuedAt = cycleIssuedAt;
        var validFrom = cycleIssuedAt.AddHours(1);
        var validTo = validFrom.AddHours(string.Equals(airport.Icao, "EHAM", StringComparison.OrdinalIgnoreCase) ? 30 : 24);

        if (isAmended)
        {
            // Amendments are issued between regular cycles and keep the original end of validity
            issuedAt = cycleIssuedAt.AddMinutes(rng.Next(90, 331));
            if (issuedAt > now)
            {
                issuedAt = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero);
            }

            validFrom = new DateTimeOffset(issuedAt.Year, issuedAt.Month, issuedAt.Day, issuedAt.Hour, 0, 0, TimeSpan.Zero);
        }

        var taf = new Taf
        {
            AirportId = airport.Id,
            Airport = airport,
            IssuedAt = issuedAt,
            IsAmended = isAmended,
            IsCorrected = isCorrected,
            IsNil = isNil,
            Source = "STUB",
            SourceFileName = rng.NextDouble() < 0.7 ? $"stub_taf_{airport.Icao.ToLowerInvariant()}_{issuedAt:yyyyMMddHHmm}.txt" : null,
            RawTaf = string.Empty,
            Forecasts = []
        };

        if (isNil)
        {
            taf.ValidFrom = null;
            taf.ValidTo = null;
            taf.Forecasts =
            [
                new TafForecast
                {
                    Sequence = 0,
                    IsHeaderSegment = true,
                    ForecastType = TafForecastType.None,
                    ValidFrom = null,
                    ValidTo = null,
                    CloudLayers = []
                }
            ];

            taf.RawTaf = BuildRawTafFromEntity(taf, airport);
            return taf;
        }

        taf.ValidFrom = validFrom;
        taf.ValidTo = validTo;

        var header = CreateHeaderForecast(validFrom, validTo, rng);
        header.Sequence = 0;
        taf.Forecasts.Add(header);

        var totalHours = (int)(validTo - validFrom).TotalHours;
        var availableOffsets = Enumerable.Range(2, Math.Max(0, totalHours - 3)).ToList();
        var segmentCount = Math.Min(rng.Next(2, totalHours > 24 ? 7 : 5), availableOffsets.Count);
        var startOffsets = availableOffsets
            .OrderBy(_ => rng.Next())
            .Take(segmentCount)
            .Order()
            .ToArray();

        for (var i = 0; i < startOffsets.Length; i++)
        {
            var segment = CreateChangeForecast(validFrom.AddHours(startOffsets[i]), validTo, rng);
            segment.Sequence = i + 1;
            taf.Forecasts.Add(segment);
        }

        taf.RawTaf = BuildRawTafFromEntity(taf, airport);
        return taf;
    }

    private static DateTimeOffset GetLatestIssueTime(DateTimeOffset now)
    {
        var today = now.UtcDateTime.Date;
        for (var dayOffset = 0; dayOffset >= -1; dayOffset--)
        {
            foreach (var hour in IssueHoursUtc.Reverse())
            {
                var candidate = new DateTimeOffset(today.AddDays(dayOffset).AddHours(hour), TimeSpan.Zero);
                if (candidate <= now)
                {
                    return candidate;
                }
            }
        }

        return new DateTimeOffset(today, TimeSpan.Zero);
    }

    private static TafForecast CreateHeaderForecast(DateTimeOffset validFrom, DateTimeOffset validTo, Random rng)
    {
        var header = new TafForecast
        {
            IsHeaderSegment = true,
            ForecastType = TafForecastType.None,
            ProbabilityPercent = null,
            ValidFrom = validFrom,
            ValidTo = validTo,
            CloudLayers = []
        };

        PopulateForecastConditions(header, rng, isFull: true);
        return header;
    }

    private static TafForecast CreateChangeForecast(DateTimeOffset start, DateTimeOffset tafValidTo, Random rng)
    {
        var typeRoll = rng.NextDouble();
        var forecastType = typeRoll < 0.45
            ? TafForecastType.Tempo
            : typeRoll < 0.75
                ? TafForecastType.Becoming
                : TafForecastType.From;

        var forecast = new TafForecast
        {
            IsHeaderSegment = false,
            ForecastType = forecastType,
            // PROB groups only occur together with TEMPO in Dutch TAFs
            ProbabilityPercent = forecastType == TafForecastType.Tempo && rng.NextDouble() < 0.3
                ? (rng.NextDouble() < 0.6 ? 30 : 40)
                : null,
            CloudLayers = []
        };

        if (forecastType == TafForecastType.From)
        {
            forecast.ValidFrom = rng.NextDouble() < 0.25 ? start.AddMinutes(30) : start;
            forecast.ValidTo = null;
        }
        else
        {
            var durationHours = forecastType == TafForecastType.Tempo ? rng.Next(2, 7) : rng.Next(2, 5);
            var end = start.AddHours(durationHours);
            forecast.ValidFrom = start;
            forecast.ValidTo = end > tafValidTo ? tafValidTo : end;
        }

        PopulateForecastConditions(forecast, rng, isFull: forecastType == TafForecastType.From);
        return forecast;
    }

    // Header and FM groups describe the complete weather; TEMPO/BECMG groups only list the changing elements.
    private static void PopulateForecastConditions(TafForecast forecast, Random rng, bool isFull)
    {
        var isHeader = forecast.IsHeaderSegment;

        if (isFull || rng.NextDouble() < 0.45)
        {
            PopulateWind(forecast, rng);
        }

        if (rng.NextDouble() < (isHeader ? 0.2 : isFull ? 0.15 : 0.1))
        {
            forecast.IsCavok = true;
            forecast.NoCloudsDetected = true;
            forecast.VisibilityMeters = 9999;
            forecast.WeatherTokens = null;
            forecast.CloudLayers = [];
            return;
        }

        forecast.IsCavok = false;

        string? weather = null;
        var weatherVisibility = 9999;
        if (!isFull && forecast.ForecastType == TafForecastType.Becoming && rng.NextDouble() < 0.15)
        {
            weather = "NSW";
        }
        else if (rng.NextDouble() < (isFull ? 0.35 : 0.5))
        {
            (weather, weatherVisibility) = BuildWeather(rng);
        }

        forecast.WeatherTokens = weather;

        var includeVisibility = isFull || weather != null || rng.NextDouble() < 0.5;
        var includeClouds = isFull || rng.NextDouble() < 0.6 || (!includeVisibility && forecast.WindSpeedKnots == null);

        if (includeVisibility)
        {
            forecast.VisibilityMeters = weather != null && weather != "NSW" ? weatherVisibility : PickDryVisibility(rng);
        }

        var hasThunder = weather != null && weather.Contains("TS", StringComparison.Ordinal);
        if (includeClouds)
        {
            if (forecast.VisibilityMeters < 1000 && rng.NextDouble() < 0.35)
            {
                forecast.NoCloudsDetected = false;
                forecast.CloudLayers = [new TafForecastCloudLayer { Type = CloudLayerType.Other, Height = rng.Next(1, 5) * 100 }];
            }
            else if (!hasThunder && isFull && rng.NextDouble() < 0.1)
            {
                forecast.NoCloudsDetected = true;
                forecast.CloudLayers = [];
            }
            else
            {
                forecast.NoCloudsDetected = false;
                forecast.CloudLayers = GenerateCloudLayers(rng, hasThunder);
            }
        }
    }

    private static void PopulateWind(TafForecast forecast, Random rng)
    {
        var speed = rng.NextDouble() < 0.08 ? 0 : rng.Next(3, 26);
        forecast.WindSpeedKnots = speed;

        if (speed == 0 || (speed <= 3 && rng.NextDouble() < 0.5))
        {
            forecast.WindDirection = null;
        }
        else
        {
            // Prevailing winds in the Netherlands are south-westerly
            forecast.WindDirection = rng.NextDouble() < 0.6 ? rng.Next(20, 29) * 10 : rng.Next(1, 37) * 10;
        }

        if (speed >= 10 && rng.NextDouble() < 0.3)
        {
            forecast.WindSpeedGustsKnots = speed + rng.Next(10, 18);
        }
    }

    private static int PickDryVisibility(Random rng)
    {
        if (rng.NextDouble() < 0.75)
        {
            return 9999;
        }

        return rng.NextDouble() < 0.6
            ? rng.Next(5, 9) * 1000
            : rng.Next(30, 50) * 100;
    }

    private static (string Tokens, int Visibility) BuildWeather(Random rng)
    {
        var (token, minVisibility, maxVisibility) = WeatherCandidates[rng.Next(WeatherCandidates.Length)];
        var visibility = maxVisibility >= 9999 && rng.NextDouble() < 0.5
            ? 9999
            : RoundVisibility(rng.Next(minVisibility, maxVisibility + 1));

        if (token is "-RA" or "RA" or "-DZ" && rng.NextDouble() < 0.3)
        {
            return (token + " BR", Math.Min(visibility, RoundVisibility(rng.Next(2000, 5000))));
        }

        return (token, visibility);
    }

    private static int RoundVisibility(int meters)
    {
        if (meters >= 9000)
        {
            return 9999;
        }

        return meters < 5000 ? meters / 100 * 100 : meters / 1000 * 1000;
    }

    private static ICollection<TafForecastCloudLayer> GenerateCloudLayers(Random rng, bool hasThunder)
    {
        var count = rng.Next(1, 4);
        var heights = new SortedSet<int>();
        while (heights.Count < count)
        {
            heights.Add(rng.Next(hasThunder ? 8 : 2, 50) * 100);
        }

        var layers = new List<TafForecastCloudLayer>(count);
        var level = hasThunder ? 2 : rng.Next(1, 4);
        foreach (var height in heights)
        {
            // Cloud amount never decreases with height
            var type = (CloudLayerType)Math.Min(level, (int)CloudLayerType.Overcast);
            layers.Add(new TafForecastCloudLayer
            {
                Type = type,
                Height = height,
                IsCumulonimbus = hasThunder ? layers.Count == 0 : type >= CloudLayerType.Scattered && rng.NextDouble() < 0.06
            });

            level += rng.Next(0, 2);
        }

        return layers;
    }

    private static string BuildRawTafFromEntity(Taf taf, Airport airport)
    {
        var issuedAt = taf.IssuedAt ?? DateTimeOffset.UtcNow;
        var rawParts = new List<string>
        {
            "TAF"
        };

        if (taf.IsAmended)
        {
            rawParts.Add("AMD");
        }
        else if (taf.IsCorrected)
        {
            rawParts.Add("COR");
        }

        rawParts.Add(airport.Icao.ToUpperInvariant());
        rawParts.Add(issuedAt.UtcDateTime.ToString("ddHHmm") + "Z");

        var orderedForecasts = taf.Forecasts.OrderBy(x => x.Sequence).ToArray();

        if (!taf.ValidFrom.HasValue || !taf.ValidTo.HasValue)
        {
            rawParts.Add("NIL=");
            return string.Join(" ", rawParts);
        }

        rawParts.Add(ToValidityWindow(taf.ValidFrom.Value, taf.ValidTo.Value));

        var header = orderedForecasts.FirstOrDefault(x => x.IsHeaderSegment) ?? orderedForecasts.FirstOrDefault();
        if (header != null)
        {
            rawParts.AddRange(BuildForecastConditionTokens(header));
        }

        foreach (var forecast in orderedForecasts.Where(x => !x.IsHeaderSegment))
        {
            if (forecast.ProbabilityPercent is 30 or 40)
            {
                rawParts.Add($"PROB{forecast.ProbabilityPercent.Value:D2}");
            }

            switch (forecast.ForecastType)
            {
                case TafForecastType.Tempo:
                    rawParts.Add("TEMPO");
                    break;
                case TafForecastType.Becoming:
                    rawParts.Add("BECMG");
                    break;
                case TafForecastType.From:
                    if (forecast.ValidFrom.HasValue)
                    {
                        rawParts.Add("FM" + forecast.ValidFrom.Value.UtcDateTime.ToString("ddHHmm"));
                    }
                    break;
            }

            if (forecast.ForecastType != TafForecastType.From && forecast.ValidFrom.HasValue && forecast.ValidTo.HasValue)
            {
                rawParts.Add(ToValidityWindow(forecast.ValidFrom.Value, forecast.ValidTo.Value));
            }

            rawParts.AddRange(BuildForecastConditionTokens(forecast));
        }

        return string.Join(" ", rawParts).Trim() + "=";
    }

    private static IEnumerable<string> BuildForecastConditionTokens(TafForecast forecast)
    {
        var tokens = new List<string>();

        var windToken = BuildWindToken(forecast);
        if (!string.IsNullOrWhiteSpace(windToken))
        {
            tokens.Add(windToken);
        }

        if (forecast.IsCavok)
        {
            tokens.Add("CAVOK");
            return tokens;
        }

        if (forecast.VisibilityMeters.HasValue)
        {
            var visibility = Math.Clamp(forecast.VisibilityMeters.Value, 0, 9999);
            tokens.Add(visibility.ToString("D4"));
        }

        if (!string.IsNullOrWhiteSpace(forecast.WeatherTokens))
        {
            tokens.AddRange(forecast.WeatherTokens.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        }

        if (forecast.CloudLayers.Count > 0)
        {
            foreach (var layer in forecast.CloudLayers.OrderBy(x => x.Height))
            {
                tokens.Add(BuildCloudToken(layer));
            }
        }
        else if (forecast.NoCloudsDetected)
        {
            tokens.Add("NSC");
        }

        return tokens;
    }

    private static string? BuildWindToken(TafForecast forecast)
    {
        if (!forecast.WindSpeedKnots.HasValue)
        {
            return null;
        }

        var speed = Math.Clamp(forecast.WindSpeedKnots.Value, 0, 199);
        if (speed == 0)
        {
            return "00000KT";
        }

        var direction = forecast.WindDirection.HasValue
            ? Math.Clamp(forecast.WindDirection.Value, 0, 360).ToString("D3")
            : "VRB";

        var speedToken = speed < 100 ? speed.ToString("D2") : speed.ToString("D3");
        var gustToken = string.Empty;

        if (forecast.WindSpeedGustsKnots.HasValue && forecast.WindSpeedGustsKnots.Value > speed)
        {
            var gust = Math.Clamp(forecast.WindSpeedGustsKnots.Value, speed + 1, 200);
            var gustValue = gust < 100 ? gust.ToString("D2") : gust.ToString("D3");
            gustToken = "G" + gustValue;
        }

        return direction + speedToken + gustToken + "KT";
    }

    private static string BuildCloudToken(TafForecastCloudLayer layer)
    {
        var height = layer.Height <= 0 ? "///" : Math.Clamp(layer.Height / 100, 0, 999).ToString("D3");

        if (layer.Type == CloudLayerType.Other)
        {
            return "VV" + height;
        }

        var amount = layer.Type switch
        {
            CloudLayerType.Few => "FEW",
            CloudLayerType.Scattered => "SCT",
            CloudLayerType.Broken => "BKN",
            CloudLayerType.Overcast => "OVC",
            _ => "SCT"
        };

        var cumulonimbus = layer.IsCumulonimbus ? "CB" : string.Empty;
        return amount + height + cumulonimbus;
    }

    private static string ToValidityWindow(DateTimeOffset from, DateTimeOffset to)
    {
        return from.UtcDateTime.ToString("ddHH") + "/" + to.UtcDateTime.ToString("ddHH");
    }
}
