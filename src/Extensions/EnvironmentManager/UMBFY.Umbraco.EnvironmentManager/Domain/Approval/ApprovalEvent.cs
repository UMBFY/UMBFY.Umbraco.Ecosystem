using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>Append-only governance audit event. Never rewrite history.</summary>
public sealed class ApprovalEvent
{
    public ApprovalEvent(
        Guid id,
        ApprovalEventKind kind,
        string actor,
        DateTimeOffset occurredUtc,
        Guid planId,
        string planFingerprint,
        Guid approvalRequestId,
        Guid? targetEnvironmentId = null,
        string? policyVersion = null,
        string? reason = null,
        string? metadata = null)
    {
        Id = id;
        Kind = kind;
        Actor = Ensure.NotEmpty(actor, nameof(actor)).Trim();
        OccurredUtc = occurredUtc;
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        ApprovalRequestId = approvalRequestId;
        TargetEnvironmentId = targetEnvironmentId;
        PolicyVersion = string.IsNullOrWhiteSpace(policyVersion) ? null : policyVersion.Trim();
        Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        Metadata = string.IsNullOrWhiteSpace(metadata) ? null : metadata.Trim();
    }

    public Guid Id { get; }
    public ApprovalEventKind Kind { get; }
    public string Actor { get; }
    public DateTimeOffset OccurredUtc { get; }
    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public Guid ApprovalRequestId { get; }
    public Guid? TargetEnvironmentId { get; }
    public string? PolicyVersion { get; }
    public string? Reason { get; }
    public string? Metadata { get; }
}
