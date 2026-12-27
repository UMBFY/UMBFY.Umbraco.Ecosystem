using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-08 orchestration: immutable ENV-07 plan → governance → approval request/decision.
/// Mutates only package-owned approval records. Never executes plans or mutates Umbraco.
/// Actor identity must come from trusted server context — never client-supplied approver.
/// </summary>
public sealed class EnvironmentApprovalService : IEnvironmentApprovalService
{
    private readonly IEnvironmentPromotionPlanService _plans;
    private readonly IApprovalRequestStore _store;
    private readonly ApprovalRequestFactory _factory;
    private readonly GovernanceEvaluator _governance;
    private readonly ApprovalPolicyEvaluator _policy;
    private readonly IDeploymentRuleResolver? _rules;

    public EnvironmentApprovalService(
        IEnvironmentPromotionPlanService plans,
        IApprovalRequestStore store,
        ApprovalPolicyEvaluator? policyEvaluator = null,
        GovernanceEvaluator? governance = null,
        ApprovalRequestFactory? factory = null,
        IDeploymentRuleResolver? rules = null)
    {
        _plans = Ensure.NotNull(plans, nameof(plans));
        _store = Ensure.NotNull(store, nameof(store));
        ApprovalPolicyEvaluator evaluator = policyEvaluator ?? new ApprovalPolicyEvaluator();
        _policy = evaluator;
        _rules = rules;
        _governance = governance ?? new GovernanceEvaluator(evaluator);
        _factory = factory ?? new ApprovalRequestFactory(evaluator);
    }

    public async Task<ApprovalRequest> RequestApprovalAsync(
        Guid planId,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        PromotionPlan plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        PreflightResult preflight = await _plans.RunPreflightAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);

        ApprovalRequest? existing = await _store.GetLatestForPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        ApprovalRequest? pending = existing is { Status: ApprovalRequestStatus.Pending } ? existing : null;

        GovernanceEvaluation evaluation = _governance.EvaluateRequestability(plan, freshness, preflight, pending);
        if (!evaluation.CanRequestApproval)
        {
            throw new InvalidOperationException(
                "Approval request denied: " + string.Join("; ", evaluation.Reasons));
        }

