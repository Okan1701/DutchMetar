using System.Globalization;
using System.Text.Json;
using DutchMetar.Core.Domain.Entities;
using DutchMetar.Core.Domain.Enums;
using DutchMetar.Core.Features.Web.Airports;
using DutchMetar.Core.Features.Web.Airports.Infrastructure.Clients.Contracts;
using DutchMetar.Core.Features.Web.Airports.Models;
using DutchMetar.Core.Helpers;
using AirportSummaryModel = DutchMetar.Core.Features.Web.Airports.Models.Airport;

namespace DutchMetar.Core.Features.Web.Airports.Infrastructure.Mappers;

public static class AviationWeatherMapper
{
    public static AirportSummaryModel Map(AviationWeatherMetar report)
    {
        if (string.IsNullOrWhiteSpace(report.Icao) || string.IsNullOrWhiteSpace(report.RawObservation) ||
            report.ObservationTime is null or < -62135596800 or > 253402300799)
        {
            throw new JsonException("AviationWeather returned a METAR without a valid station, observation, or time.");
        }

        var clouds = (report.Clouds ?? [])
            .Where(x => x.Base.HasValue)
            .Select(x => new MetarCloudLayer
            {
                Type = x.Cover switch
                {
                    "FEW" => CloudLayerType.Few,
                    "SCT" => CloudLayerType.Scattered,
                    "BKN" => CloudLayerType.Broken,
                    "OVC" => CloudLayerType.Overcast,
                    _ => CloudLayerType.Other
                },
                Height = x.Base!.Value
            }).ToArray();
        var metar = new Metar
        {
            RawMetar = report.RawObservation,
            IssuedAt = DateTimeOffset.FromUnixTimeSeconds(report.ObservationTime.Value),
            WindDirection = ReadInteger(report.WindDirection),
            WindSpeedKnots = report.WindSpeed,
            WindSpeedGustsKnots = report.WindGust,
            VisibilityMeters = ReadVisibility(report.Visibility),
            TemperatureCelsius = Round(report.Temperature),
            DewpointCelsius = Round(report.Dewpoint),
            AltimeterValue = Round(report.Altimeter),
            NoCloudsDetected = report.Cover is "NCD" or "NSC" or "SKC" or "CLR",
            CloudLayers = clouds
        };
        return new AirportSummaryModel
        {
            Icao = report.Icao,
            Name = report.Name,
            Source = Constants.AviationWeatherSource,
            HasHistory = false,
            LastUpdated = report.ReceiptTime ?? metar.IssuedAt,
            MeteoCondition = MeteoConditionsHelper.GetMeteoCondition(metar),
            LatestWeather = new AirportCurrentMetar
            {
                RawMetar = metar.RawMetar,
                IssuedAt = metar.IssuedAt,
                WindDirection = metar.WindDirection,
                WindSpeedKnots = metar.WindSpeedKnots,
                WindSpeedGustsKnots = metar.WindSpeedGustsKnots,
                VisibilityMeters = metar.VisibilityMeters,
                TemperatureCelsius = metar.TemperatureCelsius,
                DewpointCelsius = metar.DewpointCelsius,
                AltimeterValue = metar.AltimeterValue,
                NoCloudsDetected = metar.NoCloudsDetected,
                Ceilings = clouds.Select(x => new AirportMetarCeiling { Type = x.Type, Height = x.Height }).ToArray()
            }
        };
    }

    private static int? ReadInteger(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var result) ? result : null;

    private static int? ReadVisibility(JsonElement value)
    {
        var text = value.ValueKind switch
        {
            JsonValueKind.Number => value.GetRawText(),
            JsonValueKind.String => value.GetString(),
            _ => null
        };
        if (text?.EndsWith('+') == true)
        {
            return null;
        }

        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var miles) && miles >= 0
            ? (int)Math.Round(miles * 1609.344m, MidpointRounding.AwayFromZero)
            : null;
    }

    private static int? Round(decimal? value) =>
        value.HasValue ? (int)Math.Round(value.Value, MidpointRounding.AwayFromZero) : null;
}
