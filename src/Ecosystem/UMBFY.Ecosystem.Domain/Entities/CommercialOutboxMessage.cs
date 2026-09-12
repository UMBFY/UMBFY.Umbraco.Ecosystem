using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

public sealed class CommercialOutboxMessage
{
    public Guid Id { get; set; }

    public required string Type { get; set; }

    public Guid AggregateId { get; set; }

    public required string PayloadJson { get; set; }

    public CommercialOutboxStatus Status { get; set; } = CommercialOutboxStatus.Pending;

    public int Attempts { get; set; }

    public string? LastError { get; set; }

    public OperationalErrorCategory ErrorCategory { get; set; } = OperationalErrorCategory.None;

    public string? CorrelationId { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset? ProcessedUtc { get; set; }

    public DateTimeOffset? LastAttemptUtc { get; set; }

    public DateTimeOffset AvailableUtc { get; set; }
}
