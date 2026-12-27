using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>Pure factory for approval requests bound to an immutable ENV-07 plan.</summary>
public sealed class ApprovalRequestFactory
{
    private readonly ApprovalPolicyEvaluator _policyEvaluator;

    public ApprovalRequestFactory(ApprovalPolicyEvaluator? policyEvaluator = null)
    {
        _policyEvaluator = policyEvaluator ?? new ApprovalPolicyEvaluator();
    }

    public ApprovalRequest Create(
        PromotionPlan plan,
        string requestedBy,
        DateTimeOffset? requestedUtc = null,
        Guid? requestId = null,
        string? targetRemoteIdentity = null,
        DeploymentRule rule = DeploymentRule.Approval)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotEmpty(requestedBy, nameof(requestedBy));

        ApprovalRequirement requirement = _policyEvaluator.Evaluate(plan, rule);
        DateTimeOffset utc = requestedUtc ?? DateTimeOffset.UtcNow;
        Guid id = requestId ?? Guid.NewGuid();
        string fingerprint = ApprovalFingerprint.ComputeRequest(
            ApprovalSchemaVersion.CurrentLabel,
            _policyEvaluator.Policy.PolicyVersion,
            plan.Id,
            plan.PlanFingerprint,
            requirement.MinimumApprovals,
            requirement.SelfApprovalAllowed,
            requirement.DestructiveAcknowledgementRequired,
            requirement.CriticalAcknowledgementRequired);

        DateTimeOffset? expires = _policyEvaluator.Policy.ApprovalValidity is TimeSpan validity
            ? utc.Add(validity)
            : null;

        var requestedEvent = new ApprovalEvent(
            Guid.NewGuid(),
            ApprovalEventKind.ApprovalRequested,
            requestedBy.Trim(),
            utc,
            plan.Id,
            plan.PlanFingerprint,
            id,
            plan.TargetEnvironmentId,
            _policyEvaluator.Policy.PolicyVersion,
            reason: null,
            metadata: $"requiredApprovals={requirement.MinimumApprovals}");

        return new ApprovalRequest(
            id,
            plan.Id,
            plan.PlanFingerprint,
            plan.SourceEnvironmentId,
            plan.TargetEnvironmentId,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            plan.ImpactFingerprint,
            plan.SchemaVersion,
            plan.PolicyVersion,
            ApprovalSchemaVersion.CurrentLabel,
            _policyEvaluator.Policy.PolicyVersion,
            requestedBy.Trim(),
            utc,
            ApprovalRequestStatus.Pending,
            plan.Summary.OverallRisk,
            plan.Summary.DestructiveSteps,
            plan.Summary.Critical,
            plan.Summary.High,
            requirement,
            fingerprint,
            Array.Empty<ApprovalDecision>(),
            [requestedEvent],
            expires,
            targetRemoteIdentity: targetRemoteIdentity ?? plan.TargetRemoteIdentity);
    }
}
