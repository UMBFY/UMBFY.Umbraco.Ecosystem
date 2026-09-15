using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;
using UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies.References;

public sealed class ReferenceResolverTrustTests
{
    private static readonly Guid SourceKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ContentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid MediaA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid Missing = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    private static DependencyEngine CreateEngine(
        IReferenceTargetCatalog catalog,
        params IContentGuardReferenceProvider[] extraProviders)
    {
        var scanners = new IContentDependencyScanner[]
        {
            new ContentPickerScanner(),
            new MultiNodeTreePickerScanner(),
            new MultiUrlPickerScanner(),
            new MediaPickerScanner(),
            new BlockListScanner(),
            new BlockGridScanner(),
            new RichTextScanner(),
        };

        var providers = new List<IContentGuardReferenceProvider>
        {
            new BuiltInScannerReferenceProvider(scanners),
            new GenericJsonReferenceProvider(),
            new GenericStringReferenceProvider(),
        };
        providers.AddRange(extraProviders);

        var registry = new ContentGuardReferenceProviderRegistry(
            providers,
            NullLogger<ContentGuardReferenceProviderRegistry>.Instance);
        var resolver = new ContentGuardReferenceResolver(catalog);
        var pipeline = new ContentGuardReferencePipeline(registry, resolver);

        return new DependencyEngine(
            scanners,
            new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance,
            referencePipeline: pipeline);
    }

    private static DependencyScanRequest Request(string alias, string editor, object? value) =>
        new(SourceKey, [new DependencyScanProperty(alias, editor, [new DependencyScanValue(null, value)])]);

    [Fact]
    public void Generic_ContentKey_ExistingContent_CreatesContentEdge()
    {
        var catalog = new FakeCatalog(content: [ContentA], media: []);
        var json = "{\"hero\":{\"contentKey\":\"" + ContentA + "\"}}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(ContentA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
    }

    [Fact]
    public void Generic_MediaKey_ExistingMedia_CreatesMediaEdge()
    {
        var catalog = new FakeCatalog(content: [], media: [MediaA]);
        var json = "{\"asset\":{\"mediaKey\":\"" + MediaA + "\"}}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(MediaA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
    }

    [Fact]
    public void Generic_ContentKey_ExistingMediaOnly_DoesNotCreateContentEdge()
    {
        // Same GUID exists as Media, not Content — must not invent a Content edge.
        var catalog = new FakeCatalog(content: [], media: [ContentA]);
        var json = "{\"hero\":{\"contentKey\":\"" + ContentA + "\"}}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));
        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void Generic_MediaKey_ExistingContentOnly_DoesNotCreateMediaEdge()
    {
        var catalog = new FakeCatalog(content: [MediaA], media: []);
        var json = "{\"asset\":{\"mediaKey\":\"" + MediaA + "\"}}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));
        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void Generic_ContentKey_Nonexistent_DoesNotCreateEdge()
    {
        var catalog = new FakeCatalog(content: [], media: []);
        var json = "{\"hero\":{\"contentKey\":\"" + Missing + "\"}}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));
        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void Authoritative_DocumentUdi_MissingTarget_RetainsBrokenReference()
    {
        var catalog = new FakeCatalog(content: [], media: []);
        var udi = $"umb://document/{Missing:N}";
        var json = "{\"page\":\"" + udi + "\"}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(Missing, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
    }

    [Fact]
    public void Authoritative_MediaUdi_MissingTarget_RetainsBrokenReference()
    {
        var catalog = new FakeCatalog(content: [], media: []);
        var udi = $"umb://media/{Missing:N}";
        var json = "{\"image\":\"" + udi + "\"}";
        var result = CreateEngine(catalog).Analyze(Request("widget", "Tests.CustomEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(Missing, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
    }

    [Fact]
    public void CustomProvider_KnownTargetKey_StillWorks_WithoutCatalogHit()
    {
        var catalog = new FakeCatalog(content: [], media: []);
        var provider = new ProductPickerReferenceProvider(ContentA);
        var json = "{\"product\":{\"landingPageRef\":\"ABC123\"}}";
        var result = CreateEngine(catalog, provider).Analyze(Request("picker", "Tests.ProductPicker", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(ContentA, dep.Target.Key);
        Assert.Equal(provider.Alias, dep.ScannerAlias);
    }

    [Fact]
    public void FallbackPipeline_PopulatesActiveDiagnostics()
    {
        var catalog = new FakeCatalog(content: [ContentA], media: []);
        var scanners = Array.Empty<IContentDependencyScanner>();
        var providers = new IContentGuardReferenceProvider[]
        {
            new GenericJsonReferenceProvider(),
        };
        var registry = new ContentGuardReferenceProviderRegistry(
            providers,
            NullLogger<ContentGuardReferenceProviderRegistry>.Instance);
        var resolver = new ContentGuardReferenceResolver(catalog);
        var pipeline = new ContentGuardReferencePipeline(registry, resolver);

        var context = new PropertyScanContext(
            SourceKey,
            "widget",
            "Tests.CustomEditor",
            "{\"hero\":{\"contentKey\":\"" + ContentA + "\"}}",
            null,
            null,
            DependencyPath.Empty.Append("widget"));

        var deps = pipeline.ExtractFallback(context);
        Assert.Single(deps);

        var diagnostics = pipeline.LastDiagnostics;
        Assert.NotNull(diagnostics);
        Assert.Equal("Tests.CustomEditor", diagnostics!.PropertyEditorAlias);
        Assert.Equal("UMBFY.ContentGuard.GenericJson", diagnostics.ProviderUsed);
        Assert.Equal(ReferenceProviderHandling.Supplemental, diagnostics.HandlingMode);
        Assert.True(diagnostics.CandidatesFound >= 1);
        Assert.Equal(1, diagnostics.CandidatesResolved);
        Assert.Equal(0, diagnostics.CandidatesRejected);
    }

    private sealed class FakeCatalog : IReferenceTargetCatalog
    {
        private readonly HashSet<Guid> _content;
        private readonly HashSet<Guid> _media;

        public FakeCatalog(IEnumerable<Guid> content, IEnumerable<Guid> media)
        {
            _content = content.ToHashSet();
            _media = media.ToHashSet();
        }

        public bool ContentExists(Guid key) => _content.Contains(key);
        public bool MediaExists(Guid key) => _media.Contains(key);
    }

    private sealed class ProductPickerReferenceProvider : IContentGuardReferenceProvider
    {
        private readonly Guid _target;

        public ProductPickerReferenceProvider(Guid target) => _target = target;

        public int Priority => ContentGuardReferencePriorities.Custom;
        public string Alias => "Tests.ProductPicker";

        public bool CanHandle(PropertyReferenceContext context) =>
            context.PropertyEditorAlias == "Tests.ProductPicker";

        public ReferenceProviderResult Extract(PropertyReferenceContext context) =>
            ReferenceProviderResult.Complete([
                new ReferenceCandidate(
                    _target.ToString(),
                    ReferenceIdentityKind.Guid,
                    ReferenceTargetHint.Content,
                    "$.product.landingPageRef",
                    ReferenceConfidence.Authoritative,
                    Alias,
                    KnownTargetKey: _target,
                    KnownTargetKind: ReferenceTargetHint.Content),
            ]);
    }
}
