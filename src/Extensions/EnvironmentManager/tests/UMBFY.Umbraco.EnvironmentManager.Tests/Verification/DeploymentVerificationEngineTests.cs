using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Domain.Verification;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Verification;

public sealed class DeploymentVerificationEngineTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();
    private readonly DeploymentFactory _factory = new();
    private readonly DeploymentVerificationEngine _engine = new();

    [Fact]
    public void Create_Matched_WhenObservedMatchesSourceFingerprint()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1011"), "A", "a");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([item]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        Assert.All(result.StepVerifications, s => Assert.Equal(StepVerificationStatus.Matched, s.Status));
        Assert.Equal(1, result.Summary.Matched);
        Assert.Equal(0, result.Summary.Mismatched);
    }

    [Fact]
    public void Create_Mismatch_WhenObservedFingerprintDiffers()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1012");
        SnapshotItem sourceItem = Doc(key, "A", "a");
        SnapshotItem observedItem = Doc(key, "A", "a-other");
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([observedItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.StepVerifications, s => s.Status == StepVerificationStatus.Mismatch);
        Assert.Contains(result.Findings, f => f.Code == "CreateStateMismatch");
        Assert.Contains(
            result.StepVerifications.First(s => s.Status == StepVerificationStatus.Mismatch).Differences,
            d => d.Contains("alias", StringComparison.Ordinal));
    }

    [Fact]
    public void Create_Matched_WhenObservedHasExtraRuntimeMetadata()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1040");
        SnapshotItem sourceItem = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            key,
            "Picker",
            new { key, name = "Picker", editorAlias = "Umbraco.Label" },
            logicalAlias: "Picker");
        SnapshotItem observedItem = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            key,
            "Picker",
            new
            {
                key,
                name = "Picker",
                editorAlias = "Umbraco.Label",
                editorUiAlias = "Umb.PropertyEditorUi.Label",
                databaseType = "Nvarchar",
                configuration = new { },
            },
            logicalAlias: "Picker");
        Assert.NotEqual(sourceItem.Fingerprint, observedItem.Fingerprint);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([observedItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        StepVerification createStep = Assert.Single(
            result.StepVerifications,
            s => s.Operation == PlanOperation.Create);
        Assert.Equal(StepVerificationStatus.Matched, createStep.Status);
        Assert.Contains(createStep.Evidence, e => e.Contains("ManagedSemanticMatch", StringComparison.Ordinal));
    }

    [Fact]
    public void Update_Matched_WhenFingerprintMatches()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1013");
        SnapshotItem sourceItem = Doc(key, "B", "b", extra: 2);
        SnapshotItem targetItem = Doc(key, "B", "b", extra: 1);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot target = Snap([targetItem]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([sourceItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        Assert.Contains(result.StepVerifications, s =>
            s.Operation == PlanOperation.Update && s.Status == StepVerificationStatus.Matched);
    }

    [Fact]
    public void Update_Matched_WhenObservedHasExtraRuntimeMetadata()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1041");
        SnapshotItem sourceItem = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            key,
            "Banner",
            new { key, name = "Banner", editorAlias = "Umbraco.TextBox" },
            logicalAlias: "Banner");
        SnapshotItem targetItem = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            key,
            "Banner Old",
            new { key, name = "Banner Old", editorAlias = "Umbraco.TextBox" },
            logicalAlias: "Banner");
        SnapshotItem observedItem = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            key,
            "Banner",
            new
            {
                key,
                name = "Banner",
                editorAlias = "Umbraco.TextBox",
                editorUiAlias = "Umb.PropertyEditorUi.TextBox",
                databaseType = "Nvarchar",
                configuration = new { maxChars = 100 },
            },
            logicalAlias: "Banner");
        Assert.NotEqual(sourceItem.Fingerprint, observedItem.Fingerprint);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot target = Snap([targetItem]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([observedItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        StepVerification updateStep = Assert.Single(
            result.StepVerifications,
            s => s.Operation == PlanOperation.Update);
        Assert.Equal(StepVerificationStatus.Matched, updateStep.Status);
        Assert.Contains(updateStep.Evidence, e => e.Contains("ManagedSemanticMatch", StringComparison.Ordinal));
    }

    [Fact]
    public void Update_Mismatch_WhenFingerprintDiffers()
    {
        Guid key = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1014");
        SnapshotItem sourceItem = Doc(key, "B", "b", extra: 2);
        SnapshotItem targetItem = Doc(key, "B", "b", extra: 1);
        SnapshotItem observedItem = Doc(key, "B", "b", extra: 9);
        EnvironmentSnapshot source = Snap([sourceItem]);
        EnvironmentSnapshot target = Snap([targetItem]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([observedItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.StepVerifications, s => s.Status == StepVerificationStatus.Mismatch);
        Assert.Contains(result.Findings, f => f.Code == "UpdateStateMismatch");
    }

    [Fact]
    public void Delete_Matched_WhenAbsent()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1015"), "C", "c");
        EnvironmentSnapshot source = Snap([]);
        EnvironmentSnapshot target = Snap([item]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        Assert.Contains(result.StepVerifications, s =>
            s.Operation == PlanOperation.Delete && s.Status == StepVerificationStatus.Matched);
    }

    [Fact]
    public void Delete_UnexpectedPresent_WhenStillPresent()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1016"), "C", "c");
        EnvironmentSnapshot source = Snap([]);
        EnvironmentSnapshot target = Snap([item]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([item]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.StepVerifications, s => s.Status == StepVerificationStatus.UnexpectedPresent);
        Assert.Contains(result.Findings, f => f.Code == "DeleteStillPresent");
    }

    [Fact]
    public void PartialDeployment_ReportsNotExecutedAndIncomplete()
    {
        var items = new[]
        {
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1017"), "P1", "p1"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1018"), "P2", "p2"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1019"), "P3", "p3"),
        };
        EnvironmentSnapshot source = Snap(items);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Assert.True(plan.Steps.Count >= 3);

        Deployment deployment = _factory.Create(plan, null, "executor");
        DateTimeOffset utc = DateTimeOffset.UtcNow;
        DeploymentStep[] steps = deployment.Steps.OrderBy(s => s.Sequence).ToArray();
        steps[0] = steps[0].WithStatus(DeploymentStepStatus.Succeeded, utc, utc);
        steps[1] = steps[1].WithStatus(DeploymentStepStatus.Failed, utc, utc);
        steps[2] = steps[2].WithStatus(DeploymentStepStatus.Skipped, utc, utc);
        deployment = deployment.With(status: DeploymentStatus.PartiallyApplied, completedUtc: utc, steps: steps);

        EnvironmentSnapshot observed = Snap([items[0]]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Incomplete, result.Status);
        Assert.Contains(result.StepVerifications, s => s.Status == StepVerificationStatus.NotExecuted);
        Assert.True(result.Summary.NotExecuted > 0);
    }

    [Fact]
    public void FailedBeforeMutation_Incomplete()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1020"), "F", "f");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = _factory.Create(plan, null, "executor")
            .With(status: DeploymentStatus.Failed, completedUtc: DateTimeOffset.UtcNow);
        Assert.Equal(0, deployment.SucceededSteps);

        DeploymentVerification result = Verify(deployment, plan, target, Snap([]), source);

        Assert.Equal(VerificationStatus.Incomplete, result.Status);
        Assert.Equal(0, result.Summary.Matched);
        Assert.All(result.StepVerifications, s => Assert.Equal(StepVerificationStatus.NotExecuted, s.Status));
        Assert.Equal(deployment.Steps.Count, result.Summary.NotExecuted);
    }

    [Fact]
    public void UnexpectedAdded_Detected()
    {
        SnapshotItem planned = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1021"), "Planned", "planned");
        SnapshotItem extra = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1022"), "Extra", "extra");
        EnvironmentSnapshot source = Snap([planned]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([planned, extra]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.UnexpectedChanges, u => u.Kind == UnexpectedChangeKind.UnexpectedAdded);
        Assert.Contains(result.Findings, f => f.Code == nameof(UnexpectedChangeKind.UnexpectedAdded));
        Assert.True(result.Summary.UnexpectedAdded > 0);
    }

    [Fact]
    public void UnexpectedModified_Detected()
    {
        SnapshotItem planned = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1023"), "Planned", "planned");
        SnapshotItem baselineOther = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1024"), "Other", "other", extra: 1);
        SnapshotItem observedOther = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1024"), "Other", "other", extra: 2);
        // Keep "other" in source+target so it is not a planned step; only mutate it in observed.
        EnvironmentSnapshot source = Snap([planned, baselineOther]);
        EnvironmentSnapshot target = Snap([baselineOther]);
        PromotionPlan plan = Plan(source, target);
        Assert.DoesNotContain(plan.Steps, s => s.DifferenceStableKey == baselineOther.StableKey);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([planned, observedOther]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.UnexpectedChanges, u => u.Kind == UnexpectedChangeKind.UnexpectedModified);
        Assert.True(result.Summary.UnexpectedModified > 0);
    }

    [Fact]
    public void UnexpectedRemoved_Detected()
    {
        SnapshotItem planned = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1025"), "Planned", "planned");
        SnapshotItem baselineOther = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1026"), "Other", "other");
        // Keep "other" unchanged in the plan; remove it only from observed.
        EnvironmentSnapshot source = Snap([planned, baselineOther]);
        EnvironmentSnapshot target = Snap([baselineOther]);
        PromotionPlan plan = Plan(source, target);
        Assert.DoesNotContain(plan.Steps, s => s.DifferenceStableKey == baselineOther.StableKey);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([planned]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.UnexpectedChanges, u => u.Kind == UnexpectedChangeKind.UnexpectedRemoved);
        Assert.True(result.Summary.UnexpectedRemoved > 0);
    }

    [Fact]
    public void BrokenDependency_CannotBeVerified()
    {
        Guid product = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1027");
        Guid picker = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1028");
        SnapshotItem pickerItem = DataType(picker, "Picker");
        SnapshotItem productItem = Doc(
            product,
            "Product",
            "product",
            properties: [new { alias = "p", dataTypeKey = picker }]);
        EnvironmentSnapshot source = Snap([productItem, pickerItem]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.Contains(plan.Steps, s => s.DependencyStepStableKeys.Count > 0);

        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([productItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.Contains(result.Findings, f => f.Code == "BrokenDependency");
        Assert.True(result.Summary.DependencyIssues > 0);
    }

    [Fact]
    public void DependencySuccess_WhenBothPresent()
    {
        Guid product = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1029");
        Guid picker = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1030");
        SnapshotItem pickerItem = DataType(picker, "Picker");
        SnapshotItem productItem = Doc(
            product,
            "Product",
            "product",
            properties: [new { alias = "p", dataTypeKey = picker }]);
        EnvironmentSnapshot source = Snap([productItem, pickerItem]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([productItem, pickerItem]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Verified, result.Status);
        Assert.DoesNotContain(result.Findings, f => f.Code is "BrokenDependency" or "UnresolvedDependency");
        Assert.Equal(0, result.Summary.DependencyIssues);
    }

    [Fact]
    public void TargetIdentityMismatch_Fails()
    {
        SnapshotItem item = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1031"), "T", "t");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target).WithTargetRemoteIdentity("remote-planned");
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        Assert.Equal("remote-planned", deployment.TargetRemoteIdentity);

        DeploymentVerification result = Verify(
            deployment,
            plan,
            target,
            Snap([item]),
            source,
            currentTargetIdentity: "remote-current");

        Assert.Equal(VerificationStatus.Failed, result.Status);
        Assert.Equal(VerificationFailureCode.TargetIdentityMismatch, result.FailureCode);
    }

    [Fact]
    public void Determinism_IgnoresOrdering()
    {
        var items = new[]
        {
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1032"), "D1", "d1"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1033"), "D2", "d2"),
            Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1034"), "D3", "d3"),
        };
        EnvironmentSnapshot source = Snap(items);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));

        EnvironmentSnapshot observedA = Snap(items);
        EnvironmentSnapshot observedB = Snap(items.Reverse());
        Deployment shuffled = deployment.With(steps: deployment.Steps.Reverse().ToArray());

        DeploymentVerification a = Verify(deployment, plan, target, observedA, source);
        DeploymentVerification b = Verify(shuffled, plan, target, observedB, source);

        Assert.Equal(a.Status, b.Status);
        Assert.Equal(a.Fingerprint, b.Fingerprint);
    }

    [Fact]
    public void CriticalMismatch_NeverVerifiedWithWarnings()
    {
        Guid matchedKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1035");
        Guid mismatchKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa1036");
        SnapshotItem matched = Doc(matchedKey, "Ok", "ok");
        SnapshotItem sourceMismatch = Doc(mismatchKey, "Bad", "bad");
        SnapshotItem observedMismatch = Doc(mismatchKey, "Bad", "bad-wrong");
        EnvironmentSnapshot source = Snap([matched, sourceMismatch]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan plan = Plan(source, target);
        Deployment deployment = MarkAllSucceeded(_factory.Create(plan, null, "executor"));
        EnvironmentSnapshot observed = Snap([matched, observedMismatch]);

        DeploymentVerification result = Verify(deployment, plan, target, observed, source);

        Assert.Equal(VerificationStatus.Mismatch, result.Status);
        Assert.NotEqual(VerificationStatus.VerifiedWithWarnings, result.Status);
        Assert.Contains(result.Findings, f => f.Severity == VerificationFindingSeverity.Critical);
        Assert.True(result.Summary.Mismatched >= 1);
    }

    private DeploymentVerification Verify(
        Deployment deployment,
        PromotionPlan plan,
        EnvironmentSnapshot plannedBaseline,
        EnvironmentSnapshot observed,
        EnvironmentSnapshot sourceSnapshot,
        string? currentTargetIdentity = null)
    {
        DependencyAnalysis deps = _dependencies.AnalyzeSnapshot(observed);
        return _engine.Verify(
            deployment,
            plan,
            plannedTargetBaseline: plannedBaseline,
            observed,
            sourceSnapshot: sourceSnapshot,
            deps,
            currentTargetIdentity: currentTargetIdentity ?? deployment.TargetRemoteIdentity,
            actor: "verifier");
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
