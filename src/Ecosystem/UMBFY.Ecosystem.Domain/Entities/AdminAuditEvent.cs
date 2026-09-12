using UMBFY.Ecosystem.Domain.Enums;

namespace UMBFY.Ecosystem.Domain.Entities;

/// <summary>Immutable privileged-operation audit record for Admin Portal.</summary>
public sealed class AdminAuditEvent
{
    public Guid Id { get; set; }

    public DateTimeOffset TimestampUtc { get; set; }

    public Guid? OperatorId { get; set; }

    public string? OperatorEmail { get; set; }

    public required string Action { get; set; }

    public required string TargetType { get; set; }

    public string? TargetId { get; set; }

    public AdminAuditOutcome Outcome { get; set; }

    public string? Reason { get; set; }

    public string? CorrelationId { get; set; }

    public string? DetailJson { get; set; }
}
