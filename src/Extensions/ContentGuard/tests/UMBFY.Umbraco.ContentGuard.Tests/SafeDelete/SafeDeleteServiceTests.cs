using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using ImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteImpactQuery>;
using ServiceNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.SafeDelete.SafeDeleteService>;
using UMBFY.Umbraco.ContentGuard.Tests.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Tests.SafeDelete;

public sealed class SafeDeleteServiceTests
{
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SourceAuthorized = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceUnauthorized = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid MediaTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MediaSource = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task UnreferencedContent_IsSafe_AndCanProceed()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastRebuildUtc,
            DateTimeOffset.UtcNow.ToString("O"));
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.Equal("About", result.TargetDisplayName);
        Assert.True(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task ContentRoot_ResolvesDisplayName()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal("About", result.TargetDisplayName);
        Assert.NotEqual(ContentGuardDecisionKind.Safe, result.Decision);
    }

    [Fact]
    public async Task MediaRoot_ResolvesDisplayName()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(MediaSource, [Edge(MediaSource, MediaTarget, targetKind: DependencyTargetKind.Media)]);
        var sut = CreateService(store, metadata: keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                map[key] = new WhereUsedSourceMetadata(
                    key,
                    key == MediaTarget || key == MediaSource ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content,
                    key == MediaTarget ? "Orderslip" : "Home",
                    "File",
                    WhereUsedSourceState.Published,
                    new Dictionary<string, string> { ["cta"] = "CTA" });
            }
            return map;
        });

        var result = await sut.EvaluateAsync(MediaTarget, DependencyTargetKind.Media, FakeUser.Instance);
        Assert.Equal("Orderslip", result.TargetDisplayName);
        Assert.NotEqual(ContentGuardDecisionKind.Safe, result.Decision);
    }

    [Fact]
    public async Task MissingMetadata_FallsBackToNullDisplayName()
    {
        var sut = CreateService(
            new InMemoryDependencyIndexStore(),
            metadata: keys =>
            {
                var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
                foreach (var key in keys)
                {
                    map[key] = new WhereUsedSourceMetadata(
                        key,
                        WhereUsedSourceKind.Content,
                        string.Empty,
                        null,
                        WhereUsedSourceState.Missing,
                        new Dictionary<string, string>());
                }
                return map;
            });

        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Null(result.TargetDisplayName);
    }

    [Theory]
    [InlineData(SafeDeletePolicyMode.Warn, ContentGuardDecisionKind.Warning)]
    [InlineData(SafeDeletePolicyMode.RequireConfirmation, ContentGuardDecisionKind.RequiresConfirmation)]
    [InlineData(SafeDeletePolicyMode.Block, ContentGuardDecisionKind.Blocked)]
    public async Task ReferencedContent_FollowsPolicy(SafeDeletePolicyMode policy, ContentGuardDecisionKind expected)
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);

        var sut = CreateService(store, policy: policy);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(expected, result.Decision);
        Assert.True(result.TotalDependencyCount >= 1);
    }

    [Fact]
    public async Task Warn_AllowsDestructionWithoutConfirmation()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Warn);
        Assert.True(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task Block_DeniesDestruction()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block);
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task RequireConfirmation_DeniesUntilConfirmed_ThenAllowsOnce()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.RequireConfirmation);

        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));

        var evaluation = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Target, DependencyTargetKind.Content, evaluation.Fingerprint, FakeUser.Instance));
        Assert.True(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task ReferencedMedia_IsProtected()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            MediaSource,
            [Edge(MediaSource, MediaTarget, targetKind: DependencyTargetKind.Media)]);

        var sut = CreateService(
            store,
            policy: SafeDeletePolicyMode.Block,
            metadata: keys => keys.ToDictionary(
                k => k,
                k => new WhereUsedSourceMetadata(
                    k, WhereUsedSourceKind.Content, "Page", "page",
                    WhereUsedSourceState.Published, new Dictionary<string, string>())));

        var result = await sut.EvaluateAsync(MediaTarget, DependencyTargetKind.Media, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.False(await sut.CanProceedWithDestructionAsync(MediaTarget, DependencyTargetKind.Media, FakeUser.Instance));
    }

    [Fact]
    public async Task UnauthorizedDependency_IsNotDisclosed_ButStillEnforced()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceUnauthorized, [Edge(SourceUnauthorized, Target)]);

        var sut = CreateService(
            store,
            policy: SafeDeletePolicyMode.Block,
            auth: new FakeAuth([SourceAuthorized]));

        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Blocked, result.Decision);
        Assert.Equal(0, result.VisibleDependencyTotal);
        Assert.Empty(result.VisibleItems);
        Assert.True(result.HasRestrictedDependencies);
        Assert.Equal(1, result.TotalDependencyCount);
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task AuthorizedDependency_IsVisible()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Warn);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(1, result.VisibleDependencyTotal);
        Assert.Equal(SourceAuthorized, Assert.Single(result.VisibleItems).SourceKey);
        Assert.False(result.HasRestrictedDependencies);
    }

    [Fact]
    public async Task Bulk_MixedSafeAndBlocked_ReportsBoth_AndBlockedCannotProceed()
    {
        var safeTarget = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);

        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block);
        var bulk = await sut.EvaluateManyAsync(
            [
                (safeTarget, DependencyTargetKind.Content),
                (Target, DependencyTargetKind.Content),
            ],
            FakeUser.Instance);

        Assert.Equal(2, bulk.Targets.Count);
        Assert.Contains(bulk.Targets, t => t.TargetKey == safeTarget && t.Decision == ContentGuardDecisionKind.Safe);
        Assert.Contains(bulk.Targets, t => t.TargetKey == Target && t.Decision == ContentGuardDecisionKind.Blocked);
        Assert.True(bulk.AnyMustBlock);
        Assert.False(bulk.AllAllowWithoutConfirmation);
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
        Assert.True(await sut.CanProceedWithDestructionAsync(safeTarget, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task UnhealthyIndex_IsIndeterminate_AndCannotProceed()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");
        var sut = CreateService(store);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.Equal(ContentGuardReasonCode.IndexUnhealthy, result.Reason);
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task LookupException_IsIndeterminate_NotSafe()
    {
        var sut = CreateService(new ThrowingIndex());
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Indeterminate, result.Decision);
        Assert.Equal(ContentGuardReasonCode.IndexLookupFailed, result.Reason);
        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    [Fact]
    public async Task StaleConfirmation_InvalidatedWhenDependenciesChange()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "a")]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.RequireConfirmation);

        var first = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.True(await sut.TryConfirmAsync(Target, DependencyTargetKind.Content, first.Fingerprint, FakeUser.Instance));

        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [
            Edge(SourceAuthorized, Target, "a"),
            Edge(SourceAuthorized, Target, "b"),
        ]);

        Assert.False(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));

        var second = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.NotEqual(first.Fingerprint, second.Fingerprint);
        Assert.False(await sut.TryConfirmAsync(Target, DependencyTargetKind.Content, first.Fingerprint, FakeUser.Instance));
    }

    [Fact]
    public async Task FeatureDisabled_RestoresNativeAllowBehavior()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target)]);
        var sut = CreateService(store, policy: SafeDeletePolicyMode.Block, safeDeleteEnabled: false);
        var result = await sut.EvaluateAsync(Target, DependencyTargetKind.Content, FakeUser.Instance);
        Assert.Equal(ContentGuardDecisionKind.Safe, result.Decision);
        Assert.Equal(ContentGuardReasonCode.FeatureDisabled, result.Reason);
        Assert.True(await sut.CanProceedWithDestructionAsync(Target, DependencyTargetKind.Content, FakeUser.Instance));
    }

    private static SafeDeleteService CreateService(
        IDependencyIndexStore store,
        SafeDeletePolicyMode policy = SafeDeletePolicyMode.RequireConfirmation,
        bool safeDeleteEnabled = true,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger.Instance);
        return CreateService(index, policy, safeDeleteEnabled, auth, metadata);
    }

    private static SafeDeleteService CreateService(
        IDependencyIndex index,
        SafeDeletePolicyMode policy = SafeDeletePolicyMode.RequireConfirmation,
        bool safeDeleteEnabled = true,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var options = new TestOptionsMonitor(new ContentGuardOptions
        {
            Enabled = true,
            SafeDelete = new SafeDeleteOptions
            {
                Enabled = safeDeleteEnabled,
                Policy = policy,
                ConfirmationTtlSeconds = 300,
                VisibleTake = 25,
            },
        });

        return new SafeDeleteService(
            new SafeDeleteImpactQuery(
                index,
                new FakeResolver(metadata ?? DefaultMetadata),
                auth ?? new FakeAuth(null),
                ImpactNullLogger.Instance),
            new ContentGuardPolicyEvaluator(),
            TestEffectivePolicy.Licensed,
            new MemorySafeDeleteConfirmationStore(options),
            options,
            ServiceNullLogger.Instance);
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }

    private static Dictionary<Guid, WhereUsedSourceMetadata> DefaultMetadata(IReadOnlyCollection<Guid> keys)
    {
        var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
        foreach (var key in keys)
        {
            var name = key == SourceUnauthorized
                ? "Secret"
                : key == Target
                    ? "About"
                    : key == MediaTarget
                        ? "Orderslip"
                        : "Home";
            var kind = key == MediaTarget || key == MediaSource
                ? WhereUsedSourceKind.Media
                : WhereUsedSourceKind.Content;
            map[key] = new WhereUsedSourceMetadata(
                key,
                kind,
                name,
                kind == WhereUsedSourceKind.Media ? "File" : "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string> { ["cta"] = "CTA", ["a"] = "A", ["b"] = "B", ["link"] = "Link" });
        }

        return map;
    }

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string property = "cta",
        string? culture = "en",
        DependencyTargetKind targetKind = DependencyTargetKind.Content) =>
        new(
            source,
            property,
            culture,
            null,
            target,
            targetKind,
            DependencyType.ContentReference,
            property,
            "test",
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow);

    private sealed class FakeAuth(IEnumerable<Guid>? allowed) : IWhereUsedAuthorizationService
    {
        private readonly HashSet<Guid>? _allowed = allowed?.ToHashSet();

        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(true);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowed is null || _allowed.Contains(sourceKey));
    }

    private sealed class FakeResolver(
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> resolve)
        : IWhereUsedSourceResolver
    {
        public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
            IReadOnlyCollection<Guid> sourceKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(resolve(sourceKeys));

        public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
            Guid targetKey,
            WhereUsedSourceKind expectedKind,
            CancellationToken cancellationToken = default) =>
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

    private sealed class ThrowingIndex : IDependencyIndex
    {
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index down");
    }
}
