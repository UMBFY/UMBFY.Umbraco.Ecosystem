using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>
/// Pure governance evaluation over ENV-07 plan + approval request + freshness/preflight.
/// Controllers must not implement this logic. Does not mutate environments.
/// </summary>
public sealed class GovernanceEvaluator
{
    private readonly ApprovalPolicyEvaluator _policyEvaluator;

    public GovernanceEvaluator(ApprovalPolicyEvaluator? policyEvaluator = null)
    {
        _policyEvaluator = policyEvaluator ?? new ApprovalPolicyEvaluator();
    }

    public ApprovalRequirement EvaluateRequirement(PromotionPlan plan) => _policyEvaluator.Evaluate(plan);

    public GovernanceEvaluation EvaluateRequestability(
        PromotionPlan plan,
        PlanFreshnessResult freshness,
        PreflightResult? preflight,
        ApprovalRequest? existingPending)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(freshness, nameof(freshness));
        ApprovalRequirement requirement = _policyEvaluator.Evaluate(plan);
        var reasons = new List<string>();

        if (plan.Status == PlanStatus.Blocked || plan.PlanningReadiness == Impact.PlanningReadiness.Blocked || plan.Blockers.Count > 0)
        {
            reasons.Add("PlanBlocked");
        }

        if (plan.Status == PlanStatus.Superseded)
        {
            reasons.Add("PlanSuperseded");
        }

        if (plan.Status == PlanStatus.Stale || freshness.State is FreshnessState.SourceChanged or FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            reasons.Add("PlanStale");
        }

        if (freshness.State == FreshnessState.IdentityMismatch)
        {
            reasons.Add("IdentityMismatch");
        }

        if (preflight is null)
        {
            reasons.Add("PreflightRequired");
        }
        else if (preflight.Status == PreflightStatus.Failed)
        {
            reasons.Add("PreflightFailed");
        }

        if (existingPending is { Status: ApprovalRequestStatus.Pending })
        {
            reasons.Add("PendingRequestExists");
        }

