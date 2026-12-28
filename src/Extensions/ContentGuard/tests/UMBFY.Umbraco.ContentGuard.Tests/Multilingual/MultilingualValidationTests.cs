using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using HealthNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.ContentHealth.ContentHealthService>;
using PublishNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.PublishGuard.PublishGuardService>;
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.Multilingual;

public sealed class DependencyCultureValidatorTests
{
    private static readonly Guid Source = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Target = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private readonly DependencyCultureValidator _sut = new();

    [Fact]
    public void ExactPublishedCulture_IsValid()
    {
        var result = _sut.Validate(
            Edge("en-US"),
            VariantMeta(published: ["en-US"], available: ["en-US", "ar-SA"]),
            EmptyFallback(),
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.ValidExact, result.State);
        Assert.Null(result.FindingCode);
        Assert.Equal("en-US", result.EffectiveCulture);
    }

    [Fact]
    public void MissingTargetCulture_IsFinding()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            VariantMeta(published: ["en-US"], available: ["en-US"]),
            EmptyFallback(),
            respectLanguageFallback: false);
        Assert.Equal(CultureDependencyState.TargetCultureMissing, result.State);
        Assert.Equal(ContentGuardFindingCode.TargetCultureMissing, result.FindingCode);
    }

    [Fact]
    public void UnpublishedTargetCulture_IsFinding()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            VariantMeta(published: ["en-US"], available: ["en-US", "ar-SA"]),
            EmptyFallback(),
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.TargetCultureUnpublished, result.State);
        Assert.Equal(ContentGuardFindingCode.TargetCultureUnpublished, result.FindingCode);
    }

    [Fact]
    public void InvariantTarget_IsNotApplicable()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            new WhereUsedSourceMetadata(
                Target, WhereUsedSourceKind.Content, "Home", "page",
                WhereUsedSourceState.Published, new Dictionary<string, string>(),
                VariesByCulture: false),
            EmptyFallback(),
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.NotApplicable, result.State);
        Assert.Null(result.FindingCode);
    }

    [Fact]
    public void InvariantEdge_IsNotApplicable()
    {
        var result = _sut.Validate(
            Edge(culture: null),
            VariantMeta(published: ["en-US"], available: ["en-US"]),
            EmptyFallback(),
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.NotApplicable, result.State);
    }

    [Fact]
    public void Segment_IsPreservedOnResult()
    {
        var edge = Edge("en-US", segment: "mobile");
        var result = _sut.Validate(
            edge,
            VariantMeta(published: ["en-US"], available: ["en-US"]),
            EmptyFallback(),
            respectLanguageFallback: true);
        Assert.Equal("mobile", result.EdgeSegment);
    }

    [Fact]
    public void Fallback_ResolvesPublishedCulture()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            VariantMeta(published: ["en-US"], available: ["en-US"]),
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ar-SA"] = "en-US",
                ["en-US"] = null,
            },
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.ValidViaFallback, result.State);
        Assert.Null(result.FindingCode);
        Assert.Equal("en-US", result.EffectiveCulture);
    }

    [Fact]
    public void Fallback_Unpublished_IsUnavailable()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            VariantMeta(published: Array.Empty<string>(), available: ["en-US"]),
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ar-SA"] = "en-US",
            },
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.CultureFallbackUnavailable, result.State);
        Assert.Equal(ContentGuardFindingCode.CultureFallbackUnavailable, result.FindingCode);
    }

    [Fact]
    public void Fallback_Cycle_FailsSafe()
    {
        var result = _sut.Validate(
            Edge("ar-SA"),
            VariantMeta(published: Array.Empty<string>(), available: Array.Empty<string>()),
            new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
            {
                ["ar-SA"] = "en-US",
                ["en-US"] = "ar-SA",
            },
            respectLanguageFallback: true);
        Assert.Equal(CultureDependencyState.CultureFallbackUnavailable, result.State);
    }

    private static IndexedDependencyEdge Edge(string? culture, string? segment = null) =>
        new(
            Source, "related", culture, segment, Target,
            DependencyTargetKind.Content, DependencyType.ContentReference,
            "related", "test", "edge-1", DateTimeOffset.UtcNow);

    private static WhereUsedSourceMetadata VariantMeta(
        IEnumerable<string> published,
        IEnumerable<string> available) =>
        new(
            Target, WhereUsedSourceKind.Content, "Target", "page",
            WhereUsedSourceState.Published, new Dictionary<string, string>(),
            VariesByCulture: true,
            AvailableCultures: available.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase),
            PublishedCultures: published.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase));

    private static IReadOnlyDictionary<string, string?> EmptyFallback() =>
        new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
}

public sealed class MultilingualFindingEvaluatorTests
{
    private static readonly Guid Source = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Target = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void MatchingPublishedCulture_ProducesNoFinding()
    {
        var sut = CreateEvaluator(enabled: true, respectFallback: false);
        var findings = sut.EvaluateOutboundEdges(
            Source,
            [Edge("en-US")],
            Meta(published: ["en-US"], available: ["en-US"]),
            culturesInScope: null);
        Assert.Empty(findings);
    }

    [Fact]
    public void MissingCulture_ProjectsTargetCultureMissing()
    {
        var sut = CreateEvaluator(enabled: true, respectFallback: false);
        var findings = sut.EvaluateOutboundEdges(
            Source,
            [Edge("ar-SA")],
            Meta(published: ["en-US"], available: ["en-US"]),
            culturesInScope: null);
        Assert.Equal(ContentGuardFindingCode.TargetCultureMissing, Assert.Single(findings).Code);
    }

    [Fact]
    public void UnpublishedCulture_ProjectsTargetCultureUnpublished()
    {
        var sut = CreateEvaluator(enabled: true, respectFallback: false);
        var findings = sut.EvaluateOutboundEdges(
            Source,
            [Edge("ar-SA")],
            Meta(published: ["en-US"], available: ["en-US", "ar-SA"]),
            culturesInScope: null);
        Assert.Equal(ContentGuardFindingCode.TargetCultureUnpublished, Assert.Single(findings).Code);
    }

    [Fact]
    public void InvariantProperty_DoesNotCreateCultureFinding()
    {
        var sut = CreateEvaluator(enabled: true, respectFallback: false);
        var findings = sut.EvaluateOutboundEdges(
            Source,
            [Edge(culture: null)],
            Meta(published: ["en-US"], available: ["en-US"]),
            culturesInScope: new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ar-SA" });
        Assert.Empty(findings);
    }

    [Fact]
    public void DisabledMultilingual_SkipsCultureFindings()
    {
        var sut = CreateEvaluator(enabled: false, respectFallback: true);
        var findings = sut.EvaluateOutboundEdges(
            Source,
            [Edge("ar-SA")],
            Meta(published: ["en-US"], available: ["en-US"]),
            culturesInScope: null);
        Assert.Empty(findings);
    }

    [Fact]
    public void Segment_IsPreservedOnFinding()
    {
        var sut = CreateEvaluator(enabled: true, respectFallback: false);
        var edge = Edge("ar-SA", segment: "desktop");
        var finding = Assert.Single(
            sut.EvaluateOutboundEdges(
                Source,
                [edge],
                Meta(published: ["en-US"], available: ["en-US"]),
                culturesInScope: null));
        Assert.Equal("desktop", finding.Segment);
        Assert.Equal("ar-SA", finding.Culture);
    }

    private static DependencyFindingEvaluator CreateEvaluator(bool enabled, bool respectFallback) =>
        new(
            new DependencyCultureValidator(),
            new TestOptionsMonitor(new ContentGuardOptions
            {
                MultilingualValidation = new MultilingualValidationOptions
                {
                    Enabled = enabled,
                    RespectLanguageFallback = respectFallback,
                },
            }));

    private static IndexedDependencyEdge Edge(string? culture, string? segment = null) =>
        new(
            Source, "cta", culture, segment, Target,
            DependencyTargetKind.Content, DependencyType.ContentReference,
            "cta", "test", Guid.NewGuid().ToString("N"), DateTimeOffset.UtcNow);

    private static IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> Meta(
        IEnumerable<string> published,
        IEnumerable<string> available) =>
        new Dictionary<Guid, WhereUsedSourceMetadata>
        {
            [Target] = new(
                Target, WhereUsedSourceKind.Content, "Page", "page",
                WhereUsedSourceState.Published, new Dictionary<string, string>(),
                VariesByCulture: true,
                AvailableCultures: available.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase),
                PublishedCultures: published.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase)),
        };

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}

public sealed class MultilingualPublishGuardTests
{
    private static readonly Guid Source = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Target = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public async Task MultilingualFinding_FeedsPolicy_AndBlocks()
    {
        var store = await SeedIndexAsync(missingCulture: true);
        var sut = CreateService(store, SafeDeletePolicyMode.Block, fallback: EmptyFallbackMap.Instance);
        var result = await sut.EvaluateAsync(Source, ["ar-SA"], FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.Contains(result.VisibleFindings, f => f.Code == ContentGuardFindingCode.TargetCultureMissing);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, ["ar-SA"], FakeUser.Instance));
    }

    [Fact]
    public async Task MatchingCulture_IsSafe()
    {
        var store = await SeedIndexAsync();
        var sut = CreateService(store, SafeDeletePolicyMode.RequireConfirmation, fallback: EmptyFallbackMap.Instance);
        var result = await sut.EvaluateAsync(Source, ["en-US"], FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.True(await sut.CanProceedWithPublishAsync(Source, ["en-US"], FakeUser.Instance));
    }

    [Fact]
    public async Task Confirmation_IsCultureBound()
    {
        var store = await SeedIndexAsync(missingCulture: true);
        var confirmation = new MemorySafeDeleteConfirmationStore(CreateOptions(SafeDeletePolicyMode.RequireConfirmation));
        var sut = CreateService(
            store,
            SafeDeletePolicyMode.RequireConfirmation,
            confirmation,
            EmptyFallbackMap.Instance);

        var ar = await sut.EvaluateAsync(Source, ["ar-SA"], FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.RequiresConfirmation, ar.Decision);
        Assert.False(await sut.TryConfirmAsync(Source, "stale-fingerprint", ar.Context, FakeUser.Instance, ["ar-SA"]));
        Assert.True(await sut.TryConfirmAsync(Source, ar.Fingerprint, ar.Context, FakeUser.Instance, ["ar-SA"]));
        Assert.True(await sut.CanProceedWithPublishAsync(Source, ["ar-SA"], FakeUser.Instance));
        Assert.False(await sut.CanProceedWithPublishAsync(Source, ["ar-SA"], FakeUser.Instance));

        var again = await sut.EvaluateAsync(Source, ["ar-SA"], FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, again.Fingerprint, again.Context, FakeUser.Instance, ["ar-SA"]));
        // Broader culture context must not consume an ar-SA-bound confirmation.
        Assert.False(await sut.CanProceedWithPublishAsync(Source, ["ar-SA", "en-US"], FakeUser.Instance));
    }

    [Fact]
    public async Task CultureStateChange_InvalidatesConfirmation()
    {
        var store = await SeedIndexAsync(missingCulture: true);
        var confirmation = new MemorySafeDeleteConfirmationStore(CreateOptions(SafeDeletePolicyMode.RequireConfirmation));
        var options = CreateOptions(SafeDeletePolicyMode.RequireConfirmation);
        var metadata = new MutableCultureMetadata(["en-US"], ["en-US"]);
        var sut = CreateService(store, options, confirmation, EmptyFallbackMap.Instance, metadata.Resolve);

        var first = await sut.EvaluateAsync(Source, ["ar-SA"], FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Source, first.Fingerprint, first.Context, FakeUser.Instance, ["ar-SA"]));

        // Culture becomes available but remains unpublished — finding code/fingerprint changes.
        metadata.SetCultures(["en-US"], ["en-US", "ar-SA"]);
        Assert.False(await sut.CanProceedWithPublishAsync(Source, ["ar-SA"], FakeUser.Instance));
    }

    [Fact]
    public async Task RestrictedTarget_HidesCultureMetadata_ButStillBlocks()
    {
        var store = await SeedIndexAsync(missingCulture: true);
        var sut = CreateService(
            store,
            SafeDeletePolicyMode.Block,
            fallback: EmptyFallbackMap.Instance,
            auth: new RestrictAllTargetsAuth());
        var result = await sut.EvaluateAsync(Source, ["ar-SA"], FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.True(result.HasRestrictedFindings);
        Assert.Empty(result.VisibleFindings);
    }

    private static async Task<InMemoryDependencyIndexStore> SeedIndexAsync(bool missingCulture = false)
    {
        var store = new InMemoryDependencyIndexStore();
        var culture = missingCulture ? "ar-SA" : "en-US";
        await store.ReplaceSourceEdgesAsync(
            Source,
            [
                new IndexedDependencyEdge(
                    Source, "cta", culture, null, Target,
                    DependencyTargetKind.Content, DependencyType.ContentReference,
                    "cta", "test", "edge-ml", DateTimeOffset.UtcNow),
            ]);
        return store;
    }

    private static PublishGuardService CreateService(
        InMemoryDependencyIndexStore store,
        SafeDeletePolicyMode policy,
        ISafeDeleteConfirmationStore? confirmation = null,
        IDependencyLanguageFallbackMap? fallback = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        IWhereUsedAuthorizationService? auth = null)
    {
        var options = CreateOptions(policy);
        return CreateService(
            store,
            options,
            confirmation ?? new MemorySafeDeleteConfirmationStore(options),
            fallback ?? EmptyFallbackMap.Instance,
            metadata,
            auth);
    }

    private static PublishGuardService CreateService(
        InMemoryDependencyIndexStore store,
        IOptionsMonitor<ContentGuardOptions> options,
        ISafeDeleteConfirmationStore confirmation,
        IDependencyLanguageFallbackMap fallback,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        IWhereUsedAuthorizationService? auth = null)
    {
        var index = new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        var resolve = metadata ?? (keys => VariantMeta(keys, ["en-US"], ["en-US"]));
        return new PublishGuardService(
            index,
            new DependencyTargetStateResolver(new FakeResolver(resolve)),
            new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
            fallback,
            auth ?? new AllowAllAuth(),
            new ContentGuardPolicyEvaluator(),
            confirmation,
            options,
            TestEffectivePolicy.Licensed,
            PublishNullLogger.Instance);
    }

    private static TestOptionsMonitor CreateOptions(SafeDeletePolicyMode policy) =>
        new(new ContentGuardOptions
        {
            Enabled = true,
            PublishGuard = new PublishGuardOptions
            {
                Enabled = true,
                Policy = policy,
                ConfirmationTtlSeconds = 300,
                VisibleTake = 25,
            },
            MultilingualValidation = new MultilingualValidationOptions
            {
                Enabled = true,
                RespectLanguageFallback = true,
            },
        });

    private static Dictionary<Guid, WhereUsedSourceMetadata> VariantMeta(
        IReadOnlyCollection<Guid> keys,
        IEnumerable<string> published,
        IEnumerable<string> available)
    {
        var pub = published.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        var avail = available.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        return keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                WhereUsedSourceKind.Content,
                k == Source ? "Source" : "Target",
                "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string>(),
                VariesByCulture: k == Target,
                AvailableCultures: k == Target ? avail : null,
                PublishedCultures: k == Target ? pub : null));
    }

    private sealed class MutableCultureMetadata
    {
        private IReadOnlySet<string> _published;
        private IReadOnlySet<string> _available;

        public MutableCultureMetadata(IEnumerable<string> published, IEnumerable<string> available)
        {
            _published = published.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
            _available = available.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        }

        public void SetCultures(IEnumerable<string> published, IEnumerable<string> available)
        {
            _published = published.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
            _available = available.ToImmutableHashSet(StringComparer.OrdinalIgnoreCase);
        }

        public IReadOnlyDictionary<Guid, WhereUsedSourceMetadata> Resolve(IReadOnlyCollection<Guid> keys) =>
            VariantMeta(keys, _published, _available);
    }

    private sealed class AllowAllAuth : IWhereUsedAuthorizationService
    {
        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);
    }

    private sealed class RestrictAllTargetsAuth : IWhereUsedAuthorizationService
    {
        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(sourceKey == Source);
    }

    private sealed class EmptyFallbackMap : IDependencyLanguageFallbackMap
    {
        public static EmptyFallbackMap Instance { get; } = new();

        public Task<IReadOnlyDictionary<string, string?>> GetFallbackMapAsync(
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyDictionary<string, string?>>(
                new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase));
    }

    private sealed class FakeResolver(
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> resolve)
        : IWhereUsedSourceResolver
    {
        public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult(resolve(sourceKeys));

        public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
            Guid targetKey, WhereUsedSourceKind expectedKind, CancellationToken cancellationToken = default) =>
            Task.FromResult<(bool, WhereUsedSourceKind?)>((true, expectedKind));
    }

    private sealed class NoOpEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            new(content.Key, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
        public DependencyResult Analyze(DependencyScanRequest request) =>
            new(request.ContentKey, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
    }

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}

public sealed class MultilingualContentHealthTests
{
    private static readonly Guid Source = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Target = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid RestrictedTarget = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [Fact]
    public async Task MultilingualFinding_Appears_AndCultureFilterWorks()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            Source,
            [
                Edge(Source, Target, "ar-SA"),
                Edge(Source, Target, "en-US", edgeKey: "edge-en"),
            ]);

        // Force healthy diagnostics by marking rebuild complete via indexing path used above.
        var index = new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        // Ensure healthy: InMemory store starts healthy after replace? Check diagnostics.
        var sut = CreateHealth(index, MetaPublishedOnlyEn);
        var all = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Contains(all.Items, i => i.FindingCode == ContentGuardFindingCode.TargetCultureMissing);

        var filtered = await sut.QueryAsync(
            ContentHealthQueryOptions.Create(0, 25, culture: "ar-SA"),
            FakeUser.Instance);
        Assert.All(filtered.Items, i => Assert.Equal("ar-SA", i.Culture));
        Assert.True(filtered.Summary.TargetCultureMissingCount >= 1);
    }

    [Fact]
    public async Task RestrictedTarget_HidesIdentity_ButMarksUnhealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, RestrictedTarget, "ar-SA")]);
        var index = new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        var sut = CreateHealth(
            index,
            keys => keys.ToDictionary(
                k => k,
                k => new WhereUsedSourceMetadata(
                    k,
                    WhereUsedSourceKind.Content,
                    k == Source ? "Home" : "Secret",
                    "page",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string>(),
                    VariesByCulture: k != Source,
                    AvailableCultures: k != Source
                        ? ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "en-US")
                        : null,
                    PublishedCultures: k != Source
                        ? ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "en-US")
                        : null)),
            auth: new FakeAuth([Source]));

        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        var item = Assert.Single(result.Items);
        Assert.Equal(ContentGuardFindingCode.TargetCultureMissing, item.FindingCode);
        Assert.Null(item.TargetKey);
        Assert.Null(item.TargetName);
        Assert.Null(item.EffectiveCulture);
        Assert.True(item.HasRestrictedFinding);
    }

    [Fact]
    public async Task UsesIndexPaging_NotContentEnumerator_ForCultureFindings()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Source, [Edge(Source, Target, "ar-SA")]);
        var enumerator = new CountingEnumerator();
        var index = new DependencyIndex(new NoOpEngine(), store, enumerator, NullLogger.Instance);
        var sut = CreateHealth(index, MetaPublishedOnlyEn);
        await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(0, enumerator.Calls);
    }

    private static ContentHealthService CreateHealth(
        IDependencyIndex index,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> metadata,
        IWhereUsedAuthorizationService? auth = null)
    {
        var options = new TestOptionsMonitor(new ContentGuardOptions
        {
            MultilingualValidation = new MultilingualValidationOptions
            {
                Enabled = true,
                RespectLanguageFallback = false,
            },
        });
        var resolver = new FakeResolver(metadata);
        return new ContentHealthService(
            index,
            new DependencyTargetStateResolver(resolver),
            new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
            EmptyDependencyLanguageFallbackMap.Instance,
            resolver,
            auth ?? new FakeAuth(null),
            new ContentGuardIndexAdminAccess(),
            options,
            HealthNullLogger.Instance);
    }

    private static Dictionary<Guid, WhereUsedSourceMetadata> MetaPublishedOnlyEn(IReadOnlyCollection<Guid> keys) =>
        keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                WhereUsedSourceKind.Content,
                k == Source ? "Home" : "Target",
                "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string>(),
                VariesByCulture: k == Target,
                AvailableCultures: k == Target
                    ? ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "en-US")
                    : null,
                PublishedCultures: k == Target
                    ? ImmutableHashSet.Create(StringComparer.OrdinalIgnoreCase, "en-US")
                    : null));

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string culture,
        string edgeKey = "edge-ml") =>
        new(
            source, "related", culture, null, target,
            DependencyTargetKind.Content, DependencyType.ContentReference,
            "related", "test", edgeKey, DateTimeOffset.UtcNow);

    private sealed class FakeAuth(IEnumerable<Guid>? allowedSources) : IWhereUsedAuthorizationService
    {
        private readonly HashSet<Guid>? _allowed = allowedSources?.ToHashSet();

        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowed is null || _allowed.Contains(targetKey));

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowed is null || _allowed.Contains(sourceKey));
    }

    private sealed class FakeResolver(
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> resolve)
        : IWhereUsedSourceResolver
    {
        public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult(resolve(sourceKeys));

        public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
            Guid targetKey, WhereUsedSourceKind expectedKind, CancellationToken cancellationToken = default) =>
            Task.FromResult<(bool, WhereUsedSourceKind?)>((true, expectedKind));
    }

    private sealed class NoOpEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            new(content.Key, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
        public DependencyResult Analyze(DependencyScanRequest request) =>
            new(request.ContentKey, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
    }

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class CountingEnumerator : IDependencyIndexContentEnumerator
    {
        public int Calls { get; private set; }

        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            Calls++;
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}
