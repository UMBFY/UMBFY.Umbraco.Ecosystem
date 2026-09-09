using System.Collections.Immutable;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentGuard.Configuration;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Findings;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.Tests.WhereUsed;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using ImpactNullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Impact.DependencyImpactService>;

namespace UMBFY.Umbraco.ContentGuard.Tests.Impact;

public sealed class DependencyImpactRiskClassifierTests
{
    private readonly DependencyImpactRiskClassifier _sut = new();

    [Fact]
    public void Low_WhenNoInboundAndHealthy()
    {
        var result = _sut.Classify(Ctx(inbound: 0, publishedInbound: 0, unhealthy: 0, cultures: 1));
        Assert.Equal(ImpactRiskLevel.Low, result.Level);
        Assert.Equal(ImpactRiskReason.LowNoSignificantInbound, result.Reason);
    }

    [Fact]
    public void Medium_WhenDirectInboundExists()
    {
        var result = _sut.Classify(Ctx(inbound: 2, publishedInbound: 0, unhealthy: 0, cultures: 1));
        Assert.Equal(ImpactRiskLevel.Medium, result.Level);
        Assert.Equal(ImpactRiskReason.MediumReferencedByContent, result.Reason);
    }

    [Fact]
    public void High_WhenPublishedDirectInbound()
    {
        var result = _sut.Classify(Ctx(inbound: 1, publishedInbound: 1, unhealthy: 0, cultures: 1));
        Assert.Equal(ImpactRiskLevel.High, result.Level);
        Assert.Equal(ImpactRiskReason.HighReferencedByPublishedContent, result.Reason);
    }

    [Fact]
    public void Indeterminate_WhenIndexUnhealthyOrTruncated()
    {
        Assert.Equal(
            ImpactRiskLevel.Indeterminate,
            _sut.Classify(Ctx(inbound: 0, publishedInbound: 0, unhealthy: 0, cultures: 0, index: ImpactIndexStatus.Unhealthy)).Level);
        Assert.Equal(
            ImpactRiskReason.IndeterminateTruncated,
            _sut.Classify(Ctx(inbound: 0, publishedInbound: 0, unhealthy: 0, cultures: 0, truncated: true)).Reason);
    }

    private static DependencyImpactRiskContext Ctx(
        int inbound,
        int publishedInbound,
        int unhealthy,
        int cultures,
        ImpactIndexStatus index = ImpactIndexStatus.Healthy,
        bool truncated = false,
        bool restricted = false,
        bool restrictedPublished = false) =>
        new()
        {
            IndexStatus = index,
            IsTruncated = truncated,
            DirectInboundVisibleCount = inbound,
            PublishedDirectInboundVisibleCount = publishedInbound,
            UnhealthyVisibleCount = unhealthy,
            CulturesAffectedCount = cultures,
            HasRestrictedImpact = restricted,
            HasRestrictedPublishedInbound = restrictedPublished,
        };
}

public sealed class DependencyImpactServiceTests
{
    private static readonly Guid Root = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Dependent = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid Dependent2 = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid OutboundTarget = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
    private static readonly Guid Indirect = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
    private static readonly Guid Restricted = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
    private static readonly Guid MissingTarget = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task DirectInbound_ReturnsDependent()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "e1")]);
        var result = await Create(store).QueryAsync(Opts(), FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.Success, result.Status);
        var item = Assert.Single(result.Items);
        Assert.Equal(ImpactDirection.Inbound, item.Direction);
        Assert.Equal(Dependent, item.SourceKey);
        Assert.Equal(1, item.Depth);
        Assert.Equal(1, result.Summary.DirectInboundCount);
    }

    [Fact]
    public async Task DirectOutbound_ProjectsDependency_AndFindings()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Root, [Edge(Root, MissingTarget, "e-out")]);
        var result = await Create(store, MetaMissingOutbound).QueryAsync(Opts(direction: ImpactDirection.Outbound), FakeUser.Instance);
        var item = Assert.Single(result.Items);
        Assert.Equal(ImpactDirection.Outbound, item.Direction);
        Assert.Contains(ContentGuardFindingCode.MissingTarget, item.FindingCodes);
        Assert.Equal(ImpactRelationshipHealth.Missing, item.Health);
    }

    [Fact]
    public async Task Depth1_ExcludesIndirect()
    {
        var store = await SeedChainAsync();
        var result = await Create(store).QueryAsync(Opts(depth: 1, direction: ImpactDirection.Inbound), FakeUser.Instance);
        Assert.All(result.Items, i => Assert.Equal(1, i.Depth));
        Assert.DoesNotContain(result.Items, i => i.SourceKey == Indirect);
    }

    [Fact]
    public async Task Depth2_IncludesIndirectInbound()
    {
        var store = await SeedChainAsync();
        var result = await Create(store).QueryAsync(Opts(depth: 2, direction: ImpactDirection.Inbound), FakeUser.Instance);
        Assert.Contains(result.Items, i => i.SourceKey == Dependent && i.Depth == 1);
        Assert.Contains(result.Items, i => i.SourceKey == Indirect && i.Depth == 2);
    }

    [Fact]
    public async Task Cycle_TerminatesWithoutDuplication()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Root, [Edge(Root, Dependent, "a-b")]);
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "b-a")]);
        var result = await Create(store).QueryAsync(Opts(depth: 2), FakeUser.Instance);
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(2, result.Items.Select(i => i.EdgeKey).Distinct().Count());
    }

    [Fact]
    public async Task DeduplicatesByEdgeKey()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "same")]);
        await store.ReplaceSourceEdgesAsync(Dependent2, [Edge(Dependent2, Root, "other")]);
        // Depth 2 may rediscover Root's inbound from Dependent2 via other paths; edge keys stay unique.
        var result = await Create(store).QueryAsync(Opts(depth: 2, direction: ImpactDirection.Inbound), FakeUser.Instance);
        Assert.Equal(result.Items.Count, result.Items.Select(i => i.EdgeKey).Distinct().Count());
    }

    [Fact]
    public async Task UnauthorizedRoot_IsNotFound()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "e1")]);
        var result = await Create(store, auth: new FakeAuth([])).QueryAsync(Opts(), FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.RootNotFound, result.Status);
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task RestrictedInbound_HidesIdentity_ButFlagsRestricted()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Restricted, [Edge(Restricted, Root, "secret")]);
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "visible")]);
        var result = await Create(store, auth: new FakeAuth([Root, Dependent])).QueryAsync(
            Opts(direction: ImpactDirection.Inbound),
            FakeUser.Instance);
        Assert.DoesNotContain(result.Items, i => i.SourceKey == Restricted);
        Assert.True(result.Summary.HasRestrictedImpact);
        Assert.Single(result.Items);
        Assert.Equal(ImpactRiskLevel.High, result.Risk); // published restricted inbound
    }

    [Fact]
    public async Task RestrictedOutbound_HidesTargetIdentity()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Root, [Edge(Root, Restricted, "out")]);
        var result = await Create(store, auth: new FakeAuth([Root])).QueryAsync(
            Opts(direction: ImpactDirection.Outbound),
            FakeUser.Instance);
        var item = Assert.Single(result.Items);
        Assert.True(item.IsRestricted);
        Assert.Null(item.TargetKey);
        Assert.Null(item.TargetName);
        Assert.True(result.Summary.HasRestrictedImpact);
    }

    [Fact]
    public async Task Culture_Preserved_AndFilterWorks()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [
            Edge(Dependent, Root, "en", culture: "en-US"),
            Edge(Dependent, Root, "ar", culture: "ar-SA"),
        ]);
        var filtered = await Create(store).QueryAsync(
            Opts(direction: ImpactDirection.Inbound, culture: "ar-SA"),
            FakeUser.Instance);
        Assert.All(filtered.Items, i => Assert.Equal("ar-SA", i.Culture));
    }

    [Fact]
    public async Task UnhealthyIndex_IsIndeterminate()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaLastError, "boom");
        var result = await Create(store).QueryAsync(Opts(), FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.Indeterminate, result.Status);
        Assert.Equal(ImpactRiskLevel.Indeterminate, result.Risk);
        Assert.Equal(ImpactIndexStatus.Unhealthy, result.IndexStatus);
    }

    [Fact]
    public async Task Paging_IsDeterministic()
    {
        var store = new InMemoryDependencyIndexStore();
        var edges = Enumerable.Range(0, 30)
            .Select(i => Edge(Guid.Parse($"bbbbbbbb-bbbb-bbbb-bbbb-{i:D12}"), Root, $"e{i}"))
            .ToList();
        foreach (var group in edges.GroupBy(e => e.SourceKey))
            await store.ReplaceSourceEdgesAsync(group.Key, group.ToList());

        var page1 = await Create(store).QueryAsync(Opts(direction: ImpactDirection.Inbound, skip: 0, take: 10), FakeUser.Instance);
        var page2 = await Create(store).QueryAsync(Opts(direction: ImpactDirection.Inbound, skip: 10, take: 10), FakeUser.Instance);
        Assert.Equal(10, page1.Items.Count);
        Assert.Equal(10, page2.Items.Count);
        Assert.Empty(page1.Items.Select(i => i.EdgeKey).Intersect(page2.Items.Select(i => i.EdgeKey)));
        Assert.Equal(30, page1.VisibleTotal);
    }

    [Fact]
    public async Task UsesIndex_NotContentEnumerator()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "e1")]);
        var enumerator = new CountingEnumerator();
        var index = new DependencyIndex(new NoOpEngine(), store, enumerator, NullLogger.Instance);
        await Create(store, index: index).QueryAsync(Opts(depth: 2), FakeUser.Instance);
        Assert.Equal(0, enumerator.Calls);
    }

    [Fact]
    public async Task MediaRoot_Supported()
    {
        var mediaRoot = Guid.Parse("99999999-9999-9999-9999-999999999999");
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [
            new IndexedDependencyEdge(
                Dependent, "hero", null, null, mediaRoot,
                DependencyTargetKind.Media, DependencyType.MediaReference,
                "hero", "test", "media-edge", DateTimeOffset.UtcNow),
        ]);
        var result = await Create(store, MetaMediaRoot(mediaRoot)).QueryAsync(
            DependencyImpactQueryOptions.Create(mediaRoot, DependencyTargetKind.Media, ImpactDirection.Inbound),
            FakeUser.Instance);
        Assert.Equal(ImpactQueryStatus.Success, result.Status);
        Assert.Single(result.Items);
    }

    [Fact]
    public void QueryOptions_ClampDepthAndTake()
    {
        var opts = DependencyImpactQueryOptions.Create(Root, DependencyTargetKind.Content, depth: 99, take: 500);
        Assert.Equal(DependencyImpactLimits.MaxDepth, opts.Depth);
        Assert.Equal(DependencyImpactLimits.MaxTake, opts.Take);
    }

    [Fact]
    public async Task LongerCycle_TerminatesWithoutDuplication()
    {
        // A → B → C → A
        var a = Root;
        var b = Dependent;
        var c = Dependent2;
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(a, [Edge(a, b, "a-b")]);
        await store.ReplaceSourceEdgesAsync(b, [Edge(b, c, "b-c")]);
        await store.ReplaceSourceEdgesAsync(c, [Edge(c, a, "c-a")]);
        var result = await Create(store).QueryAsync(Opts(depth: 2), FakeUser.Instance);
        Assert.Equal(result.Items.Count, result.Items.Select(i => i.EdgeKey).Distinct().Count());
        Assert.True(result.Items.Count <= 4);
        Assert.False(result.IsTruncated);
    }

    [Fact]
    public async Task MaxRelationships_SetsTruncatedAndIndeterminateRisk()
    {
        var store = new InMemoryDependencyIndexStore();
        for (var i = 0; i < DependencyImpactLimits.MaxRelationships + 5; i++)
        {
            var source = Guid.Parse($"bbbbbbbb-bbbb-bbbb-bbbb-{i:D12}");
            await store.ReplaceSourceEdgesAsync(source, [Edge(source, Root, $"e{i}")]);
        }

        var result = await Create(store).QueryAsync(
            Opts(direction: ImpactDirection.Inbound, take: 100),
            FakeUser.Instance);
        Assert.True(result.IsTruncated);
        Assert.True(result.Summary.IsTruncated);
        Assert.Equal(ImpactRiskLevel.Indeterminate, result.Risk);
        Assert.Equal(DependencyImpactLimits.MaxRelationships, result.VisibleTotal);
    }

    [Fact]
    public async Task Depth2_UsesBatchedManyApis()
    {
        var store = await SeedChainAsync();
        var recording = new RecordingIndex(
            new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance));
        await Create(store, index: recording).QueryAsync(
            Opts(depth: 2, direction: ImpactDirection.Inbound),
            FakeUser.Instance);
        Assert.Equal(1, recording.DependentsOfCalls);
        Assert.Equal(1, recording.DependentsOfManyCalls);
        Assert.Equal(0, recording.DependenciesFromManyCalls);
    }

    private static async Task<InMemoryDependencyIndexStore> SeedChainAsync()
    {
        // Indirect → Dependent → Root
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(Dependent, [Edge(Dependent, Root, "dep-root")]);
        await store.ReplaceSourceEdgesAsync(Indirect, [Edge(Indirect, Dependent, "ind-dep")]);
        return store;
    }

    private static DependencyImpactQueryOptions Opts(
        ImpactDirection direction = ImpactDirection.Both,
        int depth = 1,
        int skip = 0,
        int take = 25,
        string? culture = null) =>
        DependencyImpactQueryOptions.Create(Root, DependencyTargetKind.Content, direction, depth, skip, take, culture);

    private static DependencyImpactService Create(
        InMemoryDependencyIndexStore store,
        Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>>? metadata = null,
        IWhereUsedAuthorizationService? auth = null,
        IDependencyIndex? index = null)
    {
        var options = new TestOptionsMonitor(new ContentGuardOptions());
        var resolve = metadata ?? DefaultMeta;
        var resolver = new FakeResolver(resolve);
        index ??= new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance);
        return new DependencyImpactService(
            index,
            new DependencyTargetStateResolver(resolver),
            new DependencyFindingEvaluator(new DependencyCultureValidator(), options),
            EmptyDependencyLanguageFallbackMap.Instance,
            resolver,
            auth ?? new FakeAuth(null),
            new DependencyImpactRiskClassifier(),
            options,
            ImpactNullLogger.Instance);
    }

    private static Dictionary<Guid, WhereUsedSourceMetadata> DefaultMeta(IReadOnlyCollection<Guid> keys) =>
        keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                WhereUsedSourceKind.Content,
                $"Item-{k.ToString()[..8]}",
                "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string> { ["related"] = "Related", ["hero"] = "Hero" }));

    private static Dictionary<Guid, WhereUsedSourceMetadata> MetaMissingOutbound(IReadOnlyCollection<Guid> keys)
    {
        var map = DefaultMeta(keys);
        if (map.ContainsKey(MissingTarget))
        {
            map[MissingTarget] = new(
                MissingTarget, WhereUsedSourceKind.Content, string.Empty, null,
                WhereUsedSourceState.Missing, new Dictionary<string, string>());
        }

        return map;
    }

    private static Func<IReadOnlyCollection<Guid>, IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> MetaMediaRoot(
        Guid mediaRoot) =>
        keys => keys.ToDictionary(
            k => k,
            k => new WhereUsedSourceMetadata(
                k,
                k == mediaRoot ? WhereUsedSourceKind.Media : WhereUsedSourceKind.Content,
                $"Item-{k.ToString()[..8]}",
                k == mediaRoot ? "Image" : "page",
                WhereUsedSourceState.Published,
                new Dictionary<string, string>()));

    private static IndexedDependencyEdge Edge(
        Guid source,
        Guid target,
        string edgeKey,
        string? culture = null,
        DependencyType type = DependencyType.ContentReference) =>
        new(
            source, "related", culture, null, target,
            DependencyTargetKind.Content, type,
            "related", "test", edgeKey, DateTimeOffset.UtcNow);

    private sealed class FakeAuth(IEnumerable<Guid>? allowed) : IWhereUsedAuthorizationService
    {
        private readonly HashSet<Guid>? _allowed = allowed?.ToHashSet();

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
            Guid targetKey, WhereUsedSourceKind expectedKind, CancellationToken cancellationToken = default)
        {
            var meta = resolve([targetKey]);
            if (meta.TryGetValue(targetKey, out var m) && m.State != WhereUsedSourceState.Missing)
                return Task.FromResult<(bool, WhereUsedSourceKind?)>((true, m.Kind));
            // DefaultMeta always returns published for any key — treat as exists for tests.
            return Task.FromResult<(bool, WhereUsedSourceKind?)>((true, expectedKind));
        }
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

    private sealed class RecordingIndex(IDependencyIndex inner) : IDependencyIndex
    {
        public int DependentsOfCalls { get; private set; }
        public int DependentsOfManyCalls { get; private set; }
        public int DependenciesFromManyCalls { get; private set; }

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.GetDependenciesFromAsync(sourceKey, cancellationToken);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default)
        {
            DependenciesFromManyCalls++;
            return inner.GetDependenciesFromManyAsync(sourceKeys, cancellationToken);
        }

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(
            Guid targetKey, CancellationToken cancellationToken = default)
        {
            DependentsOfCalls++;
            return inner.GetDependentsOfAsync(targetKey, cancellationToken);
        }

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default)
        {
            DependentsOfManyCalls++;
            return inner.GetDependentsOfManyAsync(targetKeys, cancellationToken);
        }

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default) =>
            inner.GetDependentsOfPagedAsync(targetKey, skip, take, sourceKeys, cancellationToken);

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            inner.GetDistinctDependentSourceKeysAsync(targetKey, cancellationToken);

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
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            inner.ReplaceSourceDependenciesAsync(sourceKey, edges, cancellationToken);

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.RemoveSourceAsync(sourceKey, cancellationToken);

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            inner.RebuildAsync(cancellationToken);

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            inner.GetDiagnosticsAsync(cancellationToken);
    }

    private sealed class TestOptionsMonitor(ContentGuardOptions current) : IOptionsMonitor<ContentGuardOptions>
    {
        public ContentGuardOptions CurrentValue { get; } = current;
        public ContentGuardOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<ContentGuardOptions, string?> listener) => null;
    }
}
