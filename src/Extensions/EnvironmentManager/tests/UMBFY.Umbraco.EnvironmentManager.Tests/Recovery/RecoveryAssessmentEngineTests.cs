using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Recovery;

public sealed class RecoveryAssessmentEngineTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly DeploymentFactory _factory = new();
    private readonly RecoveryAssessmentEngine _engine = new();

    [Fact]
    public void Update_Applied_RecommendsRestoreModified_WhenObservedMatchesSource()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1101");
        SnapshotItem sourceItem = Doc(key, "B", "b", extra: 2);
        SnapshotItem baselineItem = Doc(key, "B", "b", extra: 1);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot baseline = Snap([baselineItem]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([sourceItem]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Eligible, result.Status);
        Assert.Contains(result.AppliedChanges, c =>
            c.OriginalOperation == PlanOperation.Update
            && c.Classification == RecoveryChangeClassification.Applied);
        Assert.Contains(result.RecommendedOperations, o =>
            o.Operation == RecoveryOperation.RestoreModified
            && o.StableKey.Contains(key.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, result.Summary.RecommendedStepCount);
    }

    [Fact]
    public void SubsequentChange_BlocksEligible()
    {
        SnapshotItem planned = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1102"), "Planned", "planned");
        SnapshotItem baselineOther = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1103"), "Other", "other", extra: 1);
        SnapshotItem observedOther = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1103"), "Other", "other", extra: 2);
        EnvironmentSnapshot source = Snap([planned, baselineOther]);
        EnvironmentSnapshot baseline = Snap([baselineOther]);
        PromotionPlan plan = Plan(source, baseline);
        Assert.DoesNotContain(plan.Steps, s => s.DifferenceStableKey == baselineOther.StableKey);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([planned, observedOther]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Blocked, result.Status);
        Assert.True(result.Summary.SubsequentCount > 0);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.SubsequentChange);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.TargetChangedAfterDeployment);
        Assert.True(result.Summary.BlockingCount > 0);
    }

    [Fact]
    public void Create_Applied_RecommendsRemoveCreated()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1104"), "A", "a");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([item]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Eligible, result.Status);
        Assert.Contains(result.AppliedChanges, c => c.OriginalOperation == PlanOperation.Create);
        Assert.Contains(result.RecommendedOperations, o => o.Operation == RecoveryOperation.RemoveCreated);
    }

    [Fact]
    public void Delete_Applied_RecommendsRestoreDeleted()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1105"), "C", "c");
        EnvironmentSnapshot source = Snap([]);
        EnvironmentSnapshot baseline = Snap([item]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Eligible, result.Status);
        Assert.Contains(result.AppliedChanges, c => c.OriginalOperation == PlanOperation.Delete);
        RecoveryRecommendedOperation restore = Assert.Single(
            result.RecommendedOperations,
            o => o.Operation == RecoveryOperation.RestoreDeleted);
        Assert.False(string.IsNullOrWhiteSpace(restore.CanonicalData));
        Assert.Equal(item.Fingerprint, restore.BaselineFingerprint);
    }

    [Fact]
    public void MissingBaseline_Fails()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1106"), "M", "m");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot baselineComplete = Snap([]);
        PromotionPlan plan = Plan(source, baselineComplete);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot failedBaseline = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            Array.Empty<SnapshotItem>(),
            SnapshotCaptureStatus.Failed,
            errorCode: "CaptureFailed",
            errorMessage: "missing");

        RecoveryAssessment result = Assess(deployment, plan, failedBaseline, Snap([item]), source);

        Assert.Equal(RecoveryAssessmentStatus.Failed, result.Status);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.RecoveryBaselineMissing);
        Assert.Contains("baseline", result.FailureMessage ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void IdentityMismatch_Fails()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1107"), "T", "t");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline).WithTargetRemoteIdentity("remote-planned");
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));

        RecoveryAssessment result = Assess(
            deployment,
            plan,
            baseline,
            Snap([item]),
            source,
            currentTargetIdentity: "remote-current");

        Assert.Equal(RecoveryAssessmentStatus.Failed, result.Status);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.IdentityMismatch);
    }

    [Fact]
    public void Determinism_IgnoresOrderingAndTimestamps()
    {
        var items = new[]
        {
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1108"), "D1", "d1"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1109"), "D2", "d2"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1110"), "D3", "d3"),
        };
        EnvironmentSnapshot source = Snap(items);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));

        RecoveryAssessment a = Assess(deployment, plan, baseline, Snap(items), source);
        RecoveryAssessment b = Assess(
            deployment.With(steps: deployment.Steps.Reverse().ToArray()),
            plan,
            baseline,
            Snap(items.Reverse()),
            source);

        Assert.Equal(a.Status, b.Status);
        Assert.Equal(a.Fingerprint, b.Fingerprint);
        Assert.Equal(a.Summary.RecommendedStepCount, b.Summary.RecommendedStepCount);
    }

    [Fact]
    public void UnsupportedComposition_BlocksRestore()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1111");
        SnapshotItem composition = SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.Composition,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Composition, key),
            "Comp",
            new { key, alias = "comp" },
            "comp");
        EnvironmentSnapshot source = Snap([composition]);
        EnvironmentSnapshot baseline = Snap([]);
        // Planner will not emit unsupported Composition Create — craft a synthetic plan/deployment.
        PromotionPlan plan = SyntheticPlan(PlanOperation.Create, composition);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([composition]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Blocked, result.Status);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.UnsupportedRestoreOperation);
        Assert.Contains(result.RecommendedOperations, o => o.Operation == RecoveryOperation.Blocked);
    }

    [Fact]
    public void UnsupportedDomain_BlocksRestore()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1112");
        SnapshotItem domain = SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.Domain,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Domain, key),
            "Domain",
            new { key, domainName = "example.com" },
            "example.com");
        EnvironmentSnapshot source = Snap([domain]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = SyntheticPlan(PlanOperation.Create, domain);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([domain]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Blocked, result.Status);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.UnsupportedRestoreOperation);
        Assert.False(RecoveryRestoreSupport.CanRestore(SnapshotItemKind.Domain, RecoveryOperation.RemoveCreated));
    }

    [Fact]
    public void PartialDeployment_SeparatesAppliedAndUnapplied()
    {
        var items = new[]
        {
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1113"), "P1", "p1"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1114"), "P2", "p2"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1115"), "P3", "p3"),
        };
        EnvironmentSnapshot source = Snap(items);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Assert.True(plan.Steps.Count >= 3);

        Deployment deployment = _factory.Create(plan, null, "executor");
        DateTimeOffset utc = DateTimeOffset.UtcNow;
        DeploymentStep[] steps = deployment.Steps.OrderBy(s => s.Sequence).ToArray();
        steps[0] = steps[0].WithStatus(DeploymentStepStatus.Succeeded, utc, utc);
        steps[1] = steps[1].WithStatus(DeploymentStepStatus.Failed, utc, utc);
        steps[2] = steps[2].WithStatus(DeploymentStepStatus.Skipped, utc, utc);
        deployment = deployment.With(status: DeploymentStatus.PartiallyApplied, completedUtc: utc, steps: steps);

        // Only first create is present in observed.
        EnvironmentSnapshot observed = Snap([items[0]]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.True(result.Summary.AppliedCount >= 1);
        Assert.True(result.Summary.UnappliedCount >= 1);
        Assert.Contains(result.AppliedChanges, c => c.Classification == RecoveryChangeClassification.Applied);
        Assert.Contains(result.UnappliedChanges, c => c.Classification == RecoveryChangeClassification.Unapplied);
        Assert.Contains(result.RecommendedOperations, o => o.Operation == RecoveryOperation.RemoveCreated);
    }

    [Fact]
    public void Update_ThirdState_IsConflict()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1116");
        SnapshotItem sourceItem = Doc(key, "B", "b", extra: 2);
        SnapshotItem baselineItem = Doc(key, "B", "b", extra: 1);
        SnapshotItem third = Doc(key, "B", "b", extra: 9);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot baseline = Snap([baselineItem]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([third]);

        RecoveryAssessment result = Assess(deployment, plan, baseline, observed, source);

        Assert.Equal(RecoveryAssessmentStatus.Blocked, result.Status);
        Assert.Contains(result.Conflicts, c => c.Classification == RecoveryChangeClassification.Conflict);
        Assert.Contains(result.Findings, f => f.Code == RecoveryFindingCode.OriginalObjectModified);
    }

    private RecoveryAssessment Assess(
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot baseline,
        EnvironmentSnapshot observed,
        EnvironmentSnapshot sourceSnapshot,
        string? currentTargetIdentity = null)
    {
        DependencyAnalysis deps = _dependencies.AnalyzeSnapshot(observed);
        return _engine.Assess(
            deployment,
            plan,
            baseline,
            observed,
            sourceSnapshot,
            deps,
            existingVerification: null,
            currentTargetIdentity: currentTargetIdentity ?? deployment.TargetRemoteIdentity,
            actor: "recovery-assessor");
    }

    private PromotionPlan Plan(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison comparison = _comparison.Compare(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        DependencyAnalysis targetDeps = _dependencies.AnalyzeSnapshot(target);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        return _planner.CreatePlan(
            comparison,
            deps,
            impact,
            PlanSelection.All(),
            targetDependencyAnalysis: targetDeps,
            createdBy: "planner");
    }

    private PromotionPlan SyntheticPlan(PlanOperation operation, SnapshotItem item)
    {
        EnvironmentSnapshot source = operation == PlanOperation.Delete ? Snap([]) : Snap([item]);
        EnvironmentSnapshot target = operation == PlanOperation.Create ? Snap([]) : Snap([item]);
        EnvironmentComparison comparison = _comparison.Compare(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);

        string fingerprint = PlanFingerprint.ComputeStep(
            operation,
            item.StableKey,
            item.StableKey,
            null,
            SelectionReason.UserSelected,
            destructive: operation == PlanOperation.Delete,
            riskScore: 50,
            Array.Empty<StepCondition>(),
            Array.Empty<StepCondition>(),
            Array.Empty<string>());

        var step = new PromotionStep(
            Guid.NewGuid(),
            1,
            operation,
            item.Kind,
            item.StableKey,
            item.DisplayName,
            item.StableKey,
            null,
            item.LogicalAlias is null ? null : $"{item.Kind}:{item.LogicalAlias}",
            SelectionReason.UserSelected,
            Array.Empty<string>(),
            ImpactRiskLevel.High,
            50,
            destructive: operation == PlanOperation.Delete,
            impactFindingId: null,
            Array.Empty<StepCondition>(),
            Array.Empty<StepCondition>(),
            Array.Empty<string>(),
            fingerprint);

        string planFp = PlanFingerprint.ComputePlan(
            PromotionPlanSchemaVersion.CurrentLabel,
            PromotionPlanPolicy.Default.PolicyVersion,
            source.StateFingerprint,
            target.StateFingerprint,
            comparison.ComparisonFingerprint,
            deps.GraphFingerprint,
            impact.ImpactFingerprint,
            PlanSelection.All(),
            [step],
            Array.Empty<PlanBlocker>(),
            Array.Empty<PlanWarning>());

        return new PromotionPlan(
            Guid.NewGuid(),
            source.EnvironmentId,
            target.EnvironmentId,
            source.SnapshotId,
            target.SnapshotId,
            comparison.Id,
            deps.Id,
            impact.Id,
            DateTimeOffset.UtcNow,
            "synthetic",
            PromotionPlanSchemaVersion.CurrentLabel,
            PromotionPlanPolicy.Default.PolicyVersion,
            PlanStatus.Ready,
            PlanningReadiness.Ready,
            PlanSelection.All(),
            source.StateFingerprint,
            target.StateFingerprint,
            comparison.ComparisonFingerprint,
            deps.GraphFingerprint,
            impact.ImpactFingerprint,
            planFp,
            [step],
            Array.Empty<PlanWarning>(),
            Array.Empty<PlanBlocker>(),
            new PlanSummary(
                totalSteps: 1,
                creates: operation == PlanOperation.Create ? 1 : 0,
                updates: operation == PlanOperation.Update ? 1 : 0,
                deletes: operation == PlanOperation.Delete ? 1 : 0,
                destructiveSteps: operation == PlanOperation.Delete ? 1 : 0,
                info: 0,
                low: 0,
                medium: 0,
                high: 1,
                critical: 0,
                warnings: 0,
                blockers: 0,
                userSelected: 1,
                dependencyIncluded: 0,
                overallRisk: ImpactRiskLevel.High));
    }

    private static Deployment MarkAllSucceeded(Deployment d) =>
        d.With(
            status: DeploymentStatus.Succeeded,
            completedUtc: DateTimeOffset.UtcNow,
            steps: d.Steps
                .Select(s => s.WithStatus(DeploymentStepStatus.Succeeded, DateTimeOffset.UtcNow, DateTimeOffset.UtcNow))
                .ToArray());

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items) =>
        new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, items);

    private static SnapshotItem Doc(
        Guid key,
        string name,
        string alias,
        object[]? compositions = null,
        object[]? properties = null,
        int? extra = null) =>
        SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
            name,
            new
            {
                key,
                alias,
                compositions = compositions ?? Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = properties is { Length: > 0 }
                    ? new object[] { new { alias = "content", properties } }
                    : Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
                extra,
            },
            alias);
}