        ApprovalRequest request = _factory.Create(
            plan,
            actor.Trim(),
            targetRemoteIdentity: plan.TargetRemoteIdentity,
            rule: await ResolveRuleAsync(plan, cancellationToken).ConfigureAwait(false));
        return await _store.SaveAsync(request, cancellationToken).ConfigureAwait(false);
    }

    public Task<ApprovalRequest?> GetRequestAsync(Guid requestId, CancellationToken cancellationToken = default) =>
        _store.GetByIdAsync(requestId, cancellationToken);

    public Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default) =>
        _store.GetLatestForPlanAsync(planId, cancellationToken);

    public async Task<IReadOnlyList<ApprovalEvent>> GetHistoryAsync(
        Guid requestId,
        CancellationToken cancellationToken = default)
    {
        ApprovalRequest request = await _store.GetByIdAsync(requestId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Approval request '{requestId}' was not found.");
        return request.Events
            .OrderBy(e => e.OccurredUtc)
            .ThenBy(e => e.Id)
            .ToArray();
    }

    public async Task<ApprovalRequest> ApproveAsync(
        Guid requestId,
        string actor,
        string? comment = null,
        bool destructiveAcknowledged = false,
        bool criticalRiskAcknowledged = false,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        ApprovalRequest request = await _store.GetByIdAsync(requestId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Approval request '{requestId}' was not found.");

        // Freshness / preflight revalidation at decision time
        PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(request.PlanId, cancellationToken)
            .ConfigureAwait(false);
        PreflightResult preflight = await _plans.RunPreflightAsync(request.PlanId, cancellationToken)
            .ConfigureAwait(false);
        PromotionPlan plan = await RequirePlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);

        // Invalidate if stale/identity before attempting approve
        ApprovalRequest? maybeInvalidated = await InvalidateIfNeededAsync(plan, request, freshness, cancellationToken)
            .ConfigureAwait(false);
        if (maybeInvalidated is not null && maybeInvalidated.Status != ApprovalRequestStatus.Pending)
        {
            throw new InvalidOperationException(
                maybeInvalidated.InvalidationReason ?? "Approval request is no longer pending.");
        }

        request = maybeInvalidated ?? request;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        GovernanceEvaluation evaluation = _governance.EvaluateDecision(
            plan,
            request,
            freshness,
            preflight,
            actor.Trim(),
            destructiveAcknowledged,
            criticalRiskAcknowledged,
            now);

        if (!evaluation.CanApprove)
        {
            throw new InvalidOperationException(
                "Approval denied: " + string.Join("; ", evaluation.Reasons));
        }

        var decision = new ApprovalDecision(
            Guid.NewGuid(),
            request.Id,
            ApprovalDecisionKind.Approve,
            actor.Trim(),
            now,
            plan.PlanFingerprint,
            comment,
            destructiveAcknowledged,
            criticalRiskAcknowledged);

        var events = new List<ApprovalEvent>(request.Events);
        if (destructiveAcknowledged && request.Requirement.DestructiveAcknowledgementRequired)
        {
            events.Add(new ApprovalEvent(
                Guid.NewGuid(),
                ApprovalEventKind.DestructiveRiskAcknowledged,
                actor.Trim(),
                now,
                plan.Id,
                plan.PlanFingerprint,
                request.Id,
                plan.TargetEnvironmentId,
                request.PolicyVersion));
        }

        if (criticalRiskAcknowledged && request.Requirement.CriticalAcknowledgementRequired)
        {
            events.Add(new ApprovalEvent(
                Guid.NewGuid(),
                ApprovalEventKind.CriticalRiskAcknowledged,
                actor.Trim(),
                now,
                plan.Id,
                plan.PlanFingerprint,
                request.Id,
                plan.TargetEnvironmentId,
                request.PolicyVersion));
        }

        var decisions = request.Decisions.Concat([decision]).ToArray();
        int received = decisions.Count(d => d.Decision == ApprovalDecisionKind.Approve);
        ApprovalRequestStatus status = received >= request.Requirement.MinimumApprovals
            ? ApprovalRequestStatus.Approved
            : ApprovalRequestStatus.Pending;

        events.Add(new ApprovalEvent(
            Guid.NewGuid(),
            status == ApprovalRequestStatus.Approved
                ? ApprovalEventKind.ApprovalGranted
                : ApprovalEventKind.ApprovalGranted,
            actor.Trim(),
            now,
            plan.Id,
            plan.PlanFingerprint,
            request.Id,
            plan.TargetEnvironmentId,
            request.PolicyVersion,
            comment,
            metadata: $"received={received}/{request.Requirement.MinimumApprovals}"));

        ApprovalRequest updated = request.WithStatus(status, decisions: decisions, events: events);
        ApprovalRequest? saved = await _store
            .TryUpdateAsync(updated, request.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        if (saved is null)
        {
            throw new InvalidOperationException("Concurrent approval conflict. Reload and retry.");
        }

        return saved;
    }

    public async Task<ApprovalRequest> RejectAsync(
        Guid requestId,
        string actor,
        string reason,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        if (_policy.Policy.RejectionReasonRequired && string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidOperationException("Rejection reason is required.");
        }

        ApprovalRequest request = await _store.GetByIdAsync(requestId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Approval request '{requestId}' was not found.");
        if (request.Status != ApprovalRequestStatus.Pending)
        {
            throw new InvalidOperationException($"Cannot reject request in status {request.Status}.");
        }

        PromotionPlan plan = await RequirePlanAsync(request.PlanId, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(plan.PlanFingerprint, request.PlanFingerprint, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Plan fingerprint mismatch; cannot reject this request.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var decision = new ApprovalDecision(
            Guid.NewGuid(),
            request.Id,
            ApprovalDecisionKind.Reject,
            actor.Trim(),
            now,
            plan.PlanFingerprint,
            reason);

        var events = request.Events.Concat(
        [
            new ApprovalEvent(
                Guid.NewGuid(),
                ApprovalEventKind.ApprovalRejected,
                actor.Trim(),
                now,
                plan.Id,
                plan.PlanFingerprint,
                request.Id,
                plan.TargetEnvironmentId,
                request.PolicyVersion,
                reason),
        ]).ToArray();

        // V1: any rejection rejects the request even if prior approvals exist.
        ApprovalRequest updated = request.WithStatus(
            ApprovalRequestStatus.Rejected,
            decisions: request.Decisions.Concat([decision]).ToArray(),
            events: events);

        ApprovalRequest? saved = await _store
            .TryUpdateAsync(updated, request.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        if (saved is null)
        {
            throw new InvalidOperationException("Concurrent rejection conflict. Reload and retry.");
        }

        return saved;
    }

    public async Task<ApprovalRequest> CancelAsync(
        Guid requestId,
        string actor,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotEmpty(actor, nameof(actor));
        ApprovalRequest request = await _store.GetByIdAsync(requestId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Approval request '{requestId}' was not found.");
        if (request.Status != ApprovalRequestStatus.Pending)
        {
            throw new InvalidOperationException($"Cannot cancel request in status {request.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var events = request.Events.Concat(
        [
            new ApprovalEvent(
                Guid.NewGuid(),
                ApprovalEventKind.ApprovalCancelled,
                actor.Trim(),
                now,
                request.PlanId,
                request.PlanFingerprint,
                request.Id,
                request.TargetEnvironmentId,
                request.PolicyVersion,
                reason),
        ]).ToArray();

        ApprovalRequest updated = request.WithStatus(
            ApprovalRequestStatus.Cancelled,
            cancelledBy: actor.Trim(),
            cancelledUtc: now,
            cancellationReason: reason,
            events: events);

        ApprovalRequest? saved = await _store
            .TryUpdateAsync(updated, request.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        if (saved is null)
        {
            throw new InvalidOperationException("Concurrent cancel conflict. Reload and retry.");
        }

        return saved;
    }

    public async Task<ExecutionEligibility> GetExecutionEligibilityAsync(
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        PromotionPlan plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);

        PreflightResult? preflight = null;
        try
        {
            preflight = await _plans.RunPreflightAsync(planId, cancellationToken).ConfigureAwait(false);
            plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Eligibility can still report without a successful preflight call.
        }

        ApprovalRequest? request = await _store.GetLatestForPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        if (request is not null)
        {
            request = await InvalidateIfNeededAsync(plan, request, freshness, cancellationToken).ConfigureAwait(false)
                      ?? request;
        }

        return _governance.EvaluateEligibility(plan, request, freshness, preflight, DateTimeOffset.UtcNow);
    }

    public async Task<ApprovalRequest?> RevalidateAndInvalidateIfNeededAsync(
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false);
        if (plan is null)
        {
            return null;
        }

        PlanFreshnessResult freshness = await _plans.ValidateFreshnessAsync(planId, cancellationToken).ConfigureAwait(false);
        plan = await RequirePlanAsync(planId, cancellationToken).ConfigureAwait(false);
        ApprovalRequest? request = await _store.GetLatestForPlanAsync(planId, cancellationToken).ConfigureAwait(false);
        if (request is null)
        {
            return null;
        }

        return await InvalidateIfNeededAsync(plan, request, freshness, cancellationToken).ConfigureAwait(false)
               ?? request;
    }

    private async Task<ApprovalRequest?> InvalidateIfNeededAsync(
        PromotionPlan plan,
        ApprovalRequest request,
        PlanFreshnessResult freshness,
        CancellationToken cancellationToken)
    {
        if (request.Status is not (ApprovalRequestStatus.Pending or ApprovalRequestStatus.Approved))
        {
            return request;
        }

        string? reason = null;
        if (plan.Status == PlanStatus.Superseded)
        {
            reason = "PlanSuperseded";
        }
        else if (plan.Status == PlanStatus.Stale
                 || freshness.State is FreshnessState.SourceChanged or FreshnessState.TargetChanged or FreshnessState.BothChanged)
        {
            reason = freshness.Reason ?? "PlanStale";
        }
        else if (freshness.State == FreshnessState.IdentityMismatch)
        {
            reason = freshness.Reason ?? "IdentityMismatch";
        }
        else if (!string.Equals(plan.PlanFingerprint, request.PlanFingerprint, StringComparison.Ordinal))
        {
            reason = "PlanFingerprintChanged";
        }
        else if (request.ExpiresUtc is DateTimeOffset exp && exp <= DateTimeOffset.UtcNow)
        {
            reason = "ApprovalExpired";
        }
        else if (ApprovalPolicyEvaluator.IsOutdatedBy(
                     request,
                     await ResolveRuleAsync(plan, cancellationToken).ConfigureAwait(false)))
        {
            reason = "DeployRuleTightened";
        }

        if (reason is null)
        {
            return request;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        ApprovalEventKind kind = reason == "ApprovalExpired"
            ? ApprovalEventKind.ApprovalExpired
            : ApprovalEventKind.ApprovalInvalidated;

        var events = request.Events.Concat(
        [
            new ApprovalEvent(
                Guid.NewGuid(),
                kind,
                "system",
                now,
                plan.Id,
                request.PlanFingerprint,
                request.Id,
                plan.TargetEnvironmentId,
                request.PolicyVersion,
                reason),
        ]).ToArray();

        ApprovalRequest updated = request.WithStatus(
            ApprovalRequestStatus.Invalidated,
            invalidationReason: reason,
            events: events);

        ApprovalRequest? saved = await _store
            .TryUpdateAsync(updated, request.ConcurrencyToken, cancellationToken)
            .ConfigureAwait(false);
        return saved ?? updated;
    }

    private Task<DeploymentRule> ResolveRuleAsync(PromotionPlan plan, CancellationToken cancellationToken) =>
        _rules?.ResolveAsync(plan.TargetEnvironmentId, cancellationToken) ?? Task.FromResult(DeploymentRule.Approval);

    private async Task<PromotionPlan> RequirePlanAsync(Guid planId, CancellationToken cancellationToken)
    {
        PromotionPlan? plan = await _plans.GetAsync(planId, cancellationToken).ConfigureAwait(false);
        return plan ?? throw new InvalidOperationException($"Plan '{planId}' was not found.");
    }
}
