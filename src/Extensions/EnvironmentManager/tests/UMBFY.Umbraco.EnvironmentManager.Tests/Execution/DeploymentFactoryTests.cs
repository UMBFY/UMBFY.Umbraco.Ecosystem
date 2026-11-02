using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Execution;

public sealed class DeploymentFactoryTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly DeploymentFactory _factory = new();

    [Fact]
    public void Create_UsesPersistedPlanSteps_NeverClientSteps()
    {
        PromotionPlan plan = Plan(
            Snap([Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0921"), "A", "a")]),
            Snap([]));
        Deployment deployment = _factory.Create(plan, approvalRequestId: Guid.NewGuid(), startedBy: "executor");

        Assert.Equal(plan.Id, deployment.PlanId);
        Assert.Equal(plan.PlanFingerprint, deployment.PlanFingerprint);
        Assert.Equal(plan.Steps.Count, deployment.Steps.Count);
        Assert.Equal(
            plan.Steps.OrderBy(s => s.Sequence).Select(s => s.Fingerprint),
            deployment.Steps.OrderBy(s => s.Sequence).Select(s => s.PlanStepFingerprint));
        Assert.Equal("executor", deployment.StartedBy);
        Assert.Equal(DeploymentSchemaVersion.CurrentLabel, deployment.SchemaVersion);
        Assert.Equal(ExecutionPolicyVersion.CurrentLabel, deployment.PolicyVersion);
        Assert.False(string.IsNullOrWhiteSpace(deployment.DeploymentFingerprint));
    }

    [Fact]
    public void Create_SetsTargetRemoteIdentity_FromPlanOrEnvironmentFallback()
    {
        PromotionPlan plan = Plan(
            Snap([Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0922"), "A", "a")]),
            Snap([]));
        Assert.True(string.IsNullOrWhiteSpace(plan.TargetRemoteIdentity));

        Deployment withoutPlanIdentity = _factory.Create(plan, null, "executor");
        Assert.Equal(plan.TargetEnvironmentId.ToString("D"), withoutPlanIdentity.TargetRemoteIdentity);

        PromotionPlan withIdentity = plan.WithTargetRemoteIdentity("remote-env-09");
        Deployment withPlanIdentity = _factory.Create(withIdentity, null, "executor");
        Assert.Equal("remote-env-09", withPlanIdentity.TargetRemoteIdentity);
    }

    [Fact]
    public void DeploymentFingerprint_ExcludesRuntimeTimestamps()
    {
        PromotionPlan plan = Plan(
            Snap([Doc(Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0921"), "B", "b")]),
            Snap([]));
        Deployment a = _factory.Create(plan, null, "executor", deploymentId: Guid.Parse("11111111-1111-4111-8111-111111111921"));
        Deployment b = _factory.Create(plan, null, "other-actor", deploymentId: Guid.Parse("22222222-2222-4222-8222-222222222921"));
        Assert.Equal(a.DeploymentFingerprint, b.DeploymentFingerprint);
    }

    [Fact]
    public void StepOrder_MatchesPlanSequence()
    {
        var items = new[]
        {
            Doc(Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0921"), "C1", "c1"),
            Doc(Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0921"), "C2", "c2"),
            Doc(Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0921"), "C3", "c3"),
        };
        PromotionPlan plan = Plan(Snap(items), Snap([]));
        Deployment deployment = _factory.Create(plan, null, "executor");
        Assert.Equal(
            plan.Steps.OrderBy(s => s.Sequence).Select(s => s.Sequence),
            deployment.Steps.OrderBy(s => s.Sequence).Select(s => s.Sequence));
    }

    private PromotionPlan Plan(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison comparison = _comparison.Compare(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        DependencyAnalysis targetDeps = _dependencies.AnalyzeSnapshot(target);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        return _planner.CreatePlan(comparison, deps, impact, PlanSelection.All(), targetDependencyAnalysis: targetDeps, createdBy: "planner");
    }

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items) =>
        new(Guid.NewGuid(), Guid.NewGuid(), DateTimeOffset.UtcNow, SnapshotSchemaVersion.CurrentLabel, items);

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
