using System.Collections.Immutable;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;

public sealed class WhereUsedServiceTests
{
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid SourceAuthorized = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceUnauthorized = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid SourceMissing = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid MediaTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MediaSource = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");

    [Fact]
    public async Task EmptyIndex_ReturnsEmptySuccess()
    {
        var result = await CreateService(new InMemoryDependencyIndexStore()).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);

        Assert.Equal(WhereUsedStatus.Success, result.Status);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.Total);
    }

    [Fact]
    public async Task SingleInboundReference_IsReturned()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);

        var item = Assert.Single((await CreateService(store).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance)).Items);

        Assert.Equal(SourceAuthorized, item.SourceKey);
        Assert.Equal("Home", item.SourceName);
        Assert.Equal("en", item.Culture);
        Assert.Equal("cta", item.PropertyAlias);
        Assert.Equal("Call to Action", item.PropertyName);
    }

    [Fact]
    public async Task MultipleReferences_AreReturnedAndOrdered()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [
            Edge(SourceAuthorized, Target, "zProp", "en", path: "z.path"),
            Edge(SourceAuthorized, Target, "aProp", "en", path: "a.path"),
        ]);
        var alpha = Guid.Parse("44444444-4444-4444-4444-444444444444");
        await store.ReplaceSourceEdgesAsync(alpha, [Edge(alpha, Target, "cta", "ar")]);

        var sut = CreateService(store, metadata: keys =>
        {
            var map = DefaultMetadata(keys);
            map[alpha] = new WhereUsedSourceMetadata(
                alpha, WhereUsedSourceKind.Content, "Alpha", "page",
                WhereUsedSourceState.Published, new Dictionary<string, string> { ["cta"] = "CTA" });
            return map;
        });

        var result = await sut.GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);

        Assert.Equal(3, result.Total);
        Assert.Equal("Alpha", result.Items[0].SourceName);
        Assert.Equal("Home", result.Items[1].SourceName);
        Assert.Equal("aProp", result.Items[1].PropertyAlias);
        Assert.Equal("zProp", result.Items[2].PropertyAlias);
    }

    [Fact]
    public async Task SameSourceMultiplePaths_RemainMultipleResults()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [
            Edge(SourceAuthorized, Target, "hero", "en", path: "hero.cta.link"),
            Edge(SourceAuthorized, Target, "footer", "en", path: "footer.link"),
        ]);

        var result = await CreateService(store).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(2, result.Total);
    }

    [Fact]
    public async Task CultureAndSegment_ArePreserved()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "ar", segment: "mobile")]);

        var item = Assert.Single((await CreateService(store).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal("ar", item.Culture);
        Assert.Equal("mobile", item.Segment);
    }

    [Fact]
    public async Task UnauthorizedSource_IsOmittedWithoutLeak()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);
        await store.ReplaceSourceEdgesAsync(SourceUnauthorized, [Edge(SourceUnauthorized, Target, "secret", "en")]);

        var result = await CreateService(store, auth: new FakeAuth(true, [SourceAuthorized]))
            .GetWhereUsedAsync(Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);

        Assert.Equal(WhereUsedStatus.Success, result.Status);
        Assert.Equal(SourceAuthorized, Assert.Single(result.Items).SourceKey);
        Assert.DoesNotContain(result.Items, i => i.SourceKey == SourceUnauthorized);
        Assert.DoesNotContain(result.Items, i => i.SourceName.Contains("Secret", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(1, result.Total);
    }

    [Fact]
    public async Task MixedAuthorizedUnauthorized_ReturnsOnlyAuthorized()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);
        await store.ReplaceSourceEdgesAsync(SourceUnauthorized, [Edge(SourceUnauthorized, Target, "x", "en")]);

        var result = await CreateService(store, auth: new FakeAuth(true, [SourceAuthorized]))
            .GetWhereUsedAsync(Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(SourceAuthorized, Assert.Single(result.Items).SourceKey);
    }

    [Fact]
    public async Task ForbiddenTarget_ReturnsNotFoundStatus()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);

        var result = await CreateService(store, auth: new FakeAuth(false, [SourceAuthorized]))
            .GetWhereUsedAsync(Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(WhereUsedStatus.TargetNotFound, result.Status);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task MissingTarget_ReturnsNotFound()
    {
        var result = await CreateService(new InMemoryDependencyIndexStore(), targetExists: false)
            .GetWhereUsedAsync(Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(WhereUsedStatus.TargetNotFound, result.Status);
    }

    [Fact]
    public async Task EmptyTargetKey_IsInvalid()
    {
        var result = await CreateService(new InMemoryDependencyIndexStore())
            .GetWhereUsedAsync(Guid.Empty, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(WhereUsedStatus.InvalidRequest, result.Status);
    }

    [Fact]
    public async Task MediaTarget_Works()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            MediaSource,
            [Edge(MediaSource, MediaTarget, "image", null, targetKind: DependencyTargetKind.Media)]);

        var sut = CreateService(
            store,
            metadata: keys => keys.ToDictionary(
                k => k,
                k => new WhereUsedSourceMetadata(
                    k, WhereUsedSourceKind.Media, "Hero Image", "Image",
                    WhereUsedSourceState.Published, new Dictionary<string, string> { ["image"] = "Image" })),
            targetKind: WhereUsedSourceKind.Media);

        var result = await sut.GetWhereUsedAsync(
            MediaTarget, DependencyTargetKind.Media, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(WhereUsedStatus.Success, result.Status);
        Assert.Equal(WhereUsedSourceKind.Media, Assert.Single(result.Items).SourceKind);
    }

    [Fact]
    public async Task MissingSourceEdge_IsRepresentedSafely()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceMissing, [Edge(SourceMissing, Target, "cta", "en")]);

        var sut = CreateService(store, metadata: keys => keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k, WhereUsedSourceKind.Content, string.Empty, null,
                WhereUsedSourceState.Missing, new Dictionary<string, string>())));

        var item = Assert.Single((await sut.GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal(WhereUsedSourceState.Missing, item.PublishedState);
        Assert.Equal(string.Empty, item.SourceName);
        Assert.False(item.CanNavigate);
    }

    [Fact]
    public async Task DraftAndPublishedStates_AreClassified()
    {
        var draft = Guid.Parse("55555555-5555-5555-5555-555555555555");
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "a", "en")]);
        await store.ReplaceSourceEdgesAsync(draft, [Edge(draft, Target, "b", "en")]);

        var sut = CreateService(store, metadata: _ => new Dictionary<Guid, WhereUsedSourceMetadata>
        {
            [SourceAuthorized] = new(SourceAuthorized, WhereUsedSourceKind.Content, "Home", "page",
                WhereUsedSourceState.Published, new Dictionary<string, string>()),
            [draft] = new(draft, WhereUsedSourceKind.Content, "Campaign", "page",
                WhereUsedSourceState.Draft, new Dictionary<string, string>()),
        });

        var result = await sut.GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Contains(result.Items, i => i.PublishedState == WhereUsedSourceState.Published);
        Assert.Contains(result.Items, i => i.PublishedState == WhereUsedSourceState.Draft);
    }

    [Fact]
    public async Task Pagination_Works_AndMaxTakeIsBounded()
    {
        var store = new InMemoryDependencyIndexStore();
        for (var i = 0; i < 5; i++)
        {
            var source = Guid.Parse($"10000000-0000-0000-0000-00000000000{i}");
            await store.ReplaceSourceEdgesAsync(source, [Edge(source, Target, "cta", "en", path: $"p{i}")]);
        }

        var sut = CreateService(store, metadata: keys => keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k, WhereUsedSourceKind.Content, k.ToString("N"), "page",
                WhereUsedSourceState.Published, new Dictionary<string, string>())));

        var page1 = await sut.GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 2), FakeUser.Instance);
        Assert.Equal(5, page1.Total);
        Assert.Equal(2, page1.Items.Count);

        Assert.Equal(WhereUsedQueryOptions.MaxTake, WhereUsedQueryOptions.Create(0, 500).Take);
    }

    [Fact]
    public async Task Query_UsesDistinctKeysAndAuthFilteredPagedLookup_NotUnfilteredEdgeLoad()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);
        await store.ReplaceSourceEdgesAsync(SourceUnauthorized, [Edge(SourceUnauthorized, Target, "secret", "en")]);

        var inner = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);
        var recording = new RecordingIndex(inner);

        var sut = new WhereUsedService(
            recording,
            new FakeResolver(DefaultMetadata, targetExists: true, WhereUsedSourceKind.Content),
            new FakeAuth(true, [SourceAuthorized]));

        var result = await sut.GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);

        Assert.Equal(WhereUsedStatus.Success, result.Status);
        Assert.Equal(0, recording.GetDependentsOfCalls);
        Assert.True(recording.GetDistinctSourceKeysCalls >= 1);
        Assert.True(recording.GetDependentsOfPagedCalls >= 1);
        Assert.All(recording.PagedSourceKeyFilters, keys =>
        {
            Assert.Contains(SourceAuthorized, keys);
            Assert.DoesNotContain(SourceUnauthorized, keys);
        });
        Assert.Equal(SourceAuthorized, Assert.Single(result.Items).SourceKey);
    }

    [Fact]
    public async Task UnhealthyIndex_SurfacesStaleWarning()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");

        var result = await CreateService(store).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.False(result.IndexHealthy);
        Assert.True(result.IndexMayBeStale);
    }

    [Fact]
    public async Task Cancellation_IsPropagated()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CreateService(new InMemoryDependencyIndexStore()).GetWhereUsedAsync(
                Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance, cts.Token));
    }

    [Fact]
    public async Task NavigationFlags_AreCorrectForResolvableSources()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Target, "cta", "en")]);

        var item = Assert.Single((await CreateService(store).GetWhereUsedAsync(
            Target, DependencyTargetKind.Content, WhereUsedQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.True(item.CanNavigate);
        Assert.Equal(WhereUsedSourceKind.Content, item.SourceKind);
    }

    private static WhereUsedService CreateService(
        InMemoryDependencyIndexStore store,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        bool targetExists = true,
        WhereUsedSourceKind targetKind = WhereUsedSourceKind.Content)
    {
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);

        return new WhereUsedService(
            index,
            new FakeResolver(metadata ?? DefaultMetadata, targetExists, targetKind),
            auth ?? new FakeAuth(true, null));
    }

    private static Dictionary<Guid, WhereUsedSourceMetadata> DefaultMetadata(IReadOnlyCollection<Guid> keys)
    {
        var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
        foreach (var key in keys)
        {
            map[key] = new WhereUsedSourceMetadata(
                key,
                WhereUsedSourceKind.Content,
                key == SourceUnauthorized ? "Secret Page" : "Home",
                "homePage",
                WhereUsedSourceState.Published,
                new Dictionary<string, string>
                {
                    ["cta"] = "Call to Action",
                    ["aProp"] = "A",
                    ["zProp"] = "Z",
                    ["hero"] = "Hero",
                    ["footer"] = "Footer",
                    ["secret"] = "Secret",
                    ["x"] = "X",
                    ["a"] = "A",
                    ["b"] = "B",
                });
        }

        return map;
    }

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string property,
        string? culture,
        string? segment = null,
        string? path = null,
        DependencyTargetKind targetKind = DependencyTargetKind.Content) =>
        new(
            source,
            property,
            culture,
            segment,
            target,
            targetKind,
            DependencyType.ContentReference,
            path ?? property,
            "test",
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow);

    private sealed class FakeAuth : IWhereUsedAuthorizationService
    {
        private readonly bool _targetAllowed;
        private readonly HashSet<Guid>? _allowedSources;

        public FakeAuth(bool targetAllowed, IEnumerable<Guid>? allowedSources)
        {
            _targetAllowed = targetAllowed;
            _allowedSources = allowedSources?.ToHashSet();
        }

        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_targetAllowed);

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowedSources is null || _allowedSources.Contains(sourceKey));
    }

    private sealed class FakeResolver(
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> resolve,
        bool targetExists,
        WhereUsedSourceKind targetKind) : IWhereUsedSourceResolver
    {
        public Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
            IReadOnlyCollection<Guid> sourceKeys,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(resolve(sourceKeys));

        public Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
            Guid targetKey,
            WhereUsedSourceKind expectedKind,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<(bool, WhereUsedSourceKind?)>(targetExists ? (true, targetKind) : (false, null));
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

    private sealed class RecordingIndex(IDependencyIndex inner) : IDependencyIndex
    {
        public int GetDependentsOfCalls { get; private set; }
        public int GetDistinctSourceKeysCalls { get; private set; }
        public int GetDependentsOfPagedCalls { get; private set; }
        public List<IReadOnlyCollection<Guid>> PagedSourceKeyFilters { get; } = [];

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.GetDependenciesFromAsync(sourceKey, cancellationToken);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
            Guid targetKey, CancellationToken cancellationToken = default)
        {
            GetDependentsOfCalls++;
            return inner.GetDependentsOfAsync(targetKey, cancellationToken);
        }

        
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            inner.GetDependenciesFromManyAsync(sourceKeys, cancellationToken);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            inner.GetDependentsOfManyAsync(targetKeys, cancellationToken);

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey,
            int skip,
            int take,
            IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default)
        {
            GetDependentsOfPagedCalls++;
            if (sourceKeys is not null)
                PagedSourceKeyFilters.Add(sourceKeys);
            return inner.GetDependentsOfPagedAsync(targetKey, skip, take, sourceKeys, cancellationToken);
        }

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default)
        {
            GetDistinctSourceKeysCalls++;
            return inner.GetDistinctDependentSourceKeysAsync(targetKey, cancellationToken);
        }

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            inner.GetAllEdgesPagedAsync(skip, take, cancellationToken);

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content, CancellationToken cancellationToken = default) =>
            inner.IndexSourceAsync(content, cancellationToken);

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            inner.IndexSourceAsync(request, cancellationToken);

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey,
            IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            inner.ReplaceSourceDependenciesAsync(sourceKey, edges, cancellationToken);

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.RemoveSourceAsync(sourceKey, cancellationToken);

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            inner.RebuildAsync(cancellationToken);

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            inner.GetDiagnosticsAsync(cancellationToken);
    }
}
