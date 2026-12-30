using System.ComponentModel.DataAnnotations;
using DutchMetar.Core.Domain.Constants;

namespace DutchMetar.Core.Domain.Entities;

public class Taf : Entity
{
    public int AirportId { get; set; }

    public Airport? Airport { get; set; }
    
    public DateTimeOffset? IssuedAt { get; set; }

    public DateTimeOffset? ValidFrom { get; set; }

    public DateTimeOffset? ValidTo { get; set; }

    public bool IsAmended { get; set; }

    public bool IsCorrected { get; set; }

    public bool IsNil { get; set; }
    
    [MaxLength(int.MaxValue)]
    public required string RawTaf { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? Source { get; set; }

    [MaxLength(EntityConstants.DefaultMaxStringLength)]
    public string? SourceFileName { get; set; }

    public bool IsReprocessingRequired { get; set; }

    public ICollection<TafForecast> Forecasts { get; set; } = [];
}