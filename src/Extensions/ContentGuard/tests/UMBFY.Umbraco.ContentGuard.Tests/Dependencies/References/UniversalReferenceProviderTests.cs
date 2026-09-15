using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.References;
using UMBFY.Umbraco.ContentGuard.Dependencies.References.Providers;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Dependencies.References;

public sealed class UniversalReferenceProviderTests
{
    private static readonly Guid SourceKey = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ContentA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid ContentB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MediaA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static DependencyEngine CreateEngine(params IContentGuardReferenceProvider[] extraProviders)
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
        // Verifying catalog: generic GUID heuristics require live kind checks.
        var catalog = new HashSetCatalog(
            content: [ContentA, ContentB],
            media: [MediaA]);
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
    public void UnknownEditor_ContentKey_CreatesContentDependency()
    {
        var json = "{\"hero\":{\"contentKey\":\"" + ContentA + "\"}}";
        var result = CreateEngine().Analyze(Request("widget", "Tests.CustomReferenceEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(ContentA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
    }

    [Fact]
    public void UnknownEditor_MediaKey_CreatesMediaDependency()
    {
        var json = "{\"asset\":{\"mediaKey\":\"" + MediaA + "\"}}";
        var result = CreateEngine().Analyze(Request("widget", "Tests.CustomReferenceEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(MediaA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
    }

    [Fact]
    public void UnknownEditor_DocumentUdi_CreatesContentDependency()
    {
        var udi = $"umb://document/{ContentA:N}";
        var json = "{\"page\":\"" + udi + "\"}";
        var result = CreateEngine().Analyze(Request("widget", "Tests.CustomReferenceEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(ContentA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Content, dep.Target.Kind);
    }

    [Fact]
    public void UnknownEditor_MediaUdi_CreatesMediaDependency()
    {
        var udi = $"umb://media/{MediaA:N}";
        var json = "{\"image\":\"" + udi + "\"}";
        var result = CreateEngine().Analyze(Request("widget", "Tests.CustomReferenceEditor", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(MediaA, dep.Target.Key);
        Assert.Equal(DependencyTargetKind.Media, dep.Target.Kind);
    }

    [Fact]
    public void NestedCustomJson_DiscoversContentKey()
    {
        var json =
            "{\"sections\":[{\"items\":[{\"target\":{\"contentKey\":\"" + ContentA + "\"}}]}]}";

        var result = CreateEngine().Analyze(Request("layout", "Tests.NestedCustomEditor", json));
        Assert.Equal(ContentA, Assert.Single(result.Dependencies).Target.Key);
    }

    [Theory]
    [InlineData("transactionId")]
    [InlineData("correlationId")]
    [InlineData("requestId")]
    public void BusinessGuidFields_DoNotCreateDependencies(string field)
    {
        var json = "{\"" + field + "\":\"" + ContentA + "\"}";
        var result = CreateEngine().Analyze(Request("meta", "Tests.CustomReferenceEditor", json));
        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void RandomGuidProperty_DoesNotCreateDependency()
    {
        var json = "{\"anything\":\"" + ContentA + "\"}";
        var result = CreateEngine().Analyze(Request("meta", "Tests.CustomReferenceEditor", json));
        Assert.Empty(result.Dependencies);
    }

    [Fact]
    public void CustomCompleteProvider_Wins_AndSuppressesGenericDuplicates()
    {
        var provider = new ProductPickerReferenceProvider(ContentB);
        var json = "{\"product\":{\"landingPageRef\":\"ABC123\"}}";
        var result = CreateEngine(provider).Analyze(Request("picker", "Tests.ProductPicker", json));

        var dep = Assert.Single(result.Dependencies);
        Assert.Equal(ContentB, dep.Target.Key);
        Assert.Equal(provider.Alias, dep.ScannerAlias);
    }

    [Fact]
    public void BuiltInContentPicker_StillWorks_WithPipelineEnabled()
    {
        var result = CreateEngine().Analyze(Request(
            "linkedPage",
            Constants.PropertyEditors.Aliases.ContentPicker,
            ContentA.ToString()));

        Assert.Equal(ContentA, Assert.Single(result.Dependencies).Target.Key);
    }

    [Fact]
    public void MultiUrlPicker_NullUnique_StillSafe_WithPipelineEnabled()
    {
        var json =
            "[{\"unique\":\"" + ContentA + "\"},{\"unique\":null},{\"unique\":\"" + ContentB + "\"}]";

        var result = CreateEngine().Analyze(Request(
            "links",
            Constants.PropertyEditors.Aliases.MultiUrlPicker,
            json));

        Assert.Equal(2, result.Dependencies.Length);
        Assert.Contains(result.Dependencies, d => d.Target.Key == ContentA);
        Assert.Contains(result.Dependencies, d => d.Target.Key == ContentB);
    }

    private sealed class HashSetCatalog : IReferenceTargetCatalog
    {
        private readonly HashSet<Guid> _content;
        private readonly HashSet<Guid> _media;

        public HashSetCatalog(IEnumerable<Guid> content, IEnumerable<Guid> media)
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
