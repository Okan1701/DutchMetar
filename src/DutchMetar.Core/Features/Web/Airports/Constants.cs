namespace DutchMetar.Core.Features.Web.Airports;

public static class Constants
{
    public const string KnmiSource = "KNMI";
    public const string AviationWeatherSource = "AviationWeather.gov";

    public static IReadOnlyList<string> AviationWeatherStationIcaos { get; } = Array.AsReadOnly(
    [
        "EHAK", "EHDB", "EHDL", "EHDV", "EHEH", "EHFD", "EHFS", "EHFZ", "EHGR",
        "EHHW", "EHJA", "EHJR", "EHKD", "EHKV", "EHLW", "EHMA", "EHMG", "EHPG",
        "EHQE", "EHQN", "EHQS", "EHQW", "EHSA", "EHSB", "EHSC", "EHSG", "EHTW",
        "EHVB", "EHVK", "EHVL", "EHWO"
    ]);
}