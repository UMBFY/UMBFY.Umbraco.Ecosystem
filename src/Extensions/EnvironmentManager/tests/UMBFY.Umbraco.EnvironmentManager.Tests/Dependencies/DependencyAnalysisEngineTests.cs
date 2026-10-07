using System.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Dependencies;

public sealed class DependencyAnalysisEngineTests
{
    private readonly DependencyAnalysisEngine _engine = new();

    [Fact]
    public void DocumentType_ExtractsCompositionDataTypeAndTemplate()
    {
        Guid articleKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001");
        Guid seoKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0002");
        Guid dtKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0003");
        Guid templateKey = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0004");

        SnapshotItem seo = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, seoKey),
            "ENV05 SEO",
            new { key = seoKey, alias = "env05Seo", compositions = Array.Empty<object>(), propertyGroups = Array.Empty<object>(), orphanProperties = Array.Empty<object>(), allowedTemplates = Array.Empty<object>() },
            "env05Seo");
        SnapshotItem dt = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dtKey),
            "ENV05 Rich Text",
            new { key = dtKey, name = "ENV05 Rich Text", editorAlias = "Umbraco.RichText" },
            "ENV05 Rich Text");
        SnapshotItem template = Item(
            SnapshotItemKind.Template,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Template, templateKey),
            "ENV05 Article",
            new { key = templateKey, alias = "env05Article", masterTemplateAlias = (string?)null },
            "env05Article");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "ENV05 Article",
            new
            {
                key = articleKey,
                alias = "env05Article",
                compositions = new[] { new { key = seoKey, alias = "env05Seo" } },
                allowedTemplates = new[] { new { key = templateKey, alias = "env05Article" } },
                defaultTemplateAlias = "env05Article",
                propertyGroups = new[]
                {
                    new
                    {
                        alias = "content",
                        properties = new[]
                        {
                            new { alias = "body", dataTypeKey = dtKey },
                        },
                    },
                },
                orphanProperties = Array.Empty<object>(),
            },
            "env05Article");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([article, seo, dt, template]));
        Assert.Equal(DependencyGraphSchemaVersion.CurrentLabel, analysis.GraphSchemaVersion);
        Assert.Contains(analysis.Edges, e =>
            e.FromStableKey == article.StableKey &&
            e.ToStableKey == seo.StableKey &&
            e.Type == DependencyType.Composition &&
            e.Resolution == DependencyResolution.Resolved &&
            e.Confidence == MatchConfidence.Strong);
        Assert.Contains(analysis.Edges, e =>
            e.FromStableKey == article.StableKey &&
            e.ToStableKey == dt.StableKey &&
            e.Type == DependencyType.DataType &&
            e.Resolution == DependencyResolution.Resolved);
        Assert.Contains(analysis.Edges, e =>
            e.FromStableKey == article.StableKey &&
            e.ToStableKey == template.StableKey &&
            e.Type == DependencyType.Template &&
            e.Resolution == DependencyResolution.Resolved);
    }

    [Fact]
    public void ElementType_ExtractsCompositionAndDataType()
    {
        Guid elementKey = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0001");
        Guid compKey = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0002");
        Guid dtKey = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbb0003");

        SnapshotItem comp = Item(
            SnapshotItemKind.ElementType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, compKey),
            "Block SEO",
            new { key = compKey, alias = "blockSeo", compositions = Array.Empty<object>(), propertyGroups = Array.Empty<object>(), orphanProperties = Array.Empty<object>() },
            "blockSeo");
        SnapshotItem dt = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dtKey),
            "Text",
            new { key = dtKey, name = "Text" },
            "Text");
        SnapshotItem element = Item(
            SnapshotItemKind.ElementType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, elementKey),
            "Hero",
            new
            {
                key = elementKey,
                alias = "hero",
                compositions = new[] { new { key = compKey, alias = "blockSeo" } },
                propertyGroups = new[]
                {
                    new { alias = "main", properties = new[] { new { alias = "title", dataTypeKey = dtKey } } },
                },
                orphanProperties = Array.Empty<object>(),
            },
            "hero");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([element, comp, dt]));
        Assert.Contains(analysis.Edges, e => e.Type == DependencyType.Composition && e.Resolution == DependencyResolution.Resolved);
        Assert.Contains(analysis.Edges, e => e.Type == DependencyType.DataType && e.Resolution == DependencyResolution.Resolved);
    }

    [Fact]
    public void MissingDependency_StrongIdentityAbsent()
    {
        Guid articleKey = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0001");
        Guid missingDt = Guid.Parse("cccccccc-cccc-4ccc-8ccc-cccccccc0002");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "Article",
            new
            {
                key = articleKey,
                alias = "article",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = new[]
                {
                    new { alias = "content", properties = new[] { new { alias = "body", dataTypeKey = missingDt } } },
                },
                orphanProperties = Array.Empty<object>(),
            },
            "article");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([article]));
        DependencyEdge edge = Assert.Single(analysis.Edges, e => e.Type == DependencyType.DataType);
        Assert.Equal(DependencyResolution.Missing, edge.Resolution);
        Assert.Contains(missingDt.ToString("D"), edge.ToStableKey, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LogicalIdentity_ResolvedAcrossAlias()
    {
        Guid articleKey = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0001");
        Guid templateKey = Guid.Parse("dddddddd-dddd-4ddd-8ddd-dddddddd0002");
        SnapshotItem template = Item(
            SnapshotItemKind.Template,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Template, templateKey),
            "Article",
            new { key = templateKey, alias = "articleTemplate" },
            "articleTemplate");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "Article",
            new
            {
                key = articleKey,
                alias = "article",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                defaultTemplateAlias = "articleTemplate",
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            "article");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([article, template]));
        DependencyEdge edge = Assert.Single(analysis.Edges, e => e.Type == DependencyType.Template);
        Assert.Equal(DependencyResolution.Resolved, edge.Resolution);
        Assert.Equal(MatchConfidence.Logical, edge.Confidence);
    }

    [Fact]
    public void AmbiguousLogicalAlias_IsAmbiguous()
    {
        Guid articleKey = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0001");
        Guid t1 = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0002");
        Guid t2 = Guid.Parse("eeeeeeee-eeee-4eee-8eee-eeeeeeee0003");
        SnapshotItem template1 = Item(SnapshotItemKind.Template, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Template, t1), "T1", new { key = t1, alias = "shared" }, "shared");
        SnapshotItem template2 = Item(SnapshotItemKind.Template, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Template, t2), "T2", new { key = t2, alias = "shared" }, "shared");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "Article",
            new
            {
                key = articleKey,
                alias = "article",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                defaultTemplateAlias = "shared",
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            "article");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([article, template1, template2]));
        Assert.Contains(analysis.Edges, e => e.Resolution == DependencyResolution.Ambiguous);
        Assert.Contains(analysis.AmbiguousDependencies, e => e.Resolution == DependencyResolution.Ambiguous);
    }

    [Fact]
    public void ForwardReverseAndTransitive()
    {
        // A → B → C
        Guid a = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000001");
        Guid b = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000002");
        Guid c = Guid.Parse("ffffffff-ffff-4fff-8fff-ffff00000003");
        SnapshotItem nodeC = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, c),
            "C",
            new { key = c, name = "C" },
            "C");
        SnapshotItem nodeB = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, b),
            "B",
            new
            {
                key = b,
                alias = "b",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = new[] { new { alias = "g", properties = new[] { new { alias = "p", dataTypeKey = c } } } },
                orphanProperties = Array.Empty<object>(),
            },
            "b");
        SnapshotItem nodeA = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, a),
            "A",
            new
            {
                key = a,
                alias = "a",
                compositions = new[] { new { key = b, alias = "b" } },
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            "a");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([nodeA, nodeB, nodeC]));
        var graph = new DependencyGraph(analysis.Nodes, analysis.Edges);
        DependencyTraversal.TraversalResult forward = DependencyTraversal.Forward(graph, nodeA.StableKey);
        Assert.Contains(nodeB.StableKey, forward.Direct);
        Assert.Contains(nodeB.StableKey, forward.Transitive);
        Assert.Contains(nodeC.StableKey, forward.Transitive);

        DependencyTraversal.TraversalResult reverse = DependencyTraversal.Reverse(graph, nodeC.StableKey);
        Assert.Contains(nodeB.StableKey, reverse.Direct);
        Assert.Contains(nodeA.StableKey, reverse.Transitive);
    }

    [Fact]
    public void CycleDetection_SimpleAndMultiNode()
    {
        // Build synthetic edges via graph directly
        var nodes = new[]
        {
            new DependencyNode(SnapshotItemKind.DocumentType, "a", "a", "A", "fa"),
            new DependencyNode(SnapshotItemKind.DocumentType, "b", "b", "B", "fb"),
            new DependencyNode(SnapshotItemKind.DocumentType, "c", "c", "C", "fc"),
        };
        var edges = new[]
        {
            Edge("a", "b"),
            Edge("b", "c"),
            Edge("c", "a"),
        };
        var graph = new DependencyGraph(nodes, edges);
        IReadOnlyList<DependencyCycle> cycles = DependencyCycleDetector.Detect(graph);
        Assert.NotEmpty(cycles);
        Assert.Contains(cycles, c => c.Path.Count >= 2);

        var self = new DependencyGraph(
            [new DependencyNode(SnapshotItemKind.DocumentType, "x", "x", "X", "fx")],
            [Edge("x", "x")]);
        Assert.Contains(DependencyCycleDetector.Detect(self), c => c.Path.Count == 1 && c.Path[0] == "x");
    }

    [Fact]
    public void TopologicalOrder_DependenciesFirst()
    {
        var nodes = new[]
        {
            new DependencyNode(SnapshotItemKind.DocumentType, "a", "a", "A", "fa"),
            new DependencyNode(SnapshotItemKind.DocumentType, "b", "b", "B", "fb"),
            new DependencyNode(SnapshotItemKind.DataType, "c", "c", "C", "fc"),
        };
        // A→B→C means A depends on B depends on C → order C, B, A
        var graph = new DependencyGraph(nodes, [Edge("a", "b"), Edge("b", "c")]);
        DependencyOrder order = DependencyTopologicalSorter.Sort(graph, Array.Empty<DependencyCycle>());
        Assert.True(order.IsComplete);
        Assert.Equal(["c", "b", "a"], order.OrderedStableKeys);
    }

    [Fact]
    public void DeterministicFingerprint_IgnoresInputOrder()
    {
        Guid articleKey = Guid.Parse("11111111-1111-4111-8111-111111110001");
        Guid dtKey = Guid.Parse("11111111-1111-4111-8111-111111110002");
        SnapshotItem dt = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dtKey),
            "DT",
            new { key = dtKey, name = "DT" },
            "DT");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "Article",
            new
            {
                key = articleKey,
                alias = "article",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = new[] { new { alias = "g", properties = new[] { new { alias = "p", dataTypeKey = dtKey } } } },
                orphanProperties = Array.Empty<object>(),
            },
            "article");

        DependencyAnalysis a = _engine.AnalyzeSnapshot(Snap([article, dt]));
        DependencyAnalysis b = _engine.AnalyzeSnapshot(Snap([dt, article]));
        Assert.Equal(a.GraphFingerprint, b.GraphFingerprint);
    }

    [Fact]
    public void Comparison_AddedItem_ReportsMissingDependencies()
    {
        Guid articleKey = Guid.Parse("22222222-2222-4222-8222-222222220001");
        Guid seoKey = Guid.Parse("22222222-2222-4222-8222-222222220002");
        SnapshotItem seo = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, seoKey),
            "ENV05 SEO",
            new { key = seoKey, alias = "env05Seo", compositions = Array.Empty<object>(), propertyGroups = Array.Empty<object>(), orphanProperties = Array.Empty<object>(), allowedTemplates = Array.Empty<object>() },
            "env05Seo");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "ENV05 Article",
            new
            {
                key = articleKey,
                alias = "env05Article",
                compositions = new[] { new { key = seoKey, alias = "env05Seo" } },
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = Array.Empty<object>(),
                orphanProperties = Array.Empty<object>(),
            },
            "env05Article");

        EnvironmentSnapshot source = Snap([article, seo], Guid.Parse("22222222-2222-4222-8222-222222220010"));
        EnvironmentSnapshot target = Snap([article], Guid.Parse("22222222-2222-4222-8222-222222220011"));
        // Target article without SEO composition item and without SEO type
        target = Snap(
            [
                Item(
                    SnapshotItemKind.DocumentType,
                    article.StableKey,
                    "ENV05 Article",
                    new
                    {
                        key = articleKey,
                        alias = "env05Article",
                        compositions = Array.Empty<object>(),
                        allowedTemplates = Array.Empty<object>(),
                        propertyGroups = Array.Empty<object>(),
                        orphanProperties = Array.Empty<object>(),
                    },
                    "env05Article"),
            ],
            Guid.Parse("22222222-2222-4222-8222-222222220011"));

        EnvironmentComparison comparison = new SnapshotComparisonEngine().Compare(source, target);
        DependencyAnalysis analysis = _engine.AnalyzeComparison(source, target, comparison);
        Assert.Contains(analysis.MissingDependencies, m =>
            m.RequiredByStableKey == article.StableKey &&
            m.Type == DependencyType.Composition &&
            (m.MissingLogicalIdentity == "env05Seo" || m.MissingStableKey.Contains(seoKey.ToString("D"), StringComparison.OrdinalIgnoreCase) || m.MissingDisplayName == "ENV05 SEO"));
    }

    [Fact]
    public void DictionaryParent_And_LanguageFallback_And_DomainLanguage()
    {
        Guid parentKey = Guid.Parse("33333333-3333-4333-8333-333333330001");
        Guid childKey = Guid.Parse("33333333-3333-4333-8333-333333330002");
        Guid langKey = Guid.Parse("33333333-3333-4333-8333-333333330003");
        Guid fallbackKey = Guid.Parse("33333333-3333-4333-8333-333333330004");
        Guid domainKey = Guid.Parse("33333333-3333-4333-8333-333333330005");

        string parentId = SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DictionaryItem, parentKey);
        SnapshotItem parent = Item(SnapshotItemKind.DictionaryItem, parentId, "root", new { key = parentKey, itemKey = "root" }, "root");
        SnapshotItem child = new(
            SnapshotItemKind.DictionaryItem,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DictionaryItem, childKey),
            "child",
            SnapshotFingerprint.ComputeItemFingerprint(SnapshotSchemaVersion.CurrentLabel, SnapshotItemKind.DictionaryItem, SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DictionaryItem, childKey), SnapshotCanonicalizer.Canonicalize(new { key = childKey, itemKey = "child" })),
            parentIdentity: parentId,
            canonicalData: SnapshotCanonicalizer.Canonicalize(new { key = childKey, itemKey = "child" }),
            logicalAlias: "child");
        SnapshotItem fallback = Item(
            SnapshotItemKind.Language,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Language, fallbackKey),
            "en",
            new { key = fallbackKey, isoCode = "en" },
            "en");
        SnapshotItem lang = Item(
            SnapshotItemKind.Language,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Language, langKey),
            "da",
            new { key = langKey, isoCode = "da", fallbackIsoCode = "en" },
            "da");
        SnapshotItem domain = Item(
            SnapshotItemKind.Domain,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.Domain, domainKey),
            "example.com",
            new { key = domainKey, domainName = "example.com", languageIsoCode = "da" },
            "example.com");

        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap([parent, child, lang, fallback, domain]));
        Assert.Contains(analysis.Edges, e => e.FromStableKey == child.StableKey && e.Type == DependencyType.Parent && e.Resolution == DependencyResolution.Resolved);
        Assert.Contains(analysis.Edges, e => e.FromStableKey == lang.StableKey && e.Type == DependencyType.Language && e.Resolution == DependencyResolution.Resolved);
        Assert.Contains(analysis.Edges, e => e.FromStableKey == domain.StableKey && e.Type == DependencyType.Language && e.Resolution == DependencyResolution.Resolved);
    }

    [Fact]
    public void DataTypeExtractor_DoesNotInventJsonGuidDependencies()
    {
        var extractor = new DataTypeDependencyExtractor();
        SnapshotItem dt = Item(
            SnapshotItemKind.DataType,
            "datatype:1",
            "Picker",
            new { key = Guid.Parse("44444444-4444-4444-8444-444444440001"), configuration = new { someGuid = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001" } },
            "Picker");
        Assert.Empty(extractor.Extract(dt));
    }

    [Fact]
    public void Performance_ConstructGraph_1000Nodes()
    {
        var items = new List<SnapshotItem>();
        for (int i = 0; i < 1000; i++)
        {
            Guid key = Guid.Parse($"55555555-5555-4555-8555-{i:D12}");
            items.Add(Item(
                SnapshotItemKind.DataType,
                SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, key),
                $"DT{i}",
                new { key, name = $"DT{i}" },
                $"DT{i}"));
        }

        // Chain of 100 doc types each depending on a datatype
        for (int i = 0; i < 100; i++)
        {
            Guid key = Guid.Parse($"66666666-6666-4666-8666-{i:D12}");
            Guid dtKey = Guid.Parse($"55555555-5555-4555-8555-{i:D12}");
            items.Add(Item(
                SnapshotItemKind.DocumentType,
                SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, key),
                $"Doc{i}",
                new
                {
                    key,
                    alias = $"doc{i}",
                    compositions = Array.Empty<object>(),
                    allowedTemplates = Array.Empty<object>(),
                    propertyGroups = new[] { new { alias = "g", properties = new[] { new { alias = "p", dataTypeKey = dtKey } } } },
                    orphanProperties = Array.Empty<object>(),
                },
                $"doc{i}"));
        }

        Stopwatch sw = Stopwatch.StartNew();
        DependencyAnalysis analysis = _engine.AnalyzeSnapshot(Snap(items));
        sw.Stop();
        Assert.True(analysis.Nodes.Count >= 1100);
        Assert.True(sw.ElapsedMilliseconds < 5000, $"Graph construction took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public void SchemaVersion_IsOne()
    {
        Assert.Equal(1, DependencyGraphSchemaVersion.Current);
        Assert.Equal("1", DependencyGraphSchemaVersion.CurrentLabel);
    }

    [Fact]
    public void EmptyExtractorEnumerable_FallsBackToDefaults()
    {
        var engine = new DependencyAnalysisEngine(Array.Empty<IDependencyExtractor>());
        Guid articleKey = Guid.Parse("77777777-7777-4777-8777-777777770001");
        Guid dtKey = Guid.Parse("77777777-7777-4777-8777-777777770002");
        SnapshotItem dt = Item(
            SnapshotItemKind.DataType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DataType, dtKey),
            "DT",
            new { key = dtKey, name = "DT" },
            "DT");
        SnapshotItem article = Item(
            SnapshotItemKind.DocumentType,
            SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, articleKey),
            "Article",
            new
            {
                key = articleKey,
                alias = "article",
                compositions = Array.Empty<object>(),
                allowedTemplates = Array.Empty<object>(),
                propertyGroups = new[] { new { alias = "g", properties = new[] { new { alias = "p", dataTypeKey = dtKey } } } },
                orphanProperties = Array.Empty<object>(),
            },
            "article");

        DependencyAnalysis analysis = engine.AnalyzeSnapshot(Snap([article, dt]));
        Assert.NotEmpty(analysis.Edges);
    }

    private static DependencyEdge Edge(string from, string to) =>
        new(from, to, DependencyType.Composition, DependencyRequirement.Required, DependencyResolution.Resolved, MatchConfidence.Strong, "test");

    private static EnvironmentSnapshot Snap(IEnumerable<SnapshotItem> items, Guid? environmentId = null) =>
        new(
            Guid.NewGuid(),
            environmentId ?? Guid.Parse("99999999-9999-4999-8999-999999999999"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            items);

    private static SnapshotItem Item(
        SnapshotItemKind kind,
        string stableKey,
        string name,
        object payload,
        string? logicalAlias = null) =>
        SnapshotItemFactory.CreateWithIdentity(kind, stableKey, name, payload, logicalAlias);
}