        bool canRequest = reasons.Count == 0;
        return new GovernanceEvaluation(
            canRequestApproval: canRequest,
            canApprove: false,
            canReject: false,
            canCancel: false,
            approvalSatisfied: false,
            executionEligibility: canRequest ? ExecutionEligibilityStatus.NotApproved : MapBlockedEligibility(reasons),
            reasons: reasons,
            requirement: requirement);
    }

    public GovernanceEvaluation EvaluateDecision(
        PromotionPlan plan,
        ApprovalRequest request,
        PlanFreshnessResult freshness,
        PreflightResult preflight,
        string actor,
        bool destructiveAcknowledged,
        bool criticalRiskAcknowledged,
        DateTimeOffset nowUtc)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(request, nameof(request));
        Ensure.NotNull(freshness, nameof(freshness));
        Ensure.NotNull(preflight, nameof(preflight));
        Ensure.NotEmpty(actor, nameof(actor));

        var reasons = new List<string>();
        if (request.Status != ApprovalRequestStatus.Pending)
        {
            reasons.Add($"RequestNotPending:{request.Status}");
        }

        if (!string.Equals(plan.PlanFingerprint, request.PlanFingerprint, StringComparison.Ordinal))
        {
            reasons.Add("PlanFingerprintMismatch");
        }

        if (plan.Status is PlanStatus.Stale or PlanStatus.Superseded or PlanStatus.Blocked)
        {
            reasons.Add($"PlanStatus:{plan.Status}");
        }

        if (freshness.State is FreshnessState.SourceChanged or FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            reasons.Add("PlanStale");
        }

        if (freshness.State == FreshnessState.IdentityMismatch)
        {
            reasons.Add("IdentityMismatch");
        }

        if (preflight.Status == PreflightStatus.Failed)
        {
            reasons.Add("PreflightFailed");
        }

        if (request.ExpiresUtc is DateTimeOffset exp && exp <= nowUtc)
        {
            reasons.Add("ApprovalExpired");
        }

        if (!request.Requirement.SelfApprovalAllowed
            && string.Equals(actor.Trim(), request.RequestedBy, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add("SelfApprovalNotAllowed");
        }

        if (plan.CreatedBy is string creator
            && !request.Requirement.SelfApprovalAllowed
            && string.Equals(actor.Trim(), creator, StringComparison.OrdinalIgnoreCase))
        {
            reasons.Add("SelfApprovalNotAllowed");
        }

        if (request.Requirement.DestructiveAcknowledgementRequired && !destructiveAcknowledged)
        {
            reasons.Add("DestructiveAcknowledgementRequired");
        }

        if (request.Requirement.CriticalAcknowledgementRequired && !criticalRiskAcknowledged)
        {
            reasons.Add("CriticalAcknowledgementRequired");
        }

        if (request.Decisions.Any(d =>
                string.Equals(d.Actor, actor.Trim(), StringComparison.OrdinalIgnoreCase)
                && d.Decision == ApprovalDecisionKind.Approve))
        {
            reasons.Add("DuplicateApproval");
        }

        bool canApprove = reasons.Count == 0;

        // Reject is allowed while pending when fingerprint still matches (acknowledgements not required to reject).
        bool canReject = request.Status == ApprovalRequestStatus.Pending
                         && string.Equals(plan.PlanFingerprint, request.PlanFingerprint, StringComparison.Ordinal)
                         && plan.Status is not PlanStatus.Superseded
                         && freshness.State != FreshnessState.IdentityMismatch;

        bool approvalSatisfied = request.ReceivedApprovals >= request.Requirement.MinimumApprovals
                                 && request.Status == ApprovalRequestStatus.Approved;

        return new GovernanceEvaluation(
            canRequestApproval: false,
            canApprove: canApprove,
            canReject: canReject,
            canCancel: request.Status == ApprovalRequestStatus.Pending,
            approvalSatisfied: approvalSatisfied,
            executionEligibility: MapEligibility(plan, request, freshness, preflight, nowUtc),
            reasons: reasons,
            requirement: request.Requirement);
    }

    public ExecutionEligibility EvaluateEligibility(
        PromotionPlan plan,
        ApprovalRequest? request,
        PlanFreshnessResult freshness,
        PreflightResult? preflight,
        DateTimeOffset nowUtc)
    {
        Ensure.NotNull(plan, nameof(plan));
        Ensure.NotNull(freshness, nameof(freshness));
        ExecutionEligibilityStatus status = MapEligibility(plan, request, freshness, preflight, nowUtc);
        var reasons = new List<string> { status.ToString() };
        if (request?.InvalidationReason is string inv)
        {
            reasons.Add(inv);
        }

        return new ExecutionEligibility(
            plan.Id,
            plan.PlanFingerprint,
            status,
            request?.Id,
            reasons,
            nowUtc);
    }

    public static ExecutionEligibilityStatus MapEligibility(
        PromotionPlan plan,
        ApprovalRequest? request,
        PlanFreshnessResult freshness,
        PreflightResult? preflight,
        DateTimeOffset nowUtc)
    {
        if (freshness.State == FreshnessState.IdentityMismatch)
        {
            return ExecutionEligibilityStatus.IdentityMismatch;
        }

        if (plan.Status == PlanStatus.Blocked || plan.Blockers.Count > 0)
        {
            return ExecutionEligibilityStatus.Blocked;
        }

        if (plan.Status == PlanStatus.Stale
            || freshness.State is FreshnessState.SourceChanged or FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            return ExecutionEligibilityStatus.Stale;
        }

        if (preflight?.Status == PreflightStatus.Failed)
        {
            return ExecutionEligibilityStatus.PreflightFailed;
        }

        if (request is null)
        {
            return ExecutionEligibilityStatus.NotApproved;
        }

        if (request.Status == ApprovalRequestStatus.Rejected)
        {
            return ExecutionEligibilityStatus.Rejected;
        }

        if (request.Status == ApprovalRequestStatus.Cancelled)
        {
            return ExecutionEligibilityStatus.Cancelled;
        }

        if (request.Status == ApprovalRequestStatus.Invalidated)
        {
            return ExecutionEligibilityStatus.Invalidated;
        }

        if (request.ExpiresUtc is DateTimeOffset exp && exp <= nowUtc)
        {
            return ExecutionEligibilityStatus.ApprovalExpired;
        }

        if (!string.Equals(request.PlanFingerprint, plan.PlanFingerprint, StringComparison.Ordinal))
        {
            return ExecutionEligibilityStatus.Invalidated;
        }

        if (request.Status == ApprovalRequestStatus.Pending)
        {
            return ExecutionEligibilityStatus.Pending;
        }

        if (request.Status == ApprovalRequestStatus.Approved
            && request.ReceivedApprovals >= request.Requirement.MinimumApprovals
            && plan.Status == PlanStatus.Ready
            && preflight is { Status: PreflightStatus.Passed or PreflightStatus.PassedWithWarnings }
            && freshness.IsFresh)
        {
            return ExecutionEligibilityStatus.Eligible;
        }

        return ExecutionEligibilityStatus.NotApproved;
    }

    private static ExecutionEligibilityStatus MapBlockedEligibility(IReadOnlyList<string> reasons)
    {
        if (reasons.Contains("IdentityMismatch"))
        {
            return ExecutionEligibilityStatus.IdentityMismatch;
        }

        if (reasons.Contains("PlanStale"))
        {
            return ExecutionEligibilityStatus.Stale;
        }

        if (reasons.Contains("PreflightFailed") || reasons.Contains("PreflightRequired"))
        {
            return ExecutionEligibilityStatus.PreflightFailed;
        }

        if (reasons.Contains("PlanBlocked"))
        {
            return ExecutionEligibilityStatus.Blocked;
        }

        return ExecutionEligibilityStatus.NotApproved;
    }
}
