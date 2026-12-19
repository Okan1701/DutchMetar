using System.Text.RegularExpressions;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Exceptions;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;

namespace DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing;

public class RawTafFileParser : IRawTafFileParser
{
    private const string TempoMarker = "TEMPO";
    private const string BecomingMarker = "BECMG";
    private const string WeatherPhenomena = "(?:DZ|RA|SN|SG|PL|GR|GS|UP|BR|FG|FU|VA|DU|SA|HZ|PO|SQ|FC|SS|DS)";
    private const string WeatherDescriptors = "(?:MI|BC|PR|DR|BL|SH|TS|FZ)";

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
        @"^(FEW|SCT|BKN|OVC|VV)(\d{3}|///)(CB|TCU)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex WeatherRegex = new(
        $@"^(?:\+|-|VC)?(?:{WeatherDescriptors}{WeatherPhenomena}*|{WeatherPhenomena}+)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.CultureInvariant);

    public Domain.Entities.Taf ParseRawTafToEntity(string rawTaf, DateTimeOffset referenceDate)
    {
        if (string.IsNullOrWhiteSpace(rawTaf))
            throw new TafParsingException("Raw TAF content cannot be null or empty.");

        var normalizedTaf = ExtractTafPayload(rawTaf);
        var nilMatch = NilHeaderRegex.Match(normalizedTaf.TrimEnd('='));
        if (nilMatch.Success)
        {
            return ParseNilTaf(normalizedTaf, nilMatch, referenceDate);
        }

        var match = HeaderRegex.Match(normalizedTaf);

        if (!match.Success)
            throw new TafParsingException("Unexpected TAF payload format.");

        var validityText = match.Groups[4].Value.Trim();
        var forecastText = match.Groups[5].Value.Trim().TrimEnd('=');

        var tafEntity = CreateTafFromHeader(normalizedTaf, match, referenceDate);
        var issuedAtReference = tafEntity.IssuedAt ?? referenceDate;
        var (validFrom, validTo) = ParseValidityWindow(validityText, issuedAtReference);

        tafEntity.ValidFrom = validFrom;
        tafEntity.ValidTo = validTo;
        tafEntity.Forecasts = ParseForecasts(forecastText, validFrom, validTo, issuedAtReference);
        return tafEntity;
    }

    private static Domain.Entities.Taf ParseNilTaf(string normalizedTaf, Match nilMatch, DateTimeOffset referenceDate)
    {
        var tafEntity = CreateTafFromHeader(normalizedTaf, nilMatch, referenceDate);
        tafEntity.IsNil = true;
        tafEntity.Forecasts = [CreateEmptyHeaderForecast(null, null)];
        return tafEntity;
    }

    // Both header patterns share the same first three groups: amendment type, ICAO and issue time.
    private static Domain.Entities.Taf CreateTafFromHeader(string normalizedTaf, Match headerMatch, DateTimeOffset referenceDate)
    {
        var amendmentType = headerMatch.Groups[1].Value;
        var icao = headerMatch.Groups[2].Value.Trim();

        return new Domain.Entities.Taf
        {
            RawTaf = normalizedTaf,
            IssuedAt = ParseIssuedAt(headerMatch.Groups[3].Value, referenceDate),
            IsAmended = amendmentType.Equals("AMD", StringComparison.OrdinalIgnoreCase),
            IsCorrected = amendmentType.Equals("COR", StringComparison.OrdinalIgnoreCase),
            AirportId = 0,
            Airport = new Airport { Icao = icao }
        };
    }

    private static TafForecast CreateEmptyHeaderForecast(DateTimeOffset? validFrom, DateTimeOffset? validTo)
    {
        return new TafForecast
        {
            Sequence = 0,
            IsHeaderSegment = true,
            ForecastType = TafForecastType.None,
            ValidFrom = validFrom,
            ValidTo = validTo
        };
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
            return [CreateEmptyHeaderForecast(tafValidFrom, tafValidTo)];
        }

        var segmentStartIndexes = new List<int>();
        for (var i = 0; i < tokens.Length; i++)
        {
            if (IsSegmentStart(tokens, i))
            {
                segmentStartIndexes.Add(i);
            }
        }

        var forecasts = new List<TafForecast>();
        var sequence = 0;

