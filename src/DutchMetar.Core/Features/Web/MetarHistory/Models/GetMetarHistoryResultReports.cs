namespace DutchMetar.Core.Features.Web.MetarHistory.Models;

public class GetMetarHistoryResultReports
{
    public required  int MetarId { get; set; }
    
    public required string RawMetar { get; set; }
    
    public DateTimeOffset IssuedAt { get; set; }
}