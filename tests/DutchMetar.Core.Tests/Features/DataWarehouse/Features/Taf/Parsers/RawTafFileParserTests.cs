using DutchMetar.Core.Features.DataWarehouse.Features.Taf.Parsers;

namespace DutchMetar.Core.Tests.Features.DataWarehouse.Features.Taf.Parsers;

public partial class RawTafFileParserTests
{
    private readonly IRawTafFileParser _parser = new RawTafFileParser();

    [Fact]
    public void ParseRawTafToEntity_WithEhrdPayload_MapsAllFieldsCorrectly()
    {
        var result = _parser.ParseRawTafToEntity(EhrdTafPayload, null);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHRD", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
        Assert.Equal(new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 15, 4, 58, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.False(result.IsAmended);
        Assert.False(result.IsCorrected);
        Assert.Equal(new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 15, 6, 0, 0, TimeSpan.Zero), result.ValidFrom);
        Assert.Equal(new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 16, 12, 0, 0, TimeSpan.Zero), result.ValidTo);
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
    }

    [Fact]
    public void ParseRawTafToEntity_WithTncbPayload_MapsAllFieldsCorrectly()
    {
        var result = _parser.ParseRawTafToEntity(TncbTafPayload, null);

        Assert.NotNull(result.Airport);
        Assert.Equal("TNCB", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
        Assert.Equal(new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 15, 4, 58, 0, TimeSpan.Zero), result.IssuedAt);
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
        var result = _parser.ParseRawTafToEntity(EhggTafPayload, null);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHGG", result.Airport!.Icao);
        Assert.Equal(0, result.AirportId);
        Assert.Equal(new DateTimeOffset(DateTimeOffset.UtcNow.Year, DateTimeOffset.UtcNow.Month, 15, 7, 39, 0, TimeSpan.Zero), result.IssuedAt);
        Assert.True(result.IsAmended);
        Assert.False(result.IsCorrected);
        Assert.Equal(
            "TAF AMD EHGG 150739Z 1507/1612 33004KT 9999 BKN007 TEMPO 1507/1512 7000 SHRA FEW090CB BECMG 1509/1512 02010KT CAVOK BECMG 1521/1524 34003KT=",
            result.RawTaf);
    }

    [Fact]
    public void ParseRawTafToEntity_WithUnparseableIssueTimeAndNoFileDate_LeavesIssuedAtNull()
    {
        var result = _parser.ParseRawTafToEntity(InvalidIssuedAtTafPayload, null);

        Assert.NotNull(result.Airport);
        Assert.Equal("EHRD", result.Airport!.Icao);
        Assert.Null(result.IssuedAt);
        Assert.Equal("TAF EHRD 999999Z 1506/1612 03006KT CAVOK", result.RawTaf);
    }

    [Fact]
    public void ParseRawTafToEntity_WithUnparseableIssueTimeAndFileName_KeepsIssuedAtNull()
    {
        var result = _parser.ParseRawTafToEntity(InvalidIssuedAtTafPayload, "taf_202610150500_ehrd.txt");

        Assert.Null(result.IssuedAt);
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
        var result = _parser.ParseRawTafToEntity(rawTaf, null);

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
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity(null!, null));
    }

    [Fact]
    public void ParseRawTafToEntity_WithEmptyInput_ThrowsTafParsingException()
    {
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity(string.Empty, null));
    }

    [Fact]
    public void ParseRawTafToEntity_WithMissingTafKeyword_ThrowsTafParsingException()
    {
        Assert.Throws<TafParsingException>(() => _parser.ParseRawTafToEntity("ZCZC\nFT150500 EHRD", null));
    }
}
