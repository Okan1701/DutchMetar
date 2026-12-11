namespace DutchMetar.Core.Features.Web.AirportSummary.Models;

public class AirportForecast
{
    public required string RawTaf { get; set; }
    
    public DateTimeOffset IssuedAt { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsAmended { get; set; }

    public bool IsCorrected { get; set; }

    public bool IsNil { get; set; }

    public ICollection<AirportForecastDetail> Forecasts { get; set; } = [];
}