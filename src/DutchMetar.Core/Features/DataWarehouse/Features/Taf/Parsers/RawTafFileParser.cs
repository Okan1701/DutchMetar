using System.Text.RegularExpressions;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;

namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.Parsers;

public class RawTafFileParser : IRawTafFileParser
{
    private static readonly Regex NilHeaderRegex = new(
        @"\bTAF(?:\s+(AMD|COR))?\s+([A-Z]{4})\s+(\d{6}Z)\s+NIL\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex HeaderRegex = new(
        @"\bTAF(?:\s+(AMD|COR))?\s+([A-Z]{4})\s+(\d{6}Z)\s+(\d{4}/\d{4})\b(.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Singleline);

    private static readonly Regex ValidityRegex = new(
        @"^(\d{2})(\d{2})\/(\d{2})(\d{2})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex FromRegex = new(
        @"^FM(\d{2})(\d{2})(\d{2})$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex WindRegex = new(
        @"^(\d{3}|VRB)(\d{2,3})(?:G(\d{2,3}))?KT$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex CloudRegex = new(
        @"^(FEW|SCT|BKN|OVC)(\d{3}|///)(CB|TCU)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public Domain.Entities.Taf ParseRawTafToEntity(string rawTaf, string? sourceFileName)
    {
        _ = sourceFileName;

        if (string.IsNullOrWhiteSpace(rawTaf))
            throw new TafParsingException("Raw TAF content cannot be null or empty.");

        var normalizedTaf = ExtractTafPayload(rawTaf);
        var nilMatch = NilHeaderRegex.Match(normalizedTaf.TrimEnd('='));
        if (nilMatch.Success)
        {
            return ParseNilTaf(normalizedTaf, nilMatch);
        }

        var match = HeaderRegex.Match(normalizedTaf);

        if (!match.Success)
            throw new TafParsingException("Unexpected TAF payload format.");

        var amendmentType = match.Groups[1].Value.Trim();
        var icao = match.Groups[2].Value.Trim();
        var issuedAtText = match.Groups[3].Value.Trim();
        var validityText = match.Groups[4].Value.Trim();
        var forecastText = match.Groups[5].Value.Trim().TrimEnd('=');

        var issuedAt = ParseIssuedAt(issuedAtText);
        var referenceDate = issuedAt ?? DateTimeOffset.UtcNow;
        var (validFrom, validTo) = ParseValidityWindow(validityText, referenceDate);

        var tafEntity = new Domain.Entities.Taf
        {
            RawTaf = normalizedTaf,
            IssuedAt = issuedAt,
            ValidFrom = validFrom,
            ValidTo = validTo,
            IsAmended = amendmentType.Equals("AMD", StringComparison.OrdinalIgnoreCase),
            IsCorrected = amendmentType.Equals("COR", StringComparison.OrdinalIgnoreCase),
            AirportId = 0,
            Airport = new Airport { Icao = icao }
        };

        tafEntity.Forecasts = ParseForecasts(forecastText, validFrom, validTo, referenceDate);
        return tafEntity;
    }

    private static Domain.Entities.Taf ParseNilTaf(string normalizedTaf, Match nilMatch)
    {
        var amendmentType = nilMatch.Groups[1].Value.Trim();
        var icao = nilMatch.Groups[2].Value.Trim();
        var issuedAtText = nilMatch.Groups[3].Value.Trim();

        var tafEntity = new Domain.Entities.Taf
        {
            RawTaf = normalizedTaf,
            IssuedAt = ParseIssuedAt(issuedAtText),
            ValidFrom = null,
            ValidTo = null,
            IsAmended = amendmentType.Equals("AMD", StringComparison.OrdinalIgnoreCase),
            IsCorrected = amendmentType.Equals("COR", StringComparison.OrdinalIgnoreCase),
            AirportId = 0,
            Airport = new Airport { Icao = icao }
        };

        tafEntity.Forecasts =
        [
            new TafForecast
            {
                Sequence = 0,
                IsHeaderSegment = true,
                ForecastType = TafForecastType.None,
                ValidFrom = null,
                ValidTo = null
            }
        ];

        return tafEntity;
    }

    private static ICollection<TafForecast> ParseForecasts(
        string forecastText,
        DateTimeOffset? tafValidFrom,
        DateTimeOffset? tafValidTo,
        DateTimeOffset referenceDate)
    {
        var tokens = forecastText
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0)
        {
            return
            [
                new TafForecast
                {
                    Sequence = 0,
                    IsHeaderSegment = true,
                    ForecastType = TafForecastType.None,
                    ValidFrom = tafValidFrom,
                    ValidTo = tafValidTo
                }
            ];
        }

        var starts = new List<int>();
        for (var i = 0; i < tokens.Length; i++)
        {
            if (IsSegmentStart(tokens, i))
            {
                starts.Add(i);
            }
        }

        var forecasts = new List<TafForecast>();
        var sequence = 0;

        var headerEnd = starts.Count == 0 ? tokens.Length : starts[0];
        forecasts.Add(MapForecast(tokens[..headerEnd], sequence++, true, tafValidFrom, tafValidTo, referenceDate));

        for (var index = 0; index < starts.Count; index++)
        {
            var start = starts[index];
            var end = index + 1 < starts.Count ? starts[index + 1] : tokens.Length;
            forecasts.Add(MapForecast(tokens[start..end], sequence++, false, tafValidFrom, tafValidTo, referenceDate));
        }

        return forecasts;
    }

    private static TafForecast MapForecast(
        string[] tokens,
        int sequence,
        bool isHeader,
        DateTimeOffset? tafValidFrom,
        DateTimeOffset? tafValidTo,
        DateTimeOffset referenceDate)
    {
        var forecast = new TafForecast
        {
            Sequence = sequence,
            IsHeaderSegment = isHeader,
            ForecastType = TafForecastType.None,
            ValidFrom = tafValidFrom,
            ValidTo = tafValidTo
        };

        if (tokens.Length == 0)
        {
            return forecast;
        }

        var cursor = 0;
        if (!isHeader)
        {
            if (TryParseProbability(tokens[cursor], out var probabilityPercent))
            {
                forecast.ProbabilityPercent = probabilityPercent;
                cursor++;
            }

            if (cursor < tokens.Length)
            {
                var marker = tokens[cursor];
                if (marker.Equals("TEMPO", StringComparison.OrdinalIgnoreCase))
                {
                    forecast.ForecastType = TafForecastType.Tempo;
                    cursor++;
                }
                else if (marker.Equals("BECMG", StringComparison.OrdinalIgnoreCase))
                {
                    forecast.ForecastType = TafForecastType.Becoming;
                    cursor++;
                }
                else if (FromRegex.IsMatch(marker))
                {
                    forecast.ForecastType = TafForecastType.From;
                    forecast.ValidFrom = ParseFromTime(marker, referenceDate);
                    cursor++;
                }
            }

            if (cursor < tokens.Length && TryParseValidityWindow(tokens[cursor], referenceDate, out var from, out var to))
            {
                forecast.ValidFrom = from;
                forecast.ValidTo = to;
                cursor++;
            }
        }

        var weatherTokens = new List<string>();
        var clouds = new List<TafForecastCloudLayer>();
        var explicitNoCloudToken = false;

        for (var i = cursor; i < tokens.Length; i++)
        {
            var token = tokens[i].Trim();
            if (string.IsNullOrEmpty(token))
            {
                continue;
            }

            if (TryParseWind(token, out var windDirection, out var windSpeed, out var windGustSpeed))
            {
                forecast.WindDirection = windDirection;
                forecast.WindSpeedKnots = windSpeed;
                forecast.WindSpeedGustsKnots = windGustSpeed;
                continue;
            }

            if (TryParseVisibility(token, out var visibilityMeters))
            {
                forecast.VisibilityMeters = visibilityMeters;
                continue;
            }

            if (token.Equals("CAVOK", StringComparison.OrdinalIgnoreCase))
            {
                forecast.IsCavok = true;
                forecast.NoCloudsDetected = true;
                continue;
            }

            if (token.Equals("NCD", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("NSC", StringComparison.OrdinalIgnoreCase) ||
                token.Equals("SKC", StringComparison.OrdinalIgnoreCase))
            {
                explicitNoCloudToken = true;
                continue;
            }

            if (TryParseCloudLayer(token, out var layer))
            {
                clouds.Add(layer);
                continue;
            }

            if (IsWeatherToken(token))
            {
                weatherTokens.Add(token);
            }
        }

        forecast.CloudLayers = clouds;
        forecast.NoCloudsDetected = forecast.NoCloudsDetected || explicitNoCloudToken;
        forecast.WeatherTokens = weatherTokens.Count == 0 ? null : string.Join(' ', weatherTokens);
        return forecast;
    }

    private static bool IsSegmentStart(string[] tokens, int index)
    {
        var token = tokens[index];
        if (index > 0 && TryParseProbability(tokens[index - 1], out _))
        {
            return false;
        }

        return token.Equals("TEMPO", StringComparison.OrdinalIgnoreCase) ||
               token.Equals("BECMG", StringComparison.OrdinalIgnoreCase) ||
               token.Equals("PROB30", StringComparison.OrdinalIgnoreCase) ||
               token.Equals("PROB40", StringComparison.OrdinalIgnoreCase) ||
               FromRegex.IsMatch(token);
    }

    private static bool TryParseProbability(string token, out int probabilityPercent)
    {
        probabilityPercent = 0;
        if (!token.StartsWith("PROB", StringComparison.OrdinalIgnoreCase) || token.Length != 6)
        {
            return false;
        }

        return int.TryParse(token.AsSpan(4, 2), out probabilityPercent);
    }

    private static bool TryParseWind(string token, out int? direction, out int? speed, out int? gust)
    {
        direction = null;
        speed = null;
        gust = null;

        var match = WindRegex.Match(token);
        if (!match.Success)
        {
            return false;
        }

        var directionToken = match.Groups[1].Value;
        var speedToken = match.Groups[2].Value;
        var gustToken = match.Groups[3].Value;

        if (!directionToken.Equals("VRB", StringComparison.OrdinalIgnoreCase) && int.TryParse(directionToken, out var directionValue))
        {
            direction = directionValue;
        }

        if (int.TryParse(speedToken, out var speedValue))
        {
            speed = speedValue;
        }

        if (int.TryParse(gustToken, out var gustValue))
        {
            gust = gustValue;
        }

        return true;
    }

    private static bool TryParseVisibility(string token, out int visibilityMeters)
    {
        visibilityMeters = 0;
        return token.Length == 4 && int.TryParse(token, out visibilityMeters);
    }

    private static bool TryParseCloudLayer(string token, out TafForecastCloudLayer layer)
    {
        layer = null!;
        var match = CloudRegex.Match(token);
        if (!match.Success)
        {
            return false;
        }

        var amount = match.Groups[1].Value.ToUpperInvariant();
        var heightToken = match.Groups[2].Value;
        var cloudTypeToken = match.Groups[3].Value;

        var type = amount switch
        {
            "FEW" => CeilingType.Few,
            "SCT" => CeilingType.Scattered,
            "BKN" => CeilingType.Broken,
            "OVC" => CeilingType.Overcast,
            _ => CeilingType.Other
        };

        var height = -1;
        if (int.TryParse(heightToken, out var baseLevel))
        {
            height = baseLevel * 100;
        }

        layer = new TafForecastCloudLayer
        {
            Type = type,
            Height = height,
            IsCumulonimbus = cloudTypeToken.Equals("CB", StringComparison.OrdinalIgnoreCase)
        };

        return true;
    }

    private static bool IsWeatherToken(string token)
    {
        if (token.Equals("NSW", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (token.Equals("TEMPO", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("BECMG", StringComparison.OrdinalIgnoreCase) ||
            token.Equals("CAVOK", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (FromRegex.IsMatch(token) || ValidityRegex.IsMatch(token) || WindRegex.IsMatch(token) || CloudRegex.IsMatch(token))
        {
            return false;
        }

        return Regex.IsMatch(token, @"^(\+|-|VC)?[A-Z]{2,}$", RegexOptions.CultureInvariant);
    }

    private static (DateTimeOffset? From, DateTimeOffset? To) ParseValidityWindow(string validityText, DateTimeOffset referenceDate)
    {
        if (!TryParseValidityWindow(validityText, referenceDate, out var from, out var to))
        {
            throw new TafParsingException("Unable to parse TAF validity window.");
        }

        return (from, to);
    }

    private static bool TryParseValidityWindow(string validityText, DateTimeOffset referenceDate, out DateTimeOffset? from, out DateTimeOffset? to)
    {
        from = null;
        to = null;

        var match = ValidityRegex.Match(validityText);
        if (!match.Success)
        {
            return false;
        }

        if (!int.TryParse(match.Groups[1].Value, out var fromDay) ||
            !int.TryParse(match.Groups[2].Value, out var fromHour) ||
            !int.TryParse(match.Groups[3].Value, out var toDay) ||
            !int.TryParse(match.Groups[4].Value, out var toHour))
        {
            return false;
        }

        var fromDate = TryBuildDate(referenceDate, fromDay, fromHour, 0);
        if (fromDate == null)
        {
            return false;
        }

        var toDate = TryBuildDate(fromDate.Value, toDay, toHour, 0);
        if (toDate == null)
        {
            return false;
        }

        if (toDate < fromDate)
        {
            toDate = toDate.Value.AddMonths(1);
        }

        from = fromDate;
        to = toDate;
        return true;
    }

    private static DateTimeOffset? ParseFromTime(string token, DateTimeOffset referenceDate)
    {
        var match = FromRegex.Match(token);
        if (!match.Success)
        {
            return null;
        }

        if (!int.TryParse(match.Groups[1].Value, out var day) ||
            !int.TryParse(match.Groups[2].Value, out var hour) ||
            !int.TryParse(match.Groups[3].Value, out var minute))
        {
            return null;
        }

        return TryBuildDate(referenceDate, day, hour, minute);
    }

    private static DateTimeOffset? ParseIssuedAt(string issuedAtText)
    {
        if (issuedAtText.Length < 7 || !issuedAtText.EndsWith("Z", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        try
        {
            var day = int.Parse(issuedAtText[..2]);
            var hour = int.Parse(issuedAtText.Substring(2, 2));
            var minute = int.Parse(issuedAtText.Substring(4, 2));
            return TryBuildDate(DateTimeOffset.UtcNow, day, hour, minute);
        }
        catch (FormatException)
        {
            return null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static DateTimeOffset? TryBuildDate(DateTimeOffset referenceDate, int day, int hour, int minute)
    {
        try
        {
            var candidate = new DateTimeOffset(referenceDate.Year, referenceDate.Month, day, hour, minute, 0, TimeSpan.Zero);

            if (candidate > referenceDate.AddDays(20))
            {
                candidate = candidate.AddMonths(-1);
            }
            else if (candidate < referenceDate.AddDays(-20))
            {
                candidate = candidate.AddMonths(1);
            }

            return candidate;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    private static string ExtractTafPayload(string rawTaf)
    {
        var lines = rawTaf
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var tafLineIndex = Array.FindIndex(lines, line => line.StartsWith("TAF", StringComparison.OrdinalIgnoreCase));

        if (tafLineIndex < 0)
            throw new TafParsingException("No TAF payload found in the provided content.");

        return string.Join(" ", lines[tafLineIndex..])
            .Replace("  ", " ", StringComparison.Ordinal)
            .Trim();
    }
}