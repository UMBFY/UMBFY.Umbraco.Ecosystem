using System.Text.Json;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies;

public sealed class DependencyEngineTests
{
    private static readonly Guid SourceKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid TargetA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TargetB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MediaTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static DependencyEngine CreateEngine(
        FakeContentTypeService? contentTypeService = null,
        TraversalLimits? limits = null,
        params IContentDependencyScanner[] extraScanners)
    {
        var scanners = new List<IContentDependencyScanner>
        {
            new ContentPickerScanner(),
            new MultiNodeTreePickerScanner(),
            new MediaPickerScanner(),
            new BlockListScanner(),
            new BlockGridScanner(),
            new RichTextScanner(),
        };
        scanners.AddRange(extraScanners);

        return new DependencyEngine(
            scanners,
            contentTypeService ?? new FakeContentTypeService(),
            NullLogger<DependencyEngine>.Instance,
            limits);
    }

    [Fact]
    public void NoDependencyProperties_ReturnsEmptyResult()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("title", "Umbraco.TextBox", "Hello World");

        var result = engine.AnalyzeContent(content);

        Assert.Empty(result.Dependencies);
        Assert.False(result.Truncated);
        Assert.Equal(SourceKey, result.ContentKey);
    }

    [Fact]
    public void ContentPicker_ReturnsOneDependency()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("linkedPage", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString());

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        var dep = result.Dependencies[0];
        Assert.Equal(TargetA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
        Assert.Equal(DependencyType.ContentReference, dep.Type);
        Assert.Equal("linkedPage", dep.Source.PropertyAlias);
        Assert.Contains("linkedPage", dep.Path.ToString());
    }

    [Fact]
    public void MultiNodeTreePicker_ReturnsMultipleDependencies()
    {
        var engine = CreateEngine();
        var value = $"{TargetA},{TargetB}";
        var content = new FakeContent(SourceKey)
            .WithProperty("related", Constants.PropertyEditors.Aliases.MultiNodeTreePicker, value);

        var result = engine.AnalyzeContent(content);

        Assert.Equal(2, result.Dependencies.Count);
        Assert.Contains(result.Dependencies, d => d.Target.Key == TargetA);
        Assert.Contains(result.Dependencies, d => d.Target.Key == TargetB);
    }

    [Fact]
    public void MediaPicker_ReturnsMediaDependency()
    {
        var engine = CreateEngine();
        var json = JsonSerializer.Serialize(new[] { new { mediaKey = MediaTarget.ToString() } });
        var content = new FakeContent(SourceKey)
            .WithProperty("heroImage", Constants.PropertyEditors.Aliases.MediaPicker3, json);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        var dep = result.Dependencies[0];
        Assert.Equal(MediaTarget, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
        Assert.Equal(DependencyType.MediaReference, dep.Type);
    }

    [Fact]
    public void NestedBlockList_DiscoversDependency()
    {
        var cts = new FakeContentTypeService()
            .WithElementType("heroBlock", ("cta", Constants.PropertyEditors.Aliases.ContentPicker));

        var blockJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "heroBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["cta"] = TargetA.ToString(),
                }
            }
        });

        var engine = CreateEngine(cts);
        var content = new FakeContent(SourceKey)
            .WithProperty("blocks", Constants.PropertyEditors.Aliases.BlockList, blockJson);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Equal(TargetA, result.Dependencies[0].Target.Key);
        Assert.Contains("heroBlock", result.Dependencies[0].Path.ToString());
    }

    [Fact]
    public void DeeperNestedBlock_PreservesPath()
    {
        var cts = new FakeContentTypeService()
            .WithElementType("outerBlock", ("inner", Constants.PropertyEditors.Aliases.BlockList))
            .WithElementType("innerBlock", ("link", Constants.PropertyEditors.Aliases.ContentPicker));

        var innerBlockJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "innerBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetB.ToString(),
                }
            }
        });

        var outerBlockJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "outerBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["inner"] = innerBlockJson,
                }
            }
        });

        var engine = CreateEngine(cts);
        var content = new FakeContent(SourceKey)
            .WithProperty("blocks", Constants.PropertyEditors.Aliases.BlockList, outerBlockJson);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        var path = result.Dependencies[0].Path.ToString();
        Assert.Contains("outerBlock", path);
        Assert.Contains("innerBlock", path);
        Assert.Contains("link", path);
    }

    [Fact]
    public void SameTargetDifferentPaths_RetainsBothDependencies()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("heroCta", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString())
            .WithProperty("footerCta", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString());

        var result = engine.AnalyzeContent(content);

        Assert.Equal(2, result.Dependencies.Count);
        Assert.All(result.Dependencies, d => Assert.Equal(TargetA, d.Target.Key));
        var paths = result.Dependencies.Select(d => d.Path.ToString()).ToList();
        Assert.Contains("heroCta", paths[0]);
        Assert.Contains("footerCta", paths[1]);
    }

    [Fact]
    public void ExactDuplicateReference_IsDeduplicated()
    {
        var cts = new FakeContentTypeService()
            .WithElementType("dupBlock", ("link", Constants.PropertyEditors.Aliases.ContentPicker));

        var blockJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "dupBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetA.ToString(),
                },
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "dupBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetA.ToString(),
                }
            }
        });

        var engine = CreateEngine(cts);
        var content = new FakeContent(SourceKey)
            .WithProperty("blocks", Constants.PropertyEditors.Aliases.BlockList, blockJson);

        var result = engine.AnalyzeContent(content);

        Assert.Equal(2, result.Dependencies.Count);
    }

    [Fact]
    public void CultureVariantValues_PreserveCulture()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("cta", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString(),
                culture: "en-US", variesByCulture: true);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Equal("en-US", result.Dependencies[0].Source.Culture);
    }

    [Fact]
    public void InvariantProperty_HasNullCulture()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("cta", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString());

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Null(result.Dependencies[0].Source.Culture);
    }

    [Fact]
    public void DepthLimit_EnforcedAndTruncated()
    {
        var limits = new TraversalLimits { MaxDepth = 1 };

        var cts = new FakeContentTypeService()
            .WithElementType("deepBlock", ("nested", Constants.PropertyEditors.Aliases.BlockList))
            .WithElementType("leafBlock", ("link", Constants.PropertyEditors.Aliases.ContentPicker));

        var leafJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "leafBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetA.ToString(),
                }
            }
        });

        var deepJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "deepBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["nested"] = leafJson,
                }
            }
        });

        var engine = CreateEngine(cts, limits);
        var content = new FakeContent(SourceKey)
            .WithProperty("blocks", Constants.PropertyEditors.Aliases.BlockList, deepJson);

        var result = engine.AnalyzeContent(content);

        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void DependencyCountLimit_Enforced()
    {
        var limits = new TraversalLimits { MaxDependencies = 2 };
        var engine = CreateEngine(limits: limits);

        var value = $"{TargetA},{TargetB},{Guid.NewGuid()}";
        var content = new FakeContent(SourceKey)
            .WithProperty("related", Constants.PropertyEditors.Aliases.MultiNodeTreePicker, value);

        var result = engine.AnalyzeContent(content);

        Assert.Equal(2, result.Dependencies.Count);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void ElementVisitLimit_Enforced()
    {
        var limits = new TraversalLimits { MaxElementsVisited = 1 };
        var cts = new FakeContentTypeService()
            .WithElementType("block1", ("link", Constants.PropertyEditors.Aliases.ContentPicker))
            .WithElementType("block2", ("link", Constants.PropertyEditors.Aliases.ContentPicker));

        var blockJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "block1",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetA.ToString(),
                },
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "block2",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["link"] = TargetB.ToString(),
                }
            }
        });

        var engine = CreateEngine(cts, limits);
        var content = new FakeContent(SourceKey)
            .WithProperty("blocks", Constants.PropertyEditors.Aliases.BlockList, blockJson);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.True(result.Truncated);
    }

    [Fact]
    public void MalformedValue_NoFabricatedDependency()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("cta", Constants.PropertyEditors.Aliases.ContentPicker, "not-a-guid-and-not-a-udi");

        var result = engine.AnalyzeContent(content);

        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void NullValue_NoFabricatedDependency()
    {
        var engine = CreateEngine();
        var content = new FakeContent(SourceKey)
            .WithProperty("cta", Constants.PropertyEditors.Aliases.ContentPicker, null);

        var result = engine.AnalyzeContent(content);

        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void ScannerFailure_ProducesDiagnosticAndContinues()
    {
        var failingScanner = new FailingScanner();
        var engine = CreateEngine(extraScanners: failingScanner);

        var content = new FakeContent(SourceKey)
            .WithProperty("cta", "Custom.Failing.Editor", "some-value")
            .WithProperty("link", Constants.PropertyEditors.Aliases.ContentPicker, TargetA.ToString());

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Single(result.Diagnostics);
        Assert.Equal(DiagnosticSeverity.Error, result.Diagnostics[0].Severity);
    }

    [Fact]
    public void CustomScanner_CanBeRegisteredWithoutChangingEngine()
    {
        var customScanner = new CustomTestScanner(TargetB);
        var engine = CreateEngine(extraScanners: customScanner);

        var content = new FakeContent(SourceKey)
            .WithProperty("custom", "Custom.Test.Editor", "any-value");

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Equal(TargetB, result.Dependencies[0].Target.Key);
        Assert.Equal("Custom.Test", result.Dependencies[0].ScannerAlias);
    }

    [Fact]
    public void BlockGrid_DiscoversDependency()
    {
        var cts = new FakeContentTypeService()
            .WithElementType("gridBlock", ("image", Constants.PropertyEditors.Aliases.MediaPicker3));

        var mediaJson = JsonSerializer.Serialize(new[] { new { mediaKey = MediaTarget.ToString() } });
        var gridJson = JsonSerializer.Serialize(new
        {
            contentData = new[]
            {
                new Dictionary<string, object>
                {
                    ["contentTypeAlias"] = "gridBlock",
                    ["key"] = Guid.NewGuid().ToString(),
                    ["image"] = mediaJson,
                }
            }
        });

        var engine = CreateEngine(cts);
        var content = new FakeContent(SourceKey)
            .WithProperty("grid", Constants.PropertyEditors.Aliases.BlockGrid, gridJson);

        var result = engine.AnalyzeContent(content);

        Assert.Single(result.Dependencies);
        Assert.Equal(MediaTarget, result.Dependencies[0].Target.Key);
        Assert.Equal(DependencyTargetKind.Media, result.Dependencies[0].Target.Kind);
    }

    private sealed class FailingScanner : IContentDependencyScanner
    {
        public string Alias => "Test.Failing";
        public bool CanScan(string propertyEditorAlias) => propertyEditorAlias == "Custom.Failing.Editor";
        public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context) =>
            throw new InvalidOperationException("Simulated scanner failure");
    }

    private sealed class CustomTestScanner : IContentDependencyScanner
    {
        private readonly Guid _target;
        public CustomTestScanner(Guid target) => _target = target;
        public string Alias => "Custom.Test";
        public bool CanScan(string propertyEditorAlias) => propertyEditorAlias == "Custom.Test.Editor";
        public IReadOnlyList<ContentDependency> Scan(PropertyScanContext context) =>
        [
            new ContentDependency(
                new DependencySource(context.ContentKey, context.PropertyAlias, context.Culture, context.Segment),
                new DependencyTarget(_target, DependencyTargetKind.Content),
                DependencyType.ContentReference,
                context.CurrentPath,
                Alias)
        ];
    }
}
