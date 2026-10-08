using System.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact.Rules;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Impact;

public sealed class ImpactAnalysisEngineTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DependencyAnalysisEngine _dependencies = new();
    private readonly ImpactAnalysisEngine _impact = new();

    [Fact]
    public void ChangeNature_MapsDifferenceStates()
    {
        Guid a = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0601");
        Guid b = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0602");
        SnapshotItem added = Doc(a, "Promo", "promo");
        SnapshotItem kept = Doc(b, "Article", "article");
        SnapshotItem removed = Doc(Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0603"), "Legacy", "legacy");

        EnvironmentSnapshot source = Snap([added, kept], Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0610"));
        EnvironmentSnapshot target = Snap(
            [
                Item(kept.Kind, kept.StableKey, kept.DisplayName, new { key = b, alias = "article", compositions = Array.Empty<object>(), allowedTemplates = Array.Empty<object>(), propertyGroups = Array.Empty<object>(), orphanProperties = Array.Empty<object>(), x = 1 }, "article"),
                removed,
            ],
            Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0611"));

        ImpactAnalysis analysis = Analyze(source, target);
        Assert.Contains(analysis.Findings, f => f.DifferenceState == DifferenceState.Added && f.ChangeNature == ChangeNature.Additive);
        Assert.Contains(analysis.Findings, f => f.DifferenceState == DifferenceState.Modified && f.ChangeNature == ChangeNature.Modification);
        Assert.Contains(analysis.Findings, f => f.DifferenceState == DifferenceState.Removed && f.ChangeNature == ChangeNature.Destructive);
    }

    [Fact]
    public void Additive_LowRisk_NotBlocking()
    {
        Guid key = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0601");
        SnapshotItem promo = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, key),
            "ENV06 Promo Banner",
            new { key, name = "ENV06 Promo Banner", editorAlias = "Umbraco.TextBox" },
            "ENV06 Promo Banner");

        ImpactAnalysis analysis = Analyze(Snap([promo]), Snap([]));
        ImpactFinding finding = Assert.Single(analysis.Findings);
        Assert.Equal(ChangeNature.Additive, finding.ChangeNature);
        Assert.True(finding.RiskScore < 40);
        Assert.False(finding.BlocksAutomaticPlanning);
        Assert.Equal(PlanningReadiness.Ready, analysis.Summary.PlanningReadiness);
    }

    [Fact]
    public void MissingRequiredDependency_Blocks_WhenNotInChangeSet()
    {
        Guid productKey = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0601");
        Guid pickerKey = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0602");
        SnapshotItem product = Doc(
            productKey,
            "ENV06 Product",
            "env06Product",
            compositions: Array.Empty<object>(),
            properties: [new { alias = "picker", dataTypeKey = pickerKey }]);

        ImpactAnalysis analysis = Analyze(Snap([product]), Snap([]));
        ImpactFinding finding = Assert.Single(analysis.Findings, f => f.DifferenceStableKey.Contains(productKey.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.True(finding.BlocksAutomaticPlanning);
        Assert.Contains(finding.RiskFactors, r => r.Code == "RequiredDependencyMissing");
        Assert.Equal(PlanningReadiness.Blocked, analysis.Summary.PlanningReadiness);
        Assert.True(finding.RiskScore >= 40);
    }

    [Fact]
    public void AccompanyingDependency_SatisfiesMissing_NotBlocking()
    {
        Guid productKey = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0601");
        Guid pickerKey = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0602");
        SnapshotItem picker = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, pickerKey),
            "ENV06 Product Picker",
            new { key = pickerKey, name = "ENV06 Product Picker" },
            "ENV06 Product Picker");
        SnapshotItem product = Doc(
            productKey,
            "ENV06 Product",
            "env06Product",
            compositions: Array.Empty<object>(),
            properties: [new { alias = "picker", dataTypeKey = pickerKey }]);

        ImpactAnalysis analysis = Analyze(Snap([product, picker]), Snap([]));
        ImpactFinding productFinding = Assert.Single(analysis.Findings, f => f.DifferenceStableKey.Contains(productKey.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(productFinding.RiskFactors, r => r.Code == "RequiredDependencyMissing");
        Assert.Contains(productFinding.RiskFactors, r => r.Code == "MissingDependencySatisfiedByChangeSet");
        Assert.False(productFinding.BlocksAutomaticPlanning);
        Assert.Empty(productFinding.MissingDependencies);
    }

    [Fact]
    public void Removal_ReportsBlastRadiusAndElevatedRisk()
    {
        Guid seoKey = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0601");
        Guid articleKey = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0602");
        Guid productKey = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0603");
        SnapshotItem seo = Doc(seoKey, "ENV06 SEO", "env06Seo");
        SnapshotItem article = Doc(articleKey, "Article", "article", compositions: [new { key = seoKey, alias = "env06Seo" }]);
        SnapshotItem product = Doc(productKey, "Product", "product", compositions: [new { key = seoKey, alias = "env06Seo" }]);

        // Source intends removal of SEO; target still has SEO + dependents
        EnvironmentSnapshot source = Snap([article, product]);
        EnvironmentSnapshot target = Snap([seo, article, product]);
        ImpactAnalysis analysis = Analyze(source, target);
        ImpactFinding removal = Assert.Single(analysis.Findings, f => f.DifferenceState == DifferenceState.Removed);
        Assert.Equal(ChangeNature.Destructive, removal.ChangeNature);
        Assert.Equal(2, removal.DirectDependentCount);
        Assert.Contains(removal.DirectDependents, d => d.Contains(articleKey.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.Contains(removal.DirectDependents, d => d.Contains(productKey.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.True(removal.RiskScore >= 40);
    }

    [Fact]
    public void BlastRadius_DirectAndTransitive()
    {
        // D → C → B → A  (A depends on B depends on C depends on D)
        Guid a = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000601");
        Guid b = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000602");
        Guid c = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000603");
        Guid d = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000604");
        SnapshotItem nodeD = Item(SnapshotItemKind.DataType, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, d), "D", new { key = d, name = "D" }, "D");
        SnapshotItem nodeC = Doc(c, "C", "c", properties: [new { alias = "p", dataTypeKey = d }]);
        SnapshotItem nodeB = Doc(b, "B", "b", compositions: [new { key = c, alias = "c" }]);
        SnapshotItem nodeA = Doc(a, "A", "a", compositions: [new { key = b, alias = "b" }]);

        // Modify D (source changes name)
        SnapshotItem nodeDModified = Item(SnapshotItemKind.DataType, nodeD.StableKey, "D", new { key = d, name = "D2" }, "D");
        EnvironmentSnapshot source = Snap([nodeA, nodeB, nodeC, nodeDModified]);
        EnvironmentSnapshot target = Snap([nodeA, nodeB, nodeC, nodeD]);
        ImpactAnalysis analysis = Analyze(source, target);
        ImpactFinding finding = Assert.Single(analysis.Findings, f => f.DifferenceStableKey == nodeD.StableKey);
        Assert.Contains(nodeC.StableKey, finding.DirectDependents);
        Assert.Contains(nodeB.StableKey, finding.TransitiveDependents);
        Assert.Contains(nodeA.StableKey, finding.TransitiveDependents);
    }

    [Fact]
    public void Conflict_IsBlockingCritical()
    {
        SnapshotItem source = Doc(Guid.Parse("11111111-1111-4111-8111-111111110601"), "Article", "article");
        SnapshotItem t1 = Doc(Guid.Parse("11111111-1111-4111-8111-111111110602"), "Article A", "article");
        SnapshotItem t2 = Doc(Guid.Parse("11111111-1111-4111-8111-111111110603"), "Article B", "article");
        ImpactAnalysis analysis = Analyze(Snap([source]), Snap([t1, t2]));
        Assert.Contains(analysis.Findings, f => f.ChangeNature == ChangeNature.Conflict && f.BlocksAutomaticPlanning);
        Assert.Equal(PlanningReadiness.Blocked, analysis.Summary.PlanningReadiness);
        Assert.Equal(ImpactRiskLevel.Critical, analysis.Summary.OverallRisk);
    }

    [Fact]
    public void Determinism_IdenticalFingerprints()
    {
        Guid key = Guid.Parse("22222222-2222-4222-8222-222222220601");
        SnapshotItem item = Doc(key, "X", "x");
        EnvironmentSnapshot source = Snap([item]);
        EnvironmentSnapshot target = Snap([]);
        ImpactAnalysis a = Analyze(source, target);
        ImpactAnalysis b = Analyze(source, target);
        Assert.Equal(a.ImpactFingerprint, b.ImpactFingerprint);

        // Rule registration order should not matter
        var shuffled = new ImpactAnalysisEngine(
        [
            new DriftContextRiskRule(),
            new MissingRequiredDependencyRiskRule(),
            new ChangeNatureRiskRule(),
            new BlastRadiusRiskRule(),
            new DestructiveFieldRiskRule(),
            new DependencyResolutionRiskRule(),
        ]);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, _comparison.Compare(source, target));
        ImpactAnalysis c = shuffled.Analyze(_comparison.Compare(source, target), deps);
        Assert.Equal(a.ImpactFingerprint, c.ImpactFingerprint);
    }

    [Fact]
    public void ScoreBounds_NeverExceed100()
    {
        Guid seoKey = Guid.Parse("33333333-3333-4333-8333-333333330601");
        var items = new List<SnapshotItem> { Doc(seoKey, "SEO", "seo") };
        for (int i = 0; i < 20; i++)
        {
            Guid k = Guid.Parse($"33333333-3333-4333-8333-{i:D12}");
            items.Add(Doc(k, $"D{i}", $"d{i}", compositions: [new { key = seoKey, alias = "seo" }]));
        }

        ImpactAnalysis analysis = Analyze(Snap(items.Skip(1)), Snap(items));
        ImpactFinding removal = Assert.Single(analysis.Findings, f => f.DifferenceState == DifferenceState.Removed);
        Assert.InRange(removal.RiskScore, 0, 100);
    }

    [Fact]
    public void PropertyRemoval_IsDestructiveModification()
    {
        Guid key = Guid.Parse("44444444-4444-4444-8444-444444440601");
        Guid dt = Guid.Parse("44444444-4444-4444-8444-444444440602");
        // Source intends removal of summary; Target still has it (ENV-03 field = Added on target-only path).
        SnapshotItem source = Doc(key, "Article", "article", properties: []);
        SnapshotItem target = Doc(key, "Article", "article", properties: [new { alias = "summary", dataTypeKey = dt }]);
        ImpactAnalysis analysis = Analyze(Snap([source]), Snap([target]));
        ImpactFinding finding = Assert.Single(analysis.Findings);
        Assert.Equal(DifferenceState.Modified, finding.DifferenceState);
        Assert.Equal(ChangeNature.Destructive, finding.ChangeNature);
        Assert.Contains(finding.DestructiveChanges, d => d.Code == "PropertyRemoved");
        Assert.Contains(finding.RiskFactors, r => r.Code == "PropertyRemoved");
        Assert.True(finding.RiskScore >= 40);
    }

    [Fact]
    public void ReadyWithWarnings_ElevatedNonBlockingRisk()
    {
        // Removal with large proven dependents → High advisory risk, not blocking.
        Guid seoKey = Guid.Parse("66666666-6666-4666-8666-666666660601");
        var items = new List<SnapshotItem> { Doc(seoKey, "SEO", "seo") };
        for (int i = 0; i < 12; i++)
        {
            Guid k = Guid.Parse($"66666666-6666-4666-8666-{i:D12}");
            items.Add(Doc(k, $"D{i}", $"d{i}", compositions: [new { key = seoKey, alias = "seo" }]));
        }

        ImpactAnalysis analysis = Analyze(Snap(items.Skip(1)), Snap(items));
        ImpactFinding removal = Assert.Single(analysis.Findings, f => f.DifferenceState == DifferenceState.Removed);
        Assert.True(removal.RiskScore >= 60);
        Assert.False(removal.BlocksAutomaticPlanning);
        Assert.Equal(PlanningReadiness.ReadyWithWarnings, analysis.Summary.PlanningReadiness);
        Assert.Equal(0, analysis.Summary.Blocking);
    }

    [Fact]
    public void Performance_1000Changes()
    {
        var sourceItems = new List<SnapshotItem>();
        var targetItems = new List<SnapshotItem>();
        for (int i = 0; i < 1000; i++)
        {
            Guid key = Guid.Parse($"77777777-7777-4777-8777-{i:D12}");
            sourceItems.Add(Doc(key, $"Item{i}", $"item{i}", extra: i));
            targetItems.Add(Doc(key, $"Item{i}", $"item{i}", extra: i + 1));
        }

        Stopwatch sw = Stopwatch.StartNew();
        ImpactAnalysis analysis = Analyze(Snap(sourceItems), Snap(targetItems));
        sw.Stop();
        Assert.Equal(1000, analysis.Findings.Count);
        Assert.True(sw.ElapsedMilliseconds < 60000, $"1000 changes took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void Performance_100Changes()
    {
        var sourceItems = new List<SnapshotItem>();
        var targetItems = new List<SnapshotItem>();
        for (int i = 0; i < 100; i++)
        {
            Guid key = Guid.Parse($"55555555-5555-4555-8555-{i:D12}");
            sourceItems.Add(Doc(key, $"Item{i}", $"item{i}", extra: i));
            targetItems.Add(Doc(key, $"Item{i}", $"item{i}", extra: i + 1));
        }

        Stopwatch sw = Stopwatch.StartNew();
        ImpactAnalysis analysis = Analyze(Snap(sourceItems), Snap(targetItems));
        sw.Stop();
        Assert.Equal(100, analysis.Findings.Count);
        Assert.True(sw.ElapsedMilliseconds < 10000, $"100 changes took {sw.ElapsedMilliseconds}ms");
    }

    private ImpactAnalysis Analyze(EnvironmentSnapshot source, EnvironmentSnapshot target)
    {
        EnvironmentComparison comparison = _comparison.Compare(source, target);
        DependencyAnalysis deps = _dependencies.AnalyzeComparison(source, target, comparison);
        return _impact.Analyze(comparison, deps);
    }

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items, Guid? environmentId = null) =>
        new(
            Guid.NewGuid(),
            environmentId ?? Guid.Parse("99999999-9999-4999-8999-999999990606"),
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
