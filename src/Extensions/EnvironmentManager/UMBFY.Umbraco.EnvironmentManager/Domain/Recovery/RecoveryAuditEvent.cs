using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public sealed class RecoveryAuditEvent
{
    public RecoveryAuditEvent(
        Guid id,
        string kind,
        string actor,
        DateTimeOffset occurredUtc,
        Guid? executionId = null,
        Guid? planId = null,
        string? message = null,
        RecoveryFailureCode failureCode = RecoveryFailureCode.None)
    {
        Id = id;
        Kind = Ensure.NotEmpty(kind, nameof(kind)).Trim();
        Actor = Ensure.NotEmpty(actor, nameof(actor)).Trim();
        OccurredUtc = occurredUtc;
        ExecutionId = executionId;
        PlanId = planId;
        Message = string.IsNullOrWhiteSpace(message) ? null : message.Trim();
        FailureCode = failureCode;
    }

    public Guid Id { get; }
    public string Kind { get; }
    public string Actor { get; }
    public DateTimeOffset OccurredUtc { get; }
    public Guid? ExecutionId { get; }
    public Guid? PlanId { get; }
    public string? Message { get; }
    public RecoveryFailureCode FailureCode { get; }
}
