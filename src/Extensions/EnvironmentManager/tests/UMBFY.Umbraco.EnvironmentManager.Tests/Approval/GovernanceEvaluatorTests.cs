using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Approval;

public sealed class GovernanceEvaluatorTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly ApprovalPolicyEvaluator _policy = new(ApprovalPolicy.Default);
    private readonly GovernanceEvaluator _governance;
    private readonly ApprovalRequestFactory _factory;

    public GovernanceEvaluatorTests()
    {
        _governance = new GovernanceEvaluator(_policy);
        _factory = new ApprovalRequestFactory(_policy);
    }

    [Fact]
    public void ApprovalBindsToPlanFingerprint_DoesNotTransfer()
    {
        PromotionPlan planA = Plan(Snap([Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0801"), "A", "a")]), Snap([]));
        PromotionPlan planB = Plan(Snap([Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0801"), "B", "b")]), Snap([]));
        Assert.NotEqual(planA.PlanFingerprint, planB.PlanFingerprint);

        ApprovalRequest requestA = _factory.Create(planA, "alice");
        Assert.Equal(planA.PlanFingerprint, requestA.PlanFingerprint);

        ExecutionEligibility eligibilityB = _governance.EvaluateEligibility(
            planB,
            requestA,
            Fresh(planB),
            PassedPreflight(planB),
            DateTimeOffset.UtcNow);
        Assert.NotEqual(ExecutionEligibilityStatus.Eligible, eligibilityB.Status);
    }

    [Fact]
    public void SelfApproval_NotAllowedByDefault()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0801"), "C", "c")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        GovernanceEvaluation evaluation = _governance.EvaluateDecision(
            plan,
            request,
            Fresh(plan),
            PassedPreflight(plan),
            "alice",
            destructiveAcknowledged: false,
            criticalRiskAcknowledged: false,
            DateTimeOffset.UtcNow);
        Assert.False(evaluation.CanApprove);
        Assert.Contains("SelfApprovalNotAllowed", evaluation.Reasons);
    }

    [Fact]
    public void SelfApproval_IsAllowedWhenTheSiteConfiguresIt()
    {
        // A site with one operator could never approve anything it requested: the default forbids it
        // and nothing supplied another policy, so the request simply sat there for ever. The rule is
        // right for a team, which is why it stays the default, but it has to be possible to opt out.
        var soloPolicy = new ApprovalPolicy(
            ApprovalPolicyVersion.CurrentLabel,
            requesterCanApproveOwnPlan: true);
        var evaluator = new ApprovalPolicyEvaluator(soloPolicy);
        var governance = new GovernanceEvaluator(evaluator);
        var factory = new ApprovalRequestFactory(evaluator);

        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0801"), "D", "d")]), Snap([]));
        ApprovalRequest request = factory.Create(plan, "alice");

        GovernanceEvaluation evaluation = governance.EvaluateDecision(
            plan,
            request,
            Fresh(plan),
            PassedPreflight(plan),
            "alice",
            destructiveAcknowledged: false,
            criticalRiskAcknowledged: false,
            DateTimeOffset.UtcNow);

        Assert.True(evaluation.CanApprove);
        Assert.DoesNotContain("SelfApprovalNotAllowed", evaluation.Reasons);
    }

    [Fact]
    public void DestructiveAcknowledgement_Required()
    {
        Guid seo = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0801");
        Guid article = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0802");
        SnapshotItem composition = Doc(seo, "SEO", "seo");
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);
        PromotionPlan plan = Plan(Snap([]), Snap([composition, art]));
        Assert.True(plan.Summary.DestructiveSteps > 0);

        ApprovalRequest request = _factory.Create(plan, "alice");
        Assert.True(request.Requirement.DestructiveAcknowledgementRequired);

        GovernanceEvaluation denied = _governance.EvaluateDecision(
            plan, request, Fresh(plan), PassedPreflight(plan), "bob",
            destructiveAcknowledged: false, criticalRiskAcknowledged: false, DateTimeOffset.UtcNow);
        Assert.False(denied.CanApprove);
        Assert.Contains("DestructiveAcknowledgementRequired", denied.Reasons);

        GovernanceEvaluation allowed = _governance.EvaluateDecision(
            plan, request, Fresh(plan), PassedPreflight(plan), "bob",
            destructiveAcknowledged: true, criticalRiskAcknowledged: false, DateTimeOffset.UtcNow);
        Assert.True(allowed.CanApprove);
    }

    [Fact]
    public void BlockedPlan_CannotRequestApproval()
    {
        Guid seo = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0801");
        Guid article = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0802");
        SnapshotItem composition = Doc(seo, "SEO", "seo");
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);
        EnvironmentSnapshot source = Snap([art]);
        EnvironmentSnapshot target = Snap([composition, art]);
        EnvironmentComparison comparison = CompareFixed(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        string seoKey = comparison.Differences.First(d => d.State == DifferenceState.Removed).StableKey;
        PromotionPlan plan = _planner.CreatePlan(
            comparison, deps, impact, PlanSelection.Selected([seoKey]),
            targetDependencyAnalysis: _dependencies.AnalyzeSnapshot(target));
        Assert.Equal(PlanStatus.Blocked, plan.Status);

        GovernanceEvaluation evaluation = _governance.EvaluateRequestability(
            plan, Fresh(plan), PassedPreflight(plan), existingPending: null);
        Assert.False(evaluation.CanRequestApproval);
        Assert.Contains("PlanBlocked", evaluation.Reasons);
    }

    [Fact]
    public void FailedPreflight_BlocksRequest()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("ffffffff-ffff-4fff-8fff-ffffffff0801"), "X", "x")]), Snap([]));
        var failed = new PreflightResult(
            plan.Id,
            PreflightStatus.Failed,
            DateTimeOffset.UtcNow,
            [new PreflightCheck("TargetFreshness", "Target freshness", PreflightStatus.Failed, "stale")],
            Array.Empty<PlanWarning>(),
            [new PlanBlocker("TargetChanged", "Target changed")]);
        GovernanceEvaluation evaluation = _governance.EvaluateRequestability(plan, Fresh(plan), failed, null);
        Assert.False(evaluation.CanRequestApproval);
        Assert.Contains("PreflightFailed", evaluation.Reasons);
    }

    [Fact]
    public void StaleInvalidatesEligibility()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("12121212-1212-4121-8121-121212120801"), "Y", "y")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var approved = request.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);

        var staleFreshness = new PlanFreshnessResult(
            FreshnessState.TargetChanged,
            "TargetChanged",
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            plan.SourceSnapshotFingerprint,
            "different-target");

        ExecutionEligibility eligibility = _governance.EvaluateEligibility(
            plan.WithStatus(PlanStatus.Stale, "TargetChanged"),
            approved,
            staleFreshness,
            PassedPreflight(plan),
            DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Stale, eligibility.Status);
    }

    [Fact]
    public void RequestFingerprint_IsDeterministic()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("13131313-1313-4131-8131-131313130801"), "Z", "z")]), Snap([]));
        ApprovalRequest a = _factory.Create(plan, "alice", requestedUtc: DateTimeOffset.Parse("2026-01-01T00:00:00Z"));
        ApprovalRequest b = _factory.Create(plan, "bob", requestedUtc: DateTimeOffset.Parse("2026-06-01T00:00:00Z"));
        Assert.Equal(a.RequestFingerprint, b.RequestFingerprint);
        Assert.Equal(a.PlanFingerprint, b.PlanFingerprint);
    }

    [Fact]
    public void Eligible_RequiresApprovedFreshPlan()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("14141414-1414-4141-8141-141414140801"), "W", "w")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var approved = request.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);

        ExecutionEligibility eligibility = _governance.EvaluateEligibility(
            plan, approved, Fresh(plan), PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Eligible, eligibility.Status);
        Assert.True(eligibility.IsEligible);
    }

    [Fact]
    public void RejectedRequest_IsNotEligibleAndCannotApprove()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("15151515-1515-4151-8151-151515150801"), "R", "r")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var rejected = request.WithStatus(
            ApprovalRequestStatus.Rejected,
            decisions:
            [
                new ApprovalDecision(
                    Guid.NewGuid(), request.Id, ApprovalDecisionKind.Reject, "bob", DateTimeOffset.UtcNow,
                    plan.PlanFingerprint, "blast radius"),
            ],
            events: request.Events.Concat(
            [
                new ApprovalEvent(
                    Guid.NewGuid(), ApprovalEventKind.ApprovalRejected, "bob", DateTimeOffset.UtcNow,
                    plan.Id, plan.PlanFingerprint, request.Id, plan.TargetEnvironmentId, request.PolicyVersion, "blast radius"),
            ]).ToArray());

        ExecutionEligibility eligibility = _governance.EvaluateEligibility(
            plan, rejected, Fresh(plan), PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Rejected, eligibility.Status);

        GovernanceEvaluation decision = _governance.EvaluateDecision(
            plan, rejected, Fresh(plan), PassedPreflight(plan), "carol",
            destructiveAcknowledged: false, criticalRiskAcknowledged: false, DateTimeOffset.UtcNow);
        Assert.False(decision.CanApprove);
        Assert.Contains(decision.Reasons, r => r.StartsWith("RequestNotPending", StringComparison.Ordinal));
    }

    [Fact]
    public void CancelledRequest_IsNotEligible()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("16161616-1616-4161-8161-161616160801"), "K", "k")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var cancelled = request.WithStatus(
            ApprovalRequestStatus.Cancelled,
            cancelledBy: "alice",
            cancelledUtc: DateTimeOffset.UtcNow,
            cancellationReason: "no longer needed",
            events: request.Events.Concat(
            [
                new ApprovalEvent(
                    Guid.NewGuid(), ApprovalEventKind.ApprovalCancelled, "alice", DateTimeOffset.UtcNow,
                    plan.Id, plan.PlanFingerprint, request.Id, plan.TargetEnvironmentId, request.PolicyVersion, "no longer needed"),
            ]).ToArray());

        ExecutionEligibility eligibility = _governance.EvaluateEligibility(
            plan, cancelled, Fresh(plan), PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Cancelled, eligibility.Status);
    }

    [Fact]
    public void MultiApproval_RemainsPendingUntilSatisfied()
    {
        var multiPolicy = new ApprovalPolicy(
            ApprovalPolicyVersion.CurrentLabel,
            standardRequiredApprovals: 2,
            highRiskRequiredApprovals: 2,
            destructiveRequiredApprovals: 2);
        var evaluator = new ApprovalPolicyEvaluator(multiPolicy);
        var governance = new GovernanceEvaluator(evaluator);
        var factory = new ApprovalRequestFactory(evaluator);

        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("17171717-1717-4171-8171-171717170801"), "M", "m")]), Snap([]));
        ApprovalRequest request = factory.Create(plan, "alice");
        Assert.Equal(2, request.Requirement.MinimumApprovals);

        var oneApprove = request.WithStatus(
            ApprovalRequestStatus.Pending,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);
        Assert.Equal(1, oneApprove.ReceivedApprovals);
        ExecutionEligibility pending = governance.EvaluateEligibility(
            plan, oneApprove, Fresh(plan), PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Pending, pending.Status);

        var twoApprove = oneApprove.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions: oneApprove.Decisions.Concat(
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "carol", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ]).ToArray(),
            events: oneApprove.Events);
        ExecutionEligibility eligible = governance.EvaluateEligibility(
            plan, twoApprove, Fresh(plan), PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.Eligible, eligible.Status);
    }

    [Fact]
    public void SupersededPlan_BlocksRequestAndEligibility()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("18181818-1818-4181-8181-181818180801"), "S", "s")]), Snap([]));
        PromotionPlan superseded = plan.WithStatus(PlanStatus.Superseded, supersededByPlanId: Guid.NewGuid());
        ApprovalRequest request = _factory.Create(plan, "alice");
        var approved = request.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);

        GovernanceEvaluation requestability = _governance.EvaluateRequestability(
            superseded, Fresh(superseded), PassedPreflight(plan), null);
        Assert.False(requestability.CanRequestApproval);
        Assert.Contains("PlanSuperseded", requestability.Reasons);

        // Fingerprint still matches but plan status is superseded → decision denied.
        GovernanceEvaluation decision = _governance.EvaluateDecision(
            superseded, request, Fresh(superseded), PassedPreflight(plan), "bob",
            destructiveAcknowledged: false, criticalRiskAcknowledged: false, DateTimeOffset.UtcNow);
        Assert.False(decision.CanApprove);
    }

    [Fact]
    public void IdentityMismatch_BlocksEligibility()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("19191919-1919-4191-8191-191919190801"), "I", "i")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var approved = request.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);

        var mismatch = new PlanFreshnessResult(
            FreshnessState.IdentityMismatch,
            "Target identity mismatch: planned 'staging-001', current 'production-001'.",
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            "staging-001",
            "production-001");

        ExecutionEligibility eligibility = _governance.EvaluateEligibility(
            plan, approved, mismatch, PassedPreflight(plan), DateTimeOffset.UtcNow);
        Assert.Equal(ExecutionEligibilityStatus.IdentityMismatch, eligibility.Status);
    }

    [Fact]
    public void DuplicateApproval_Denied()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("1a1a1a1a-1a1a-41a1-81a1-1a1a1a1a0801"), "D", "d")]), Snap([]));
        ApprovalRequest request = _factory.Create(plan, "alice");
        var withBob = request.WithStatus(
            ApprovalRequestStatus.Pending,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);

        GovernanceEvaluation evaluation = _governance.EvaluateDecision(
            plan, withBob, Fresh(plan), PassedPreflight(plan), "bob",
            destructiveAcknowledged: false, criticalRiskAcknowledged: false, DateTimeOffset.UtcNow);
        Assert.False(evaluation.CanApprove);
        Assert.Contains("DuplicateApproval", evaluation.Reasons);
    }

    [Fact]
    public void AuditEvents_AreAppendOnlyOnTransitions()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("1b1b1b1b-1b1b-41b1-81b1-1b1b1b1b0801"), "A", "a")]), Snap([]));
        ApprovalRequest requested = _factory.Create(plan, "alice");
        Assert.Contains(requested.Events, e => e.Kind == ApprovalEventKind.ApprovalRequested);

        var grantedEvent = new ApprovalEvent(
            Guid.NewGuid(), ApprovalEventKind.ApprovalGranted, "bob", DateTimeOffset.UtcNow,
            plan.Id, plan.PlanFingerprint, requested.Id, plan.TargetEnvironmentId, requested.PolicyVersion);
        var approved = requested.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), requested.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: requested.Events.Concat([grantedEvent]).ToArray());
        Assert.Contains(approved.Events, e => e.Kind == ApprovalEventKind.ApprovalRequested);
        Assert.Contains(approved.Events, e => e.Kind == ApprovalEventKind.ApprovalGranted);

        var invalidatedEvent = new ApprovalEvent(
            Guid.NewGuid(), ApprovalEventKind.ApprovalInvalidated, "system", DateTimeOffset.UtcNow,
            plan.Id, plan.PlanFingerprint, requested.Id, plan.TargetEnvironmentId, requested.PolicyVersion, "PlanStale");
        var invalidated = approved.WithStatus(
            ApprovalRequestStatus.Invalidated,
            invalidationReason: "PlanStale",
            events: approved.Events.Concat([invalidatedEvent]).ToArray());
        Assert.Contains(invalidated.Events, e => e.Kind == ApprovalEventKind.ApprovalGranted);
        Assert.Contains(invalidated.Events, e => e.Kind == ApprovalEventKind.ApprovalInvalidated);
        Assert.Equal(3, invalidated.Events.Count);
    }

    private PromotionPlan Plan(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison comparison = CompareFixed(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        return _planner.CreatePlan(comparison, deps, impact, PlanSelection.All(), targetDependencyAnalysis: _dependencies.AnalyzeSnapshot(target));
    }

    private EnvironmentComparison CompareFixed(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison raw = _comparison.Compare(source, target);
        return new EnvironmentComparison(
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa08aa"),
            Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb08bb"),
            Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc08cc"),
            source.SnapshotId,
            target.SnapshotId,
            DateTimeOffset.UtcNow,
            raw.ComparisonSchemaVersion,
            source.StateFingerprint,
            target.StateFingerprint,
            source.CapturedUtc,
            target.CapturedUtc,
            raw.Differences,
            raw.ComparisonFingerprint,
            raw.Summary);
    }

    private static PlanFreshnessResult Fresh(PromotionPlan plan) =>
        new(
            FreshnessState.Fresh,
            null,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint,
            plan.SourceSnapshotFingerprint,
            plan.TargetSnapshotFingerprint);

    private static PreflightResult PassedPreflight(PromotionPlan plan) =>
        PlanPreflightEngine.Run(plan, Fresh(plan));

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items) =>
        new(Guid.NewGuid(), Guid.Parse("99999999-9999-4999-8999-999999990808"), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, items);

    private static SnapshotItem Doc(Guid key, string name, string alias, object[]? compositions = null, int? extra = null)
    {
        object payload = new
        {
            key,
            alias,
            compositions = compositions ?? Array.Empty<object>(),
            allowedTemplates = Array.Empty<object>(),
            propertyGroups = Array.Empty<object>(),
            orphanProperties = Array.Empty<object>(),
            extra,
        };
        return SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
            name,
            payload,
            alias);
    }
}
