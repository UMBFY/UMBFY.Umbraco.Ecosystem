using System.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Planning;

public sealed class PromotionPlanEngineTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();
    private readonly PromotionPlanEngine _planner = new();

    [Fact]
    public void Mapping_AddedModifiedRemoved()
    {
        Guid a = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0701");
        Guid b = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0702");
        Guid c = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0703");
        SnapshotItem added = Doc(a, "Promo", "promo");
        SnapshotItem kept = Doc(b, "Article", "article", extra: 1);
        SnapshotItem keptTarget = Doc(b, "Article", "article", extra: 2);
        SnapshotItem removed = Doc(c, "Legacy", "legacy");

        PromotionPlan plan = Plan(Snap([added, kept]), Snap([keptTarget, removed]));
        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Create && s.DifferenceStableKey.Contains(a.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Update && s.DifferenceStableKey.Contains(b.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Delete && s.DifferenceStableKey.Contains(c.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(plan.Steps, s => s.Operation == PlanOperation.NoOp);
    }

    [Fact]
    public void CreationOrder_DataTypeThenCompositionThenArticle()
    {
        Guid dt = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0701");
        Guid seo = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0702");
        Guid article = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0703");
        SnapshotItem dataType = Item(SnapshotItemKind.DataType, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dt), "DT", new { key = dt, name = "DT" }, "DT");
        SnapshotItem composition = Doc(seo, "SEO", "seo", properties: [new { alias = "t", dataTypeKey = dt }]);
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);

        PromotionPlan plan = Plan(Snap([dataType, composition, art]), Snap([]));
        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.Equal(3, plan.Steps.Count);
        Assert.Equal(PlanOperation.Create, plan.Steps[0].Operation);
        Assert.Contains(dt.ToString("D"), plan.Steps[0].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(seo.ToString("D"), plan.Steps[1].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(article.ToString("D"), plan.Steps[2].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeletionOrder_DependentBeforeDependency()
    {
        Guid seo = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0701");
        Guid article = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0702");
        SnapshotItem composition = Doc(seo, "SEO", "seo");
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);

        PromotionPlan plan = Plan(Snap([]), Snap([composition, art]));
        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.Equal(2, plan.Steps.Count);
        Assert.Equal(PlanOperation.Delete, plan.Steps[0].Operation);
        Assert.Contains(article.ToString("D"), plan.Steps[0].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(seo.ToString("D"), plan.Steps[1].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UpdateIntroducesDependency_CreateThenUpdate()
    {
        Guid article = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0701");
        Guid picker = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0702");
        SnapshotItem pickerItem = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, picker),
            "Picker",
            new { key = picker, name = "Picker" },
            "Picker");
        SnapshotItem sourceArticle = Doc(article, "Article", "article", properties: [new { alias = "p", dataTypeKey = picker }]);
        SnapshotItem targetArticle = Doc(article, "Article", "article", properties: []);

        PromotionPlan plan = Plan(Snap([sourceArticle, pickerItem]), Snap([targetArticle]));
        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.Equal(PlanOperation.Create, plan.Steps[0].Operation);
        Assert.Contains(picker.ToString("D"), plan.Steps[0].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(PlanOperation.Update, plan.Steps[1].Operation);
    }

    [Fact]
    public void SelectionClosure_IncludesRequiredDependencies()
    {
        Guid dt = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0701");
        Guid seo = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0702");
        Guid article = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0703");
        SnapshotItem dataType = Item(SnapshotItemKind.DataType, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dt), "DT", new { key = dt, name = "DT" }, "DT");
        SnapshotItem composition = Doc(seo, "SEO", "seo", properties: [new { alias = "t", dataTypeKey = dt }]);
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);

        EnvironmentSnapshot source = Snap([dataType, composition, art]);
        EnvironmentSnapshot target = Snap([]);
        EnvironmentComparison comparison = CompareFixed(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        string articleKey = comparison.Differences.First(d => d.StableKey.Contains(article.ToString("D"), StringComparison.OrdinalIgnoreCase)).StableKey;

        DependencyAnalysis targetDeps = _dependencies.AnalyzeSnapshot(target);
        PromotionPlan plan = _planner.CreatePlan(
            comparison,
            deps,
            impact,
            PlanSelection.Selected([articleKey]),
            planId: Guid.Parse("11111111-1111-4111-8111-111111110701"),
            targetDependencyAnalysis: targetDeps);

        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.Contains(plan.Steps, s => s.SelectionReason == SelectionReason.UserSelected && s.DifferenceStableKey == articleKey);
        Assert.Contains(plan.Steps, s => s.SelectionReason == SelectionReason.RequiredDependency && s.DifferenceStableKey.Contains(seo.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(plan.Steps, s => s.SelectionReason == SelectionReason.RequiredDependency && s.DifferenceStableKey.Contains(dt.ToString("D"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void UnsafeDelete_BlocksWhenDependentRemains()
    {
        Guid seo = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000701");
        Guid article = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000702");
        SnapshotItem composition = Doc(seo, "SEO", "seo");
        SnapshotItem art = Doc(article, "Article", "article", compositions: [new { key = seo, alias = "seo" }]);

        EnvironmentSnapshot source = Snap([art]); // SEO removed from source, Article remains
        EnvironmentSnapshot target = Snap([composition, art]);
        EnvironmentComparison comparison = CompareFixed(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        string seoKey = comparison.Differences.First(d => d.State == DifferenceState.Removed).StableKey;

        DependencyAnalysis targetDeps = _dependencies.AnalyzeSnapshot(target);
        PromotionPlan plan = _planner.CreatePlan(
            comparison,
            deps,
            impact,
            PlanSelection.Selected([seoKey]),
            targetDependencyAnalysis: targetDeps);

        Assert.Equal(PlanStatus.Blocked, plan.Status);
        Assert.Contains(plan.Blockers, b => b.Code == "UnsafeDelete");
        Assert.Empty(plan.Steps);
    }

    [Fact]
    public void AccompanyingChanges_NoMissingDependencyBlocker()
    {
        Guid product = Guid.Parse("12121212-1212-4121-8121-121212120701");
        Guid picker = Guid.Parse("12121212-1212-4121-8121-121212120702");
        SnapshotItem pickerItem = Item(SnapshotItemKind.DataType, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, picker), "Picker", new { key = picker, name = "Picker" }, "Picker");
        SnapshotItem productItem = Doc(product, "Product", "product", properties: [new { alias = "p", dataTypeKey = picker }]);

        PromotionPlan plan = Plan(Snap([productItem, pickerItem]), Snap([]));
        Assert.Equal(PlanStatus.Ready, plan.Status);
        Assert.DoesNotContain(plan.Blockers, b => b.Code == "RequiredDependencyMissing");
        Assert.Equal(PlanOperation.Create, plan.Steps[0].Operation);
        Assert.Contains(picker.ToString("D"), plan.Steps[0].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(product.ToString("D"), plan.Steps[1].DifferenceStableKey, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Conflict_IsBlocked()
    {
        SnapshotItem source = Doc(Guid.Parse("13131313-1313-4131-8131-131313130701"), "Article", "article");
        SnapshotItem t1 = Doc(Guid.Parse("13131313-1313-4131-8131-131313130702"), "Article A", "article");
        SnapshotItem t2 = Doc(Guid.Parse("13131313-1313-4131-8131-131313130703"), "Article B", "article");
        PromotionPlan plan = Plan(Snap([source]), Snap([t1, t2]));
        Assert.Equal(PlanStatus.Blocked, plan.Status);
        Assert.Contains(plan.Blockers, b => b.Code is "Conflict" or "ImpactBlocking");
    }

    [Fact]
    public void Preconditions_PresentForCreateUpdateDelete()
    {
        Guid a = Guid.Parse("14141414-1414-4141-8141-141414140701");
        Guid b = Guid.Parse("14141414-1414-4141-8141-141414140702");
        Guid c = Guid.Parse("14141414-1414-4141-8141-141414140703");
        PromotionPlan plan = Plan(
            Snap([Doc(a, "A", "a"), Doc(b, "B", "b", extra: 2)]),
            Snap([Doc(b, "B", "b", extra: 1), Doc(c, "C", "c")]));

        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Create && s.Preconditions.Any(p => p.Code == "TargetItemAbsent"));
        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Update && s.Preconditions.Any(p => p.Code == "ExpectedTargetFingerprint"));
        Assert.Contains(plan.Steps, s => s.Operation == PlanOperation.Delete && s.Preconditions.Any(p => p.Code == "ExpectedTargetFingerprint"));
    }

    [Fact]
    public void Determinism_IdenticalFingerprints()
    {
        Guid key = Guid.Parse("15151515-1515-4151-8151-151515150701");
        EnvironmentSnapshot source = Snap([Doc(key, "X", "x")]);
        EnvironmentSnapshot target = Snap([]);
        PromotionPlan a = Plan(source, target);
        PromotionPlan b = Plan(source, target);
        Assert.Equal(a.PlanFingerprint, b.PlanFingerprint);
        Assert.Equal(a.Steps.Select(s => s.Fingerprint), b.Steps.Select(s => s.Fingerprint));
    }

    [Fact]
    public void Preflight_PassedAndFailedStale()
    {
        Guid key = Guid.Parse("16161616-1616-4161-8161-161616160701");
        PromotionPlan plan = Plan(Snap([Doc(key, "X", "x")]), Snap([]));
        PreflightResult passed = PlanPreflightEngine.Run(
            plan,
            new PlanFreshnessResult(
                FreshnessState.Fresh,
                null,
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint,
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint));
        Assert.Equal(PreflightStatus.Passed, passed.Status);

        PromotionPlan stale = plan.WithStatus(PlanStatus.Stale, "TargetChanged");
        PreflightResult failed = PlanPreflightEngine.Run(
            stale,
            new PlanFreshnessResult(
                FreshnessState.TargetChanged,
                "TargetChanged",
                plan.SourceSnapshotFingerprint,
                plan.TargetSnapshotFingerprint,
                plan.SourceSnapshotFingerprint,
                "different"));
        Assert.Equal(PreflightStatus.Failed, failed.Status);
    }

    [Fact]
    public void Performance_100Steps()
    {
        var source = new List<SnapshotItem>();
        var target = new List<SnapshotItem>();
        for (int i = 0; i < 100; i++)
        {
            Guid key = Guid.Parse($"17171717-1717-4171-8171-{i:D12}");
            source.Add(Doc(key, $"Item{i}", $"item{i}", extra: i));
            target.Add(Doc(key, $"Item{i}", $"item{i}", extra: i + 1));
        }

        Stopwatch sw = Stopwatch.StartNew();
        PromotionPlan plan = Plan(Snap(source), Snap(target));
        sw.Stop();
        Assert.Equal(100, plan.Steps.Count);
        Assert.True(sw.ElapsedMilliseconds < 15000, $"100 steps took {sw.ElapsedMilliseconds}ms");
        // Measured for ENV-07 report (not inventing): write elapsed for agents/CI logs.
        System.Console.WriteLine($"ENV07_PERF_100_STEPS_MS={sw.ElapsedMilliseconds}");
    }

    [Fact]
    public void Performance_1000Steps()
    {
        var source = new List<SnapshotItem>();
        var target = new List<SnapshotItem>();
        for (int i = 0; i < 1000; i++)
        {
            Guid key = Guid.Parse($"18181818-1818-4181-8181-{i:D12}");
            source.Add(Doc(key, $"Item{i}", $"item{i}", extra: i));
            target.Add(Doc(key, $"Item{i}", $"item{i}", extra: i + 1));
        }

        Stopwatch sw = Stopwatch.StartNew();
        PromotionPlan plan = Plan(Snap(source), Snap(target));
        sw.Stop();
        Assert.Equal(1000, plan.Steps.Count);
        Assert.True(sw.ElapsedMilliseconds < 60000, $"1000 steps took {sw.ElapsedMilliseconds}ms");
        System.Console.WriteLine($"ENV07_PERF_1000_STEPS_MS={sw.ElapsedMilliseconds}");
    }

    private PromotionPlan Plan(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison comparison = CompareFixed(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        DependencyAnalysis targetDeps = _dependencies.AnalyzeSnapshot(target);
        ImpactAnalysis impact = _impact.Analyze(comparison, deps);
        return _planner.CreatePlan(comparison, deps, impact, PlanSelection.All(), targetDependencyAnalysis: targetDeps);
    }

    private EnvironmentComparison CompareFixed(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison raw = _comparison.Compare(source, target);
        // Rebuild with fixed env ids so planner identity checks are stable
        return new EnvironmentComparison(
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa07aa"),
            Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb07bb"),
            Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc07cc"),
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

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items) =>
        new(
            Guid.NewGuid(),
            Guid.Parse("99999999-9999-4999-8999-999999990707"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            items);

    private static SnapshotItem Doc(
        Guid key,
        string name,
        string alias,
        object[]? compositions = null,
        object[]? properties = null,
        int? extra = null)
    {
        object payload = new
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
        };
        return Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
            name,
            payload,
            alias);
    }

    private static SnapshotItem Item(
        SnapshotItemKind kind,
        string stableKey,
        string name,
        object payload,
        string? logicalAlias = null) =>
        SnapshotItemFactory.CreateWithIdentity(kind, stableKey, name, payload, logicalAlias);
}
