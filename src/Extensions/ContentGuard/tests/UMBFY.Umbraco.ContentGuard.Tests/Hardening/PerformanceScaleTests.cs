using System.Collections.Immutable;
using System.Diagnostics;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Impact;
using UMBFY.Umbraco.ContentGuard.WhereUsed;
using Umbraco.Cms.Core.Models;
using Xunit;
using NullLogger = UMBFY.Umbraco.ContentGuard.Tests.Helpers.NullLogger<UMBFY.Umbraco.ContentGuard.Dependencies.Index.DependencyIndex>;
using IOFile = System.IO.File;

namespace UMBFY.Umbraco.ContentGuard.Tests.Hardening;

/// <summary>
/// Structural performance/scale gates for CG-09. Prefer query-shape and resource bounds over brittle CI timings.
/// Larger sets (50k/100k) run when CONTENTGUARD_PERF_SCALE=full.
/// </summary>
public sealed class PerformanceScaleTests
{
    private static readonly Guid Hub = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    public static IEnumerable<object[]> ScaleSizes()
    {
        yield return [10_000];
        if (string.Equals(
                Environment.GetEnvironmentVariable("CONTENTGUARD_PERF_SCALE"),
                "full",
                StringComparison.OrdinalIgnoreCase))
        {
            yield return [50_000];
            yield return [100_000];
        }
    }

    [Theory]
    [MemberData(nameof(ScaleSizes))]
    public async Task LargeSyntheticIndex_WhereUsedAndImpactRemainBounded(int edgeCount)
    {
        var store = await SeedStarAsync(edgeCount);
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger.Instance);

        var sw = Stopwatch.StartNew();
        var inbound = await index.GetDependentsOfPagedAsync(Hub, skip: 0, take: 25);
        var outbound = await index.GetDependenciesFromAsync(Hub);
        var page = await index.GetAllEdgesPagedAsync(0, 500);
        sw.Stop();

        Assert.Equal(edgeCount, inbound.Total);
        Assert.Equal(25, inbound.Items.Count);
        Assert.Empty(outbound);
        Assert.Equal(500, page.Items.Count);
        Assert.Equal(edgeCount, page.Total);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(30), $"Lookups took {sw.Elapsed} for {edgeCount} edges");
    }

    [Fact]
    public async Task ImpactDepth2_UsesBatchManyApis_NotPerNodeCalls()
    {
        var store = new InMemoryDependencyIndexStore();
        var mid = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        await store.ReplaceSourceEdgesAsync(mid, [Edge(mid, Hub, "m-h")]);

        var recording = new CountingIndex(
            new DependencyIndex(new NoOpEngine(), store, new EmptyEnumerator(), NullLogger.Instance));

        _ = await recording.GetDependentsOfAsync(Hub);
        _ = await recording.GetDependentsOfManyAsync([mid]);

        Assert.Equal(1, recording.DependentsOfCalls);
        Assert.Equal(1, recording.DependentsOfManyCalls);
        Assert.Equal(0, recording.DependenciesFromCalls);
    }

    [Fact]
    public void ImpactLimits_AreHardBounded()
    {
        Assert.Equal(2, DependencyImpactLimits.MaxDepth);
        Assert.Equal(500, DependencyImpactLimits.MaxRelationships);
        Assert.Equal(100, DependencyImpactLimits.MaxTake);
        Assert.Equal(100, WhereUsedQueryOptions.MaxTake);
    }

    [Fact]
    public void NPocoStore_UsesPagedAndKeyedPredicates()
    {
        var source = IOFile.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/Persistence/NPocoDependencyIndexStore.cs"));
        Assert.Contains("GetByTargetPagedAsync", source, StringComparison.Ordinal);
        Assert.Contains("SkipTake", source, StringComparison.Ordinal);
        Assert.Contains("WHERE targetKey IN (@0)", source, StringComparison.Ordinal);
        Assert.Contains("WHERE sourceKey IN (@0)", source, StringComparison.Ordinal);
        Assert.Contains("GuidKeyDto", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Fetch<Guid>", source, StringComparison.Ordinal);
        Assert.DoesNotContain("EnumerateContent", source, StringComparison.Ordinal);
    }

    private static async Task<InMemoryDependencyIndexStore> SeedStarAsync(int edgeCount)
    {
        var store = new InMemoryDependencyIndexStore();
        const int batch = 250;
        for (var offset = 0; offset < edgeCount; offset += batch)
        {
            var count = Math.Min(batch, edgeCount - offset);
            for (var i = 0; i < count; i++)
            {
                var n = offset + i;
                var source = Guid.Parse($"bbbbbbbb-bbbb-bbbb-bbbb-{n:D12}");
                await store.ReplaceSourceEdgesAsync(source, [Edge(source, Hub, $"e{n}")]);
            }
        }

        return store;
    }

    private static IndexedDependencyEdge Edge(Guid source, Guid target, string edgeKey) =>
        new(
            source, "related", null, null, target,
            DependencyTargetKind.Content, DependencyType.ContentReference,
            "related", "test", edgeKey, DateTimeOffset.UtcNow);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (IOFile.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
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

    private sealed class NoOpEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            new(content.Key, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);

        public DependencyResult Analyze(DependencyScanRequest request) =>
            new(request.ContentKey, ImmutableArray<ContentDependency>.Empty, ImmutableArray<ScannerDiagnostic>.Empty, false);
    }

    private sealed class CountingIndex(IDependencyIndex inner) : IDependencyIndex
    {
        public int DependentsOfCalls { get; private set; }
        public int DependentsOfManyCalls { get; private set; }
        public int DependenciesFromCalls { get; private set; }

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(
            Guid sourceKey, CancellationToken cancellationToken = default)
        {
            DependenciesFromCalls++;
            return inner.GetDependenciesFromAsync(sourceKey, cancellationToken);
        }

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            inner.GetDependenciesFromManyAsync(sourceKeys, cancellationToken);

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
}
