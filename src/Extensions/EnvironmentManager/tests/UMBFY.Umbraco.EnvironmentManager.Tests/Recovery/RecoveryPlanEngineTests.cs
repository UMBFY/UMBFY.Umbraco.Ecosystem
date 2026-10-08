using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Recovery;

public sealed class RecoveryPlanEngineTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly DeploymentFactory _factory = new();
    private readonly RecoveryAssessmentEngine _assessment = new();
    private readonly RecoveryPlanEngine _engine = new();

    [Fact]
    public void CreatePlan_RestoreModified_IncludesBaselineCanonicalData()
    {
        Guid key = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1101");
        SnapshotItem sourceItem = Doc(key, "B", "b", extra: 2);
        SnapshotItem baselineItem = Doc(key, "B", "b", extra: 1);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot baseline = Snap([baselineItem]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([sourceItem]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Ready, recovery.Status);
        RecoveryPlanStep step = Assert.Single(recovery.Steps, s => s.Operation == RecoveryOperation.RestoreModified);
        Assert.Equal(baselineItem.CanonicalData, step.CanonicalData);
        Assert.Equal(baselineItem.Fingerprint, step.BaselineFingerprint);
        Assert.Equal(ImpactRiskLevel.Low, recovery.RiskLevel);
        Assert.False(recovery.Destructive);
    }

    [Fact]
    public void CreatePlan_RemoveCreated_IsDestructiveHighRisk()
    {
        SnapshotItem item = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1102"), "A", "a");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([item]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Ready, recovery.Status);
        Assert.Contains(recovery.Steps, s => s.Operation == RecoveryOperation.RemoveCreated);
        Assert.True(recovery.Destructive);
        Assert.Equal(ImpactRiskLevel.High, recovery.RiskLevel);
    }

    [Fact]
    public void CreatePlan_RestoreDeleted_IncludesCanonicalFromBaseline()
    {
        SnapshotItem item = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1103"), "C", "c");
        EnvironmentSnapshot source = Snap([]);
        EnvironmentSnapshot baseline = Snap([item]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Ready, recovery.Status);
        RecoveryPlanStep step = Assert.Single(recovery.Steps, s => s.Operation == RecoveryOperation.RestoreDeleted);
        Assert.Equal(item.CanonicalData, step.CanonicalData);
        Assert.True(recovery.Destructive);
        Assert.Equal(ImpactRiskLevel.High, recovery.RiskLevel);
    }

    [Fact]
    public void CreatePlan_SubsequentConflict_Blocks()
    {
        SnapshotItem planned = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1104"), "Planned", "planned");
        SnapshotItem baselineOther = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1105"), "Other", "other", extra: 1);
        SnapshotItem observedOther = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1105"), "Other", "other", extra: 2);
        EnvironmentSnapshot source = Snap([planned, baselineOther]);
        EnvironmentSnapshot baseline = Snap([baselineOther]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([planned, observedOther]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        Assert.Equal(RecoveryAssessmentStatus.Blocked, assessment.Status);

        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Blocked, recovery.Status);
    }

    [Fact]
    public void CreatePlan_RestoresBeforeRemovals_DependencySafeOrder()
    {
        Guid picker = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1106");
        Guid product = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1107");
        SnapshotItem pickerItem = DataType(picker, "Picker");
        SnapshotItem productItem = Doc(
            product,
            "Product",
            "product",
            properties: [new { alias = "p", dataTypeKey = picker }]);
        SnapshotItem deletedBaseline = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1108"), "Gone", "gone");

        // Plan: create picker+product, delete gone
        EnvironmentSnapshot source = Snap([pickerItem, productItem]);
        EnvironmentSnapshot baseline = Snap([deletedBaseline]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([pickerItem, productItem]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Ready, recovery.Status);
        Assert.Contains(recovery.Steps, s => s.Operation == RecoveryOperation.RestoreDeleted);
        Assert.Contains(recovery.Steps, s => s.Operation == RecoveryOperation.RemoveCreated);

        int lastRestore = recovery.Steps
            .Where(s => s.Operation is RecoveryOperation.RestoreDeleted or RecoveryOperation.RestoreModified)
            .Select(s => s.Sequence)
            .DefaultIfEmpty(0)
            .Max();
        int firstRemove = recovery.Steps
            .Where(s => s.Operation == RecoveryOperation.RemoveCreated)
            .Select(s => s.Sequence)
            .DefaultIfEmpty(int.MaxValue)
            .Min();
        Assert.True(lastRestore < firstRemove);

        // Removals: dependents before dependencies (product before picker)
        RecoveryPlanStep[] removals = recovery.Steps
            .Where(s => s.Operation == RecoveryOperation.RemoveCreated)
            .OrderBy(s => s.Sequence)
            .ToArray();
        if (removals.Length >= 2)
        {
            int productSeq = removals.First(s => s.StableKey.Contains(product.ToString("D"), StringComparison.OrdinalIgnoreCase)).Sequence;
            int pickerSeq = removals.First(s => s.StableKey.Contains(picker.ToString("D"), StringComparison.OrdinalIgnoreCase)).Sequence;
            Assert.True(productSeq < pickerSeq);
        }
    }

    [Fact]
    public void CreatePlan_DeterministicFingerprint()
    {
        SnapshotItem item = Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1109"), "Det", "det");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([item]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan a = Create(assessment, deployment, plan, baseline, observed);
        RecoveryPlan b = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(a.Fingerprint, b.Fingerprint);
        Assert.Equal(
            a.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint),
            b.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint));
    }

    [Fact]
    public void CreatePlan_UnsupportedComposition_Blocked()
    {
        Guid key = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1110");
        SnapshotItem composition = SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.Composition,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Composition, key),
            "Comp",
            new { key, alias = "comp" },
            "comp");
        EnvironmentSnapshot source = Snap([composition]);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = SyntheticCreatePlan(composition);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([composition]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Blocked, recovery.Status);
        Assert.Contains(recovery.Steps, s => s.Operation == RecoveryOperation.Blocked);
        Assert.Contains(recovery.Findings, f => f.Code == RecoveryFindingCode.UnsupportedRestoreOperation);
    }

    [Fact]
    public void CreatePlan_PartialDeployment_OnlyAppliedBecomeSteps()
    {
        var items = new[]
        {
            Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1111"), "P1", "p1"),
            Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1112"), "P2", "p2"),
            Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb1113"), "P3", "p3"),
        };
        EnvironmentSnapshot source = Snap(items);
        EnvironmentSnapshot baseline = Snap([]);
        PromotionPlan plan = Plan(source, baseline);
        Deployment deployment = _factory.Create(plan, null, "executor");
        DateTimeOffset utc = DateTimeOffset.UtcNow;
        DeploymentStep[] steps = deployment.Steps.OrderBy(s => s.Sequence).ToArray();
        steps[0] = steps[0].WithStatus(DeploymentStepStatus.Succeeded, utc, utc);
        steps[1] = steps[1].WithStatus(DeploymentStepStatus.Failed, utc, utc);
        steps[2] = steps[2].WithStatus(DeploymentStepStatus.Skipped, utc, utc);
        deployment = deployment.With(status: DeploymentStatus.PartiallyApplied, completedUtc: utc, steps: steps);
        EnvironmentSnapshot observed = Snap([items[0]]);

        RecoveryAssessment assessment = Assess(deployment, plan, baseline, observed, source);
        RecoveryPlan recovery = Create(assessment, deployment, plan, baseline, observed);

        Assert.Equal(RecoveryPlanStatus.Ready, recovery.Status);
        Assert.All(recovery.Steps, s => Assert.Equal(RecoveryOperation.RemoveCreated, s.Operation));
        Assert.Equal(assessment.Summary.RecommendedStepCount, recovery.Steps.Count(s => s.Operation != RecoveryOperation.Blocked));
    }

    private RecoveryPlan Create(
        RecoveryAssessment assessment,
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot baseline,
        EnvironmentSnapshot observed)
    {
        DependencyAnalysis deps = _dependencies.AnalyzeSnapshot(observed);
        return _engine.CreatePlan(assessment, deployment, plan, baseline, observed, deps, createdBy: "recovery-planner");
    }

    private RecoveryAssessment Assess(
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot baseline,
        EnvironmentSnapshot observed,
        EnvironmentSnapshot sourceSnapshot)
    {
        DependencyAnalysis deps = _dependencies.AnalyzeSnapshot(observed);
        return _assessment.Assess(
            deployment,
            plan,
            baseline,
            observed,
            sourceSnapshot,
            deps,
            existingVerification: null,
            currentTargetIdentity: deployment.TargetRemoteIdentity,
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

    private PromotionPlan SyntheticCreatePlan(SnapshotItem item)
    {
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot target = Snap([]);
        EnvironmentComparison comparison = _comparison.Compare(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);

        string fingerprint = PlanFingerprint.ComputeStep(
            PlanOperation.Create,
            item.StableKey,
            item.StableKey,
            null,
            SelectionReason.UserSelected,
            destructive: false,
            riskScore: 50,
            Array.Empty<StepCondition>(),
            Array.Empty<StepCondition>(),
            Array.Empty<string>());

        var step = new PromotionStep(
            Guid.NewGuid(),
            1,
            PlanOperation.Create,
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
            destructive: false,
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
            new PlanSummary(1, 1, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 1, 0, ImpactRiskLevel.High));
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

    private static SnapshotItem DataType(Guid key, string name) =>
        SnapshotItemFactory.CreateWithIdentity(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, key),
            name,
            new { key, name },
            name);
}
