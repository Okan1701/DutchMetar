using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Exceptions;
using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Processing.Interfaces;

namespace DutchMetar.Core.Tests.Features.DataWarehouse.Features.Taf.Processing;

public partial class RawTafFileParserTests
{
    private readonly IRawTafFileParser _parser = new RawTafFileParser();
    private static readonly DateTimeOffset ReferenceDate = new(2025, 3, 15, 5, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ParseRawTafToEntity_WithEhrdPayload_MapsAllFieldsCorrectly()
    {
        var result = _parser.ParseRawTafToEntity(EhrdTafPayload, ReferenceDate);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHRD", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
        Assert.Equal(new DateTimeOffset(2025, 3, 15, 4, 58, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.False(result.IsAmended);
        Assert.False(result.IsCorrected);
        Assert.Equal(new DateTimeOffset(2025, 3, 15, 6, 0, 0, TimeSpan.Zero), result.ValidFrom);
        Assert.Equal(new DateTimeOffset(2025, 3, 16, 12, 0, 0, TimeSpan.Zero), result.ValidTo);
        Assert.Equal(
            "TAF EHRD 150458Z 1506/1612 03006KT CAVOK PROB30 TEMPO 1506/1511 -SHRA FEW080CB BECMG 1512/1514 02012KT BECMG 1519/1521 02006KT=",
            result.RawTaf);
        Assert.Equal(4, result.Forecasts.Count);

        var header = result.Forecasts.Single(x => x.IsHeaderSegment);
        Assert.Equal(Domain.Enums.TafForecastType.None, header.ForecastType);
        Assert.Null(header.ProbabilityPercent);
        Assert.Equal(30, header.WindDirection);
        Assert.Equal(6, header.WindSpeedKnots);
        Assert.True(header.IsCavok);

        var probTempo = result.Forecasts.Single(x => x.ProbabilityPercent == 30);
        Assert.Equal(Domain.Enums.TafForecastType.Tempo, probTempo.ForecastType);
        Assert.Equal("-SHRA", probTempo.WeatherTokens);
        Assert.Single(probTempo.CloudLayers);
        Assert.False(result.IsNil);
    }

    [Fact]
    public void ParseRawTafToEntity_WithFromGroup_HasNoValidTo()
    {
        var result = _parser.ParseRawTafToEntity("TAF EHAM 101100Z 1012/1112 24010KT 9999 SCT030 FM101800 20008KT 9999 BKN020=", ReferenceDate);

        var fromGroup = result.Forecasts.Single(x => x.ForecastType == Domain.Enums.TafForecastType.From);
        Assert.NotNull(fromGroup.ValidFrom);
        Assert.Null(fromGroup.ValidTo);
    }

    [Fact]
    public void ParseRawTafToEntity_WithVerticalVisibility_MapsToOtherCloudLayerType()
    {
        var result = _parser.ParseRawTafToEntity("TAF EHAM 101100Z 1012/1112 00000KT 0300 FG VV002=", ReferenceDate);

        var header = result.Forecasts.Single();
        var layer = Assert.Single(header.CloudLayers);
        Assert.Equal(Domain.Enums.CloudLayerType.Other, layer.Type);
        Assert.Equal(200, layer.Height);
        Assert.Equal("FG", header.WeatherTokens);
    }

    [Theory]
    [InlineData("00000KT", null, 0)]
    [InlineData("VRB02KT", null, 2)]
    [InlineData("24010KT", 240, 10)]
    public void ParseRawTafToEntity_WithWind_MapsDirectionAndSpeed(string windToken, int? expectedDirection, int expectedSpeed)
    {
        var result = _parser.ParseRawTafToEntity($"TAF EHAM 101100Z 1012/1112 {windToken}         9999 SCT030=", ReferenceDate);

        var header = result.Forecasts.Single();
        Assert.Equal(expectedDirection, header.WindDirection);
        Assert.Equal(expectedSpeed, header.WindSpeedKnots);
    }

    [Fact]
    public void ParseRawTafToEntity_WithMultipleSpaces_NormalizesRawTaf()
    {
        var result = _parser.ParseRawTafToEntity("TAF EHAM 101100Z    1012/1112   24010KT    9999   SCT030=", ReferenceDate);

        Assert.Equal("TAF EHAM 101100Z 1012/1112 24010KT 9999 SCT030=", result.RawTaf);
    }

    [Theory]
    [InlineData("TAF EHAM 101100Z NIL=", false, false)]
    [InlineData("TAF AMD EHRD 101430Z NIL=", true, false)]
    [InlineData("TAF COR EHGG 101100Z NIL=", false, true)]
    public void ParseRawTafToEntity_WithNilPayload_SetsIsNil(string rawTaf, bool isAmended, bool isCorrected)
    {
        var result = _parser.        ParseRawTafToEntity(rawTaf, ReferenceDate);

        Assert.True(result.IsNil);
        Assert.Equal(isAmended, result.IsAmended);
        Assert.Equal(isCorrected, result.IsCorrected);
        Assert.Null(result.ValidFrom);
        Assert.Null(result.ValidTo);
    }

    [Fact]
    public void ParseRawTafToEntity_WithTncbPayload_MapsAllFieldsCorrectly()
    {
        var result = _parser.        ParseRawTafToEntity(TncbTafPayload, ReferenceDate);

        Assert.NotNull(result.Airport);
        Assert.Equal("TNCB", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
                Assert.Equal(new DateTimeOffset(2025, 3, 15, 4, 58, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.Equal(
            "TAF TNCB 150458Z 1506/1612 08012KT 9999 FEW018 PROB30 TEMPO 1512/1522 6000 SHRA SCT016CB PROB40 TEMPO 1606/1612 4000 SHRA SCT016CB=",
            result.RawTaf);
        Assert.Equal(3, result.Forecasts.Count);

        var header = result.Forecasts.Single(x => x.IsHeaderSegment);
        Assert.Equal(80, header.WindDirection);
        Assert.Equal(12, header.WindSpeedKnots);
        Assert.Equal(9999, header.VisibilityMeters);

        var prob40 = result.Forecasts.Single(x => x.ProbabilityPercent == 40);
        Assert.Equal(Domain.Enums.TafForecastType.Tempo, prob40.ForecastType);
        Assert.Equal("SHRA", prob40.WeatherTokens);
    }

    [Fact]
    public void ParseRawTafToEntity_WithEhggPayload_MapsAllFieldsCorrectly()
    {
        var result = _parser.        ParseRawTafToEntity(EhggTafPayload, ReferenceDate);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHGG", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
                Assert.Equal(new DateTimeOffset(2025, 3, 15, 7, 39, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.True(result.IsAmended);
        Assert.False(result.IsCorrected);
        Assert.Equal(
            "TAF AMD EHGG 150739Z 1507/1612 33004KT 9999 BKN007 TEMPO 1507/1512 7000 SHRA FEW090CB BECMG 1509/1512 02010KT CAVOK BECMG 1521/1524 34003KT=",
            result.RawTaf);
    }

    [Fact]
    public void ParseRawTafToEntity_WithUnparseableIssueTime_LeavesIssuedAtNull()
    {
        var result = _parser.ParseRawTafToEntity(InvalidIssuedAtTafPayload, ReferenceDate);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHRD", result.Airport!.Icao);
        Assert.Null(result.IssuedAt);
        Assert.Equal("TAF EHRD 999999Z 1506/1612 03006KT CAVOK", result.RawTaf);
    }

    [Fact]
    public void ParseRawTafToEntity_WithOldReferenceDate_UsesReferenceMonthAndYear()
    {
        var result = _parser.ParseRawTafToEntity(
            "TAF EHAM 312300Z 0100/0206 24010KT 9999 SCT030=",
            new DateTimeOffset(2024, 12, 31, 23, 30, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2024, 12, 31, 23, 0, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.Equal(new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero), result.ValidFrom);
        Assert.Equal(new DateTimeOffset(2025, 1, 2, 6, 0, 0, TimeSpan.Zero), result.ValidTo);
    }

    [Fact]
    public void ParseRawTafToEntity_WithPreviousMonthIssueDayBeyondReferenceMonthLength_UsesPreviousMonth()
    {
        var result = _parser.ParseRawTafToEntity(
            "TAF EHAM 312300Z 0100/0206 24010KT 9999 SCT030=",
            new DateTimeOffset(2025, 2, 1, 0, 10, 0, TimeSpan.Zero));

        Assert.Equal(new DateTimeOffset(2025, 1, 31, 23, 0, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.Equal(new DateTimeOffset(2025, 2, 1, 0, 0, 0, TimeSpan.Zero), result.ValidFrom);
        Assert.Equal(new DateTimeOffset(2025, 2, 2, 6, 0, 0, TimeSpan.Zero), result.ValidTo);
    }

    [Theory]
    [MemberData(nameof(KnmiRawTafSamples))]
    public void ParseRawTafToEntity_WithProvidedKnmiSample_MapsExpectedCoreFields(
        string rawTaf,
        string expectedIcao,
        int expectedIssueDay,
        int expectedIssueHour,
        int expectedIssueMinute,
        int expectedForecastCount,
        int expectedValidFromDay,
        int expectedValidFromHour,
        int expectedValidToDay,
        int expectedValidToHour,
        bool expectedIsNil,
        bool expectedHasProb30,
        bool expectedHasProb40)
    {
        var result = _parser.ParseRawTafToEntity(rawTaf, ReferenceDate);

        Assert.NotNull(result.Airport);
        Assert.Equal(expectedIcao, result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
        Assert.NotNull(result.IssuedAt);
        Assert.Equal(expectedIssueDay, result.IssuedAt!.Value.Day);
        Assert.Equal(expectedIssueHour, result.IssuedAt!.Value.Hour);
        Assert.Equal(expectedIssueMinute, result.IssuedAt!.Value.Minute);
        Assert.Equal(expectedForecastCount, result.Forecasts.Count);

        if (expectedIsNil)
        {
            Assert.Null(result.ValidFrom);
            Assert.Null(result.ValidTo);
            var nilHeader = Assert.Single(result.Forecasts);
            Assert.True(nilHeader.IsHeaderSegment);
            Assert.Equal(Domain.Enums.TafForecastType.None, nilHeader.ForecastType);
            Assert.Null(nilHeader.ProbabilityPercent);
            return;
        }

        Assert.NotNull(result.ValidFrom);
        Assert.NotNull(result.ValidTo);
        Assert.Equal(expectedValidFromDay, result.ValidFrom!.Value.Day);
        Assert.Equal(expectedValidFromHour, result.ValidFrom!.Value.Hour);
        Assert.Equal(expectedValidToDay, result.ValidTo!.Value.Day);
        Assert.Equal(expectedValidToHour, result.ValidTo!.Value.Hour);

        Assert.Contains(result.Forecasts, x => x.IsHeaderSegment);

        Assert.Equal(expectedHasProb30, result.Forecasts.Any(x => x.ProbabilityPercent == 30));
        Assert.Equal(expectedHasProb40, result.Forecasts.Any(x => x.ProbabilityPercent == 40));
    }

    [Fact]
    public void ParseRawTafToEntity_WithNullInput_ThrowsTafParsingException()
    {
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity(null!, ReferenceDate));
    }

    [Fact]
    public void ParseRawTafToEntity_WithEmptyInput_ThrowsTafParsingException()
    {
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity(string.Empty, ReferenceDate));
    }

    [Fact]
    public void ParseRawTafToEntity_WithMissingTafKeyword_ThrowsTafParsingException()
    {
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity("ZCZC\nFT150500         EHRD", ReferenceDate));
    }
}
