namespace DutchMetar.Core.Features.Web.TafHistory.Models;

public class GetTafHistoryResultReport
{
    public required int TafId { get; set; }

    public required string RawTaf { get; set; }

    public DateTimeOffset? IssuedAt { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsAmended { get; set; }

    public bool IsCorrected { get; set; }
}