        var headerEnd = segmentStartIndexes.Count == 0 ? tokens.Length : segmentStartIndexes[0];
        forecasts.Add(MapForecast(tokens[..headerEnd], sequence++, true, tafValidFrom, tafValidTo, referenceDate));

        for (var index = 0; index < segmentStartIndexes.Count; index++)
        {
            var start = segmentStartIndexes[index];
            var end = index + 1 < segmentStartIndexes.Count ? segmentStartIndexes[index + 1] : tokens.Length;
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

        var conditionStartIndex = isHeader
            ? 0
            : ParseChangeGroupHeader(forecast, tokens, referenceDate);

        ParseConditionTokens(forecast, tokens[conditionStartIndex..]);
        return forecast;
    }

    // Reads the optional PROBxx, change indicator (TEMPO/BECMG/FMddhhmm) and validity window.
    // Returns the index of the first token after them.
    private static int ParseChangeGroupHeader(TafForecast forecast, string[] tokens, DateTimeOffset referenceDate)
    {
        var index = 0;

        if (index < tokens.Length && TryParseProbability(tokens[index], out var probabilityPercent))
        {
            forecast.ProbabilityPercent = probabilityPercent;
            index++;
        }

        if (index < tokens.Length)
        {
            var indicator = tokens[index];
            if (indicator.Equals(TempoMarker, StringComparison.OrdinalIgnoreCase))
            {
                forecast.ForecastType = TafForecastType.Tempo;
                index++;
            }
            else if (indicator.Equals(BecomingMarker, StringComparison.OrdinalIgnoreCase))
            {
                forecast.ForecastType = TafForecastType.Becoming;
                index++;
            }
            else if (FromRegex.IsMatch(indicator))
            {
                // An FM group has no end time; it lasts until the next group or the end of the TAF.
                forecast.ForecastType = TafForecastType.From;
                forecast.ValidFrom = ParseFromTime(indicator, referenceDate);
                forecast.ValidTo = null;
                index++;
            }
        }

        if (index < tokens.Length && TryParseValidityWindow(tokens[index], referenceDate, out var from, out var to))
        {
            forecast.ValidFrom = from;
            forecast.ValidTo = to;
            index++;
        }

        return index;
    }

    private static void ParseConditionTokens(TafForecast forecast, IEnumerable<string> tokens)
    {
        var weatherTokens = new List<string>();
        var cloudLayers = new List<TafForecastCloudLayer>();
        var hasNoCloudToken = false;

        foreach (var token in tokens)
        {
            if (TryParseWind(token, out var windDirection, out var windSpeed, out var windGustSpeed))
            {
                forecast.WindDirection = windDirection;
                forecast.WindSpeedKnots = windSpeed;
                forecast.WindSpeedGustsKnots = windGustSpeed;
            }
            else if (TryParseVisibility(token, out var visibilityMeters))
            {
                forecast.VisibilityMeters = visibilityMeters;
            }
            else if (token.Equals("CAVOK", StringComparison.OrdinalIgnoreCase))
            {
                forecast.IsCavok = true;
                forecast.NoCloudsDetected = true;
            }
            else if (IsNoCloudToken(token))
            {
                hasNoCloudToken = true;
            }
            else if (TryParseCloudLayer(token, out var layer))
            {
                cloudLayers.Add(layer);
            }
            else if (IsWeatherToken(token))
            {
                weatherTokens.Add(token);
            }
        }

        forecast.CloudLayers = cloudLayers;
        forecast.NoCloudsDetected = forecast.NoCloudsDetected || hasNoCloudToken;
        forecast.WeatherTokens = weatherTokens.Count == 0 ? null : string.Join(' ', weatherTokens);
    }

    private static bool IsSegmentStart(string[] tokens, int index)
    {
        var token = tokens[index];
        if (index > 0 && TryParseProbability(tokens[index - 1], out _))
        {
            return false;
        }

        return token.Equals(TempoMarker, StringComparison.OrdinalIgnoreCase) ||
               token.Equals(BecomingMarker, StringComparison.OrdinalIgnoreCase) ||
               TryParseProbability(token, out _) ||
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

        speed = int.Parse(speedToken);

        // VRB and calm (00000KT) winds have no meaningful direction
        if (!directionToken.Equals("VRB", StringComparison.OrdinalIgnoreCase) && speed > 0)
        {
            direction = int.Parse(directionToken);
        }

        if (gustToken.Length > 0)
        {
            gust = int.Parse(gustToken);
        }

        return true;
    }

    private static bool TryParseVisibility(string token, out int visibilityMeters)
    {
        visibilityMeters = 0;
        return token.Length == 4 && int.TryParse(token, out visibilityMeters);
    }

    private static bool IsNoCloudToken(string token)
    {
        return token.Equals("NCD", StringComparison.OrdinalIgnoreCase) ||
               token.Equals("NSC", StringComparison.OrdinalIgnoreCase) ||
               token.Equals("SKC", StringComparison.OrdinalIgnoreCase);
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

        // VV (vertical visibility) is stored as CloudLayerType.Other
        var type = amount switch
        {
            "FEW" => CloudLayerType.Few,
            "SCT" => CloudLayerType.Scattered,
            "BKN" => CloudLayerType.Broken,
            "OVC" => CloudLayerType.Overcast,
            _ => CloudLayerType.Other
        };

        // Height is unknown when reported as ///
        var heightInFeet = int.TryParse(heightToken, out var heightInHundredsOfFeet)
            ? heightInHundredsOfFeet * 100
            : -1;

        layer = new TafForecastCloudLayer
        {
            Type = type,
            Height = heightInFeet,
            IsCumulonimbus = cloudTypeToken.Equals("CB", StringComparison.OrdinalIgnoreCase)
        };

        return true;
    }

    private static bool IsWeatherToken(string token)
    {
        return token.Equals("NSW", StringComparison.OrdinalIgnoreCase) || WeatherRegex.IsMatch(token);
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

        var fromDate = BuildDateOrNull(referenceDate, int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), 0);
        if (fromDate == null)
        {
            return false;
        }

        var toDate = BuildDateOrNull(fromDate.Value, int.Parse(match.Groups[3].Value), int.Parse(match.Groups[4].Value), 0);
        if (toDate == null)
        {
            return false;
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

        return BuildDateOrNull(
            referenceDate,
            int.Parse(match.Groups[1].Value),
            int.Parse(match.Groups[2].Value),
            int.Parse(match.Groups[3].Value));
    }

    // Expects the ddHHmmZ format already validated by the header regex.
    private static DateTimeOffset?     ParseIssuedAt(string issuedAtText, DateTimeOffset referenceDate)
    {
        return BuildDateOrNull(
                referenceDate,
            int.Parse(issuedAtText[..2]),
            int.Parse(issuedAtText.AsSpan(2, 2)),
            int.Parse(issuedAtText.AsSpan(4, 2)));
    }

    // TAF times only contain day, hour and minute, so the month is inferred from the reference date:
    // the candidate in the previous, same or next month that lies closest to it is used.
    // Hour 24 is allowed because validity periods may end at 2400.
    private static DateTimeOffset? BuildDateOrNull(DateTimeOffset referenceDate, int day, int hour, int minute)
    {
        if (day < 1 || day > 31 || hour is < 0 or > 24 || minute is < 0 or > 59)
        {
            return null;
        }

        var referenceUtc = referenceDate.ToUniversalTime();
        var monthStart = new DateTimeOffset(referenceUtc.Year, referenceUtc.Month, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset? best = null;

        foreach (var monthOffset in new[] { -1, 0, 1 })
        {
            var month = monthStart.AddMonths(monthOffset);
            if (day > DateTime.DaysInMonth(month.Year, month.Month))
            {
                continue;
            }

            var candidate = new DateTimeOffset(month.Year, month.Month, day, 0, 0, 0, TimeSpan.Zero)
                .AddHours(hour)
                .AddMinutes(minute);

            if (best == null || (candidate - referenceUtc).Duration() < (best.Value - referenceUtc).Duration())
            {
                best = candidate;
            }
        }

        return best;
    }

    private static string ExtractTafPayload(string rawTaf)
    {
        var lines = rawTaf
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var tafLineIndex = Array.FindIndex(lines, line => line.StartsWith("TAF", StringComparison.OrdinalIgnoreCase));

        if (tafLineIndex < 0)
            throw new TafParsingException("No TAF payload found in the provided content.");

        return WhitespaceRegex.Replace(string.Join(" ", lines[tafLineIndex..]), " ").Trim();
    }
}
