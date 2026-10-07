using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Execution;

public sealed class ExecutionRevalidatorTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly ApprovalRequestFactory _approvalFactory = new();
    private readonly ExecutionRevalidator _revalidator = new();

    [Fact]
    public void EligibleApprovedPlan_PassesValidation()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0901"), "A", "a")]), Snap([]));
        ApprovalRequest approval = Approve(plan);
        ExecutionValidationResult result = _revalidator.Validate(
            plan,
            Eligible(plan, approval),
            approval,
            Fresh(plan),
            PassedPreflight(plan),
            Target(),
            targetHealthy: true,
            hasRequiredCapabilities: true,
            existingLock: null,
            requestingDeploymentId: Guid.NewGuid(),
            productionConfirmed: false,
            DateTimeOffset.UtcNow);
        Assert.True(result.Passed);
    }

    [Fact]
    public void UnapprovedPlan_Denied()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0901"), "B", "b")]), Snap([]));
        var eligibility = new ExecutionEligibility(
            plan.Id, plan.PlanFingerprint, ExecutionEligibilityStatus.NotApproved, null, ["NotApproved"], DateTimeOffset.UtcNow);
        ExecutionValidationResult result = _revalidator.Validate(
            plan, eligibility, approval: null, Fresh(plan), PassedPreflight(plan), Target(),
            true, true, null, Guid.NewGuid(), false, DateTimeOffset.UtcNow);
        Assert.False(result.Passed);
        Assert.Equal(DeploymentFailureCode.NotEligible, result.FailureCode);
    }

    [Fact]
    public void FingerprintMismatch_Denied()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0901"), "C", "c")]), Snap([]));
        ApprovalRequest approval = Approve(plan);
        var eligibility = new ExecutionEligibility(
            plan.Id, "different-fingerprint", ExecutionEligibilityStatus.Eligible, approval.Id, ["Eligible"], DateTimeOffset.UtcNow);
        ExecutionValidationResult result = _revalidator.Validate(
            plan, eligibility, approval, Fresh(plan), PassedPreflight(plan), Target(),
            true, true, null, Guid.NewGuid(), false, DateTimeOffset.UtcNow);
        Assert.False(result.Passed);
        Assert.Equal(DeploymentFailureCode.PlanFingerprintMismatch, result.FailureCode);
    }

    [Fact]
    public void StalePlan_Denied()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0901"), "D", "d")]), Snap([]));
        ApprovalRequest approval = Approve(plan);
        var stale = new PlanFreshnessResult(
            FreshnessState.TargetChanged, "TargetChanged",
            plan.SourceSnapshotFingerprint, plan.TargetSnapshotFingerprint,
            plan.SourceSnapshotFingerprint, "changed");
        ExecutionValidationResult result = _revalidator.Validate(
            plan, Eligible(plan, approval), approval, stale, PassedPreflight(plan), Target(),
            true, true, null, Guid.NewGuid(), false, DateTimeOffset.UtcNow);
        Assert.False(result.Passed);
        Assert.Equal(DeploymentFailureCode.PlanStale, result.FailureCode);
    }

    [Fact]
    public void TargetLock_Denied()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0901"), "E", "e")]), Snap([]));
        ApprovalRequest approval = Approve(plan);
        var existingLock = new DeploymentLock(
            plan.TargetEnvironmentId, Guid.NewGuid(), "other", DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddHours(1));
        ExecutionValidationResult result = _revalidator.Validate(
            plan, Eligible(plan, approval), approval, Fresh(plan), PassedPreflight(plan), Target(),
            true, true, existingLock, Guid.NewGuid(), false, DateTimeOffset.UtcNow);
        Assert.False(result.Passed);
        Assert.Equal(DeploymentFailureCode.TargetLocked, result.FailureCode);
    }

    [Fact]
    public void ProductionRequiresConfirmation()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("ffffffff-ffff-4fff-8fff-ffffffff0901"), "F", "f")]), Snap([]));
        ApprovalRequest approval = Approve(plan);
        ExecutionValidationResult result = _revalidator.Validate(
            plan, Eligible(plan, approval), approval, Fresh(plan), PassedPreflight(plan),
            Target(EnvironmentType.Production),
            true, true, null, Guid.NewGuid(), productionConfirmed: false, DateTimeOffset.UtcNow);
        Assert.False(result.Passed);
        Assert.Equal(DeploymentFailureCode.ProductionConfirmationRequired, result.FailureCode);
    }

    [Fact]
    public void DeploymentFingerprint_IsDeterministic()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("12121212-1212-4121-8121-121212120901"), "G", "g")]), Snap([]));
        string a = DeploymentFingerprint.Compute("1", "1", plan.Id, plan.PlanFingerprint, "staging", plan.Steps.Select(s => s.Fingerprint));
        string b = DeploymentFingerprint.Compute("1", "1", plan.Id, plan.PlanFingerprint, "staging", plan.Steps.Select(s => s.Fingerprint));
        Assert.Equal(a, b);
    }

    [Fact]
    public void DeploymentFactory_UsesPlanStepsOnly()
    {
        PromotionPlan plan = Plan(Snap([Doc(Guid.Parse("13131313-1313-4131-8131-131313130901"), "H", "h")]), Snap([]));
        Deployment deployment = new DeploymentFactory().Create(plan, Guid.NewGuid(), "executor");
        Assert.Equal(plan.Steps.Count, deployment.Steps.Count);
        Assert.Equal(plan.PlanFingerprint, deployment.PlanFingerprint);
        Assert.Equal(
            plan.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint),
            deployment.Steps.OrderBy(s => s.Sequence).Select(s => s.PlanStepFingerprint));
    }

    private PromotionPlan Plan(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison raw = _comparison.Compare(source, target);
        var comparison = new EnvironmentComparison(
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa09aa"),
            Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb09bb"),
            Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc09cc"),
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
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        return _planner.CreatePlan(comparison, deps, impact, PlanSelection.All(), targetDependencyAnalysis: _dependencies.AnalyzeSnapshot(target));
    }

    private ApprovalRequest Approve(PromotionPlan plan)
    {
        ApprovalRequest request = _approvalFactory.Create(plan, "alice");
        return request.WithStatus(
            ApprovalRequestStatus.Approved,
            decisions:
            [
                new ApprovalDecision(Guid.NewGuid(), request.Id, ApprovalDecisionKind.Approve, "bob", DateTimeOffset.UtcNow, plan.PlanFingerprint),
            ],
            events: request.Events);
    }

    private static ExecutionEligibility Eligible(PromotionPlan plan, ApprovalRequest approval) =>
        new(plan.Id, plan.PlanFingerprint, ExecutionEligibilityStatus.Eligible, approval.Id, ["Eligible"], DateTimeOffset.UtcNow);

    private static PlanFreshnessResult Fresh(PromotionPlan plan) =>
        new(FreshnessState.Fresh, null, plan.SourceSnapshotFingerprint, plan.TargetSnapshotFingerprint,
            plan.SourceSnapshotFingerprint, plan.TargetSnapshotFingerprint);

    private static PreflightResult PassedPreflight(PromotionPlan plan) => PlanPreflightEngine.Run(plan, Fresh(plan));

    private static ManagedEnvironment Target(EnvironmentType type = EnvironmentType.Staging) =>
        new(
            Guid.Parse("99999999-9999-4999-8999-999999990909"),
            "Staging",
            type,
            new Uri("https://staging.example.test"),
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow,
            "system",
            "system",
            EnvironmentConnectionState.Empty);

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items) =>
        new(Guid.NewGuid(), Guid.Parse("99999999-9999-4999-8999-999999990909"), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, items);

    private static SnapshotItem Doc(Guid key, string name, string alias) =>
        SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
            name,
            new
            {
                key,
                alias,
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            alias);
}
