using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.ContentHealth;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using HealthNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.ContentHealth.ContentHealthService>;

namespace UMBFY.Umbraco.ContentGuard.Tests.ContentHealth;

public sealed class ContentHealthServiceTests
{
    private static readonly Guid SourceAuthorized = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceUnauthorized = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid MissingTarget = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TrashedTarget = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid DraftTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid MediaTarget = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid RestrictedTarget = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");

    [Fact]
    public async Task MissingTarget_ProjectsViaCg05FindingEvaluator()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, MissingTarget)]);
        var sut = CreateService(store, metadata: MissingOnly);
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.IssuesFound, result.Status);
        Assert.Equal(ContentGuardFindingCode.MissingTarget, Assert.Single(result.Items).FindingCode);
        Assert.Equal(1, result.Summary.MissingTargetCount);
        Assert.Null(Assert.Single(result.Items).TargetKey);
    }

    [Fact]
    public async Task TrashedTarget_ProjectsCorrectly()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, TrashedTarget)]);
        var sut = CreateService(store, metadata: StateMap(TrashedTarget, WhereUsedSourceState.Trashed));
        var item = Assert.Single((await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal(ContentGuardFindingCode.TrashedTarget, item.FindingCode);
    }

    [Fact]
    public async Task UnpublishedTarget_ProjectsCorrectly()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, DraftTarget)]);
        var sut = CreateService(store, metadata: StateMap(DraftTarget, WhereUsedSourceState.Draft));
        var item = Assert.Single((await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal(ContentGuardFindingCode.UnpublishedTarget, item.FindingCode);
    }

    [Fact]
    public async Task UnavailableMedia_ProjectsCorrectly()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(
            SourceAuthorized,
            [Edge(SourceAuthorized, MediaTarget, kind: DependencyTargetKind.Media, type: DependencyType.MediaReference)]);
        var sut = CreateService(store, metadata: MissingOnly);
        var item = Assert.Single((await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal(ContentGuardFindingCode.UnavailableMedia, item.FindingCode);
    }

    [Fact]
    public async Task UnresolvableDependency_ProjectsCorrectly()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, Guid.Empty)]);
        var sut = CreateService(store);
        var item = Assert.Single((await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance)).Items);
        Assert.Equal(ContentGuardFindingCode.UnresolvableDependency, item.FindingCode);
        Assert.Null(item.TargetKey);
    }

    [Fact]
    public async Task UnauthorizedSource_IsOmitted_AndDoesNotLeakCounts()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceUnauthorized, [Edge(SourceUnauthorized, MissingTarget)]);
        var sut = CreateService(store, auth: new FakeAuth([SourceAuthorized]), metadata: MissingOnly);
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.VisibleTotal);
        Assert.Equal(0, result.Summary.VisibleIssueCount);
        Assert.True(result.Summary.HasRestrictedFindings);
        Assert.Equal(ContentHealthStatus.RestrictedOnly, result.Status);
        Assert.DoesNotContain("TotalFinding", typeof(ContentHealthResult).GetProperties().Select(p => p.Name));
    }

    [Fact]
    public async Task RestrictedTarget_HidesIdentity_ButMarksSourceUnhealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, RestrictedTarget)]);
        var sut = CreateService(
            store,
            auth: new FakeAuth(allowedSources: [SourceAuthorized], allowedTargets: []),
            metadata: StateMap(RestrictedTarget, WhereUsedSourceState.Trashed));
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        var item = Assert.Single(result.Items);
        Assert.Equal(ContentGuardFindingCode.TrashedTarget, item.FindingCode);
        Assert.Null(item.TargetKey);
        Assert.Null(item.TargetName);
        Assert.True(item.HasRestrictedFinding);
        Assert.False(item.CanNavigateTarget);
        Assert.Equal(1, result.Summary.VisibleIssueCount);
    }

    [Fact]
    public async Task Paging_IsDeterministic_AndBounded()
    {
        var store = new InMemoryDependencyIndexStore();
        var edges = Enumerable.Range(0, 30)
            .Select(i => Edge(SourceAuthorized, MissingTarget, property: $"p{i:00}"))
            .ToList();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, edges);
        var sut = CreateService(store, metadata: MissingOnly);

        var page1 = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 10), FakeUser.Instance);
        var page2 = await sut.QueryAsync(ContentHealthQueryOptions.Create(10, 10), FakeUser.Instance);
        Assert.Equal(30, page1.VisibleTotal);
        Assert.Equal(10, page1.Items.Count);
        Assert.Equal(10, page2.Items.Count);
        Assert.Empty(page1.Items.Select(i => i.PropertyAlias).Intersect(page2.Items.Select(i => i.PropertyAlias)));
        Assert.Equal(WhereUsedQueryOptions.MaxTake, ContentHealthQueryOptions.Create(0, 500).Take);
    }

    [Fact]
    public async Task Filters_FindingCode_SourceKind_Culture_State()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [
            Edge(SourceAuthorized, MissingTarget, "a", "en"),
            Edge(SourceAuthorized, DraftTarget, "b", "da"),
            Edge(SourceAuthorized, MediaTarget, "c", "en", DependencyTargetKind.Media, DependencyType.MediaReference),
        ]);
        var sut = CreateService(
            store,
            metadata: keys =>
            {
                var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
                foreach (var key in keys)
                {
                    if (key == MissingTarget || key == MediaTarget)
                    {
                        map[key] = new(
                            key,
                            key == MediaTarget ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content,
                            "X",
                            "alias",
                            WhereUsedSourceState.Missing,
                            new Dictionary<string, string>());
                    }
                    else if (key == DraftTarget)
                    {
                        map[key] = new(
                            key, WhereUsedSourceKind.Content, "Draft", "alias",
                            WhereUsedSourceState.Draft, new Dictionary<string, string>());
                    }
                    else
                    {
                        map[key] = new(
                            key, WhereUsedSourceKind.Content, "Source", "page",
                            WhereUsedSourceState.Published, new Dictionary<string, string>());
                    }
                }

                return map;
            });

        var missing = await sut.QueryAsync(
            ContentHealthQueryOptions.Create(0, 25, findingCode: ContentGuardFindingCode.MissingTarget),
            FakeUser.Instance);
        Assert.All(missing.Items, i => Assert.Equal(ContentGuardFindingCode.MissingTarget, i.FindingCode));

        var culture = await sut.QueryAsync(
            ContentHealthQueryOptions.Create(0, 25, culture: "da"),
            FakeUser.Instance);
        Assert.All(culture.Items, i => Assert.Equal("da", i.Culture));

        var media = await sut.QueryAsync(
            ContentHealthQueryOptions.Create(0, 25, findingCode: ContentGuardFindingCode.UnavailableMedia),
            FakeUser.Instance);
        Assert.Equal(ContentGuardFindingCode.UnavailableMedia, Assert.Single(media.Items).FindingCode);
    }

    [Fact]
    public async Task NeverBootstrappedEmpty_IsIndeterminate_NotHealthy()
    {
        var sut = CreateService(new InMemoryDependencyIndexStore());
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Indeterminate, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Unhealthy, result.IndexStatus);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task BootstrappedEmpty_WhenNoFindings_IsHealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(
            ContentGuardIndexConstants.MetaLastRebuildUtc,
            DateTimeOffset.UtcNow.ToString("O"));
        var sut = CreateService(store);
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Healthy, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Healthy, result.IndexStatus);
        Assert.Empty(result.Items);
        Assert.Equal(0, result.Summary.VisibleIssueCount);
        Assert.False(result.Summary.HasRestrictedFindings);
    }

    [Fact]
    public async Task UnhealthyIndex_IsIndeterminate_NotHealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");
        var sut = CreateService(store);
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Indeterminate, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Unhealthy, result.IndexStatus);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task RebuildState_IsExplicit()
    {
        var sut = CreateService(new RebuildDiagnosticsIndex());
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Indeterminate, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Rebuilding, result.IndexStatus);
    }

    [Fact]
    public async Task StaleRebuildFlag_AfterRestart_IsUnhealthyNotRebuildingForever()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, "1");
        var sut = CreateService(store);
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Indeterminate, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Unhealthy, result.IndexStatus);
    }

    [Fact]
    public async Task QueryException_IsUnavailable()
    {
        var sut = CreateService(new ThrowingIndex());
        var result = await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(ContentHealthStatus.Indeterminate, result.Status);
        Assert.Equal(ContentHealthIndexStatus.Unavailable, result.IndexStatus);
    }

    [Fact]
    public async Task UsesIndexPaging_NotContentEnumerator()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceAuthorized, [Edge(SourceAuthorized, MissingTarget)]);
        var enumerator = new TrackingEnumerator();
        var index = new DependencyIndex(new NoOpEngine(), store, enumerator, NullLogger.Instance);
        var sut = CreateService(index, metadata: MissingOnly);
        await sut.QueryAsync(ContentHealthQueryOptions.Create(0, 25), FakeUser.Instance);
        Assert.Equal(0, enumerator.Calls);
    }

    [Fact]
    public void ResponseModel_DoesNotExposeHiddenTotals()
    {
        var props = typeof(UMBFY.Umbraco.ContentGuard.Api.Models.ContentHealthResponseModel)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Contains("VisibleTotal", props);
        Assert.DoesNotContain("TotalFindingCount", props);
        Assert.DoesNotContain("AllSiteTotal", props);
        Assert.Contains("Summary", props);
    }

    private static ContentHealthService CreateService(
        IDependencyIndexStore store,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var index = new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        return CreateService(index, auth, metadata);
    }

    private static ContentHealthService CreateService(
        IDependencyIndex index,
        IWhereUsedAuthorizationService? auth = null,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null)
    {
        var resolve = metadata ?? DefaultMetadata;
        var resolver = new FakeResolver(resolve);
        var options = new TestOptionsMonitor(new ContentGuardOptions());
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

    private static Dictionary<Guid, WhereUsedSourceMetadata> DefaultMetadata(IReadOnlyCollection<Guid> keys) =>
        keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                WhereUsedSourceKind.Content,
                k == SourceUnauthorized ? "Secret" : "Home",
                "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string>()));

    private static Dictionary<Guid, WhereUsedSourceMetadata> MissingOnly(IReadOnlyCollection<Guid> keys)
    {
        var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
        foreach (var key in keys)
        {
            if (key == SourceAuthorized || key == SourceUnauthorized)
            {
                map[key] = new(
                    key, WhereUsedSourceKind.Content, key == SourceUnauthorized ? "Secret" : "Home", "page",
                    WhereUsedSourceState.Published, new Dictionary<string, string>());
            }
            else
            {
                map[key] = new(
                    key,
                    key == MediaTarget ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content,
                    string.Empty,
                    string.Empty,
                    WhereUsedSourceState.Missing,
                    new Dictionary<string, string>());
            }
        }

        return map;
    }

    private static Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> StateMap(
        Guid target,
        WhereUsedSourceState state) =>
        keys =>
        {
            var map = new Dictionary<Guid, WhereUsedSourceMetadata>();
            foreach (var key in keys)
            {
                if (key == SourceAuthorized || key == SourceUnauthorized)
                {
                    map[key] = new(
                        key, WhereUsedSourceKind.Content, "Home", "page",
                        WhereUsedSourceState.Published, new Dictionary<string, string>());
                }
                else if (key == target)
                {
                    map[key] = new(
                        key, WhereUsedSourceKind.Content, "Target", "page",
                        state, new Dictionary<string, string>());
                }
            }

            return map;
        };

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string property = "cta",
        string? culture = "en",
        DependencyTargetKind kind = DependencyTargetKind.Content,
        DependencyType type = DependencyType.ContentReference) =>
        new(
            source,
            property,
            culture,
            null,
            target,
            kind,
            type,
            property,
            "test",
            Guid.NewGuid().ToString("N"),
            DateTimeOffset.UtcNow);

    private sealed class FakeAuth : IWhereUsedAuthorizationService
    {
        private readonly HashSet<Guid>? _allowedSources;
        private readonly HashSet<Guid>? _allowedTargets;

        public FakeAuth(IEnumerable<Guid>? allowedSources, IEnumerable<Guid>? allowedTargets = null)
        {
            _allowedSources = allowedSources?.ToHashSet();
            _allowedTargets = allowedTargets?.ToHashSet();
        }

        public Task<bool> CanBrowseTargetAsync(
            IUser user, Guid targetKey, WhereUsedSourceKind targetKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowedTargets is null || _allowedTargets.Contains(targetKey));

        public Task<bool> CanBrowseSourceAsync(
            IUser user, Guid sourceKey, WhereUsedSourceKind sourceKind, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allowedSources is null || _allowedSources.Contains(sourceKey));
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

    private sealed class TrackingEnumerator : IDependencyIndexContentEnumerator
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

    private sealed class RebuildDiagnosticsIndex : IDependencyIndex
    {
        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedDependencyEdges { Items = [], Total = 0, Skip = skip, Take = take });

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedDependencyEdges { Items = [], Total = 0, Skip = skip, Take = take });

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content, CancellationToken cancellationToken = default) =>
            Task.FromResult(DependencyIndexUpdateResult.Success(0));

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(DependencyIndexUpdateResult.Success(0));

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(DependencyIndexUpdateResult.Success(0));

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new DependencyIndexDiagnostics
            {
                EdgeCount = 0,
                SourceCount = 0,
                SchemaVersion = ContentGuardIndexConstants.SchemaVersion,
                IsHealthy = false,
                IsRebuilding = true,
                LastError = null,
            });
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}
