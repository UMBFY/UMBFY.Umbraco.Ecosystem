using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>Immutable approval/rejection decision. Never edit after recording.</summary>
public sealed class ApprovalDecision
{
    public ApprovalDecision(
        Guid id,
        Guid approvalRequestId,
        ApprovalDecisionKind decision,
        string actor,
        DateTimeOffset decidedUtc,
        string planFingerprint,
        string? comment = null,
        bool destructiveAcknowledged = false,
        bool criticalRiskAcknowledged = false)
    {
        Id = id;
        ApprovalRequestId = approvalRequestId;
        Decision = decision;
        Actor = Ensure.NotEmpty(actor, nameof(actor)).Trim();
        DecidedUtc = decidedUtc;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        Comment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        DestructiveAcknowledged = destructiveAcknowledged;
        CriticalRiskAcknowledged = criticalRiskAcknowledged;
    }

    public Guid Id { get; }
    public Guid ApprovalRequestId { get; }
    public ApprovalDecisionKind Decision { get; }
    public string Actor { get; }
    public DateTimeOffset DecidedUtc { get; }
    public string PlanFingerprint { get; }
    public string? Comment { get; }
    public bool DestructiveAcknowledged { get; }
    public bool CriticalRiskAcknowledged { get; }
}
