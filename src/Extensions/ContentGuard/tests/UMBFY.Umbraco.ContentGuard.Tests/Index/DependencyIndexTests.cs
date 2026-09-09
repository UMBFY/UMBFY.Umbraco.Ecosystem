using System.Runtime.CompilerServices;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class DependencyIndexTests
{
    private static readonly Guid SourceA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TargetA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TargetB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid MediaTarget = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");

    private static DependencyIndex CreateIndex(
        InMemoryDependencyIndexStore? store = null,
        IDependencyIndexContentEnumerator? enumerator = null,
        IDependencyEngine? engine = null)
    {
        store ??= new InMemoryDependencyIndexStore();
        engine ??= new DependencyEngine(
            [
                new ContentPickerScanner(),
                new MultiNodeTreePickerScanner(),
                new MultiUrlPickerScanner(),
                new MediaPickerScanner(),
                new BlockListScanner(),
                new BlockGridScanner(),
                new RichTextScanner(),
            ],
            new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance);

        return new DependencyIndex(
            engine,
            store,
            enumerator ?? new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);
    }

    [Fact]
    public async Task Index_IsEmptyInitially()
    {
        var diagnostics = await CreateIndex().GetDiagnosticsAsync();
        Assert.Equal(0, diagnostics.EdgeCount);
        Assert.Equal(0, diagnostics.SourceCount);
    }

    [Fact]
    public async Task IndexingOneSource_PersistsDependency()
    {
        var index = CreateIndex();
        var update = await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        Assert.True(update.Succeeded);
        Assert.Equal(1, update.EdgesWritten);
        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task MultipleDependencies_Persist()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(
            SourceA,
            Property("related", Constants.PropertyEditors.Aliases.MultiNodeTreePicker, $"{TargetA},{TargetB}")));
        Assert.Equal(2, (await index.GetDependenciesFromAsync(SourceA)).Count);
    }

    [Fact]
    public async Task ReverseLookup_ByTarget_Works()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        await index.IndexSourceAsync(Request(SourceB, Picker("cta", TargetA)));
        var dependents = await index.GetDependentsOfAsync(TargetA);
        Assert.Equal(2, dependents.Count);
    }

    [Fact]
    public async Task Lookup_BySource_Works()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        await index.IndexSourceAsync(Request(SourceB, Picker("cta", TargetB)));
        Assert.Equal(TargetA, (await index.GetDependenciesFromAsync(SourceA)).Single().TargetKey);
    }

    [Fact]
    public async Task ExactDuplicateEdge_DoesNotDuplicate()
    {
        var index = CreateIndex();
        var edge = Edge(SourceA, "cta", TargetA);
        await index.ReplaceSourceDependenciesAsync(SourceA, [edge, edge]);
        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task SameTargetViaTwoPaths_RemainsTwoEdges()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("heroCta", TargetA), Picker("footerCta", TargetA)));
        Assert.Equal(2, (await index.GetDependenciesFromAsync(SourceA)).Count);
    }

    [Fact]
    public async Task SourceReindex_ReplacesStaleEdge()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetB)));
        Assert.Equal(TargetB, (await index.GetDependenciesFromAsync(SourceA)).Single().TargetKey);
        Assert.Empty(await index.GetDependentsOfAsync(TargetA));
    }

    [Fact]
    public async Task SourceWithAllReferencesRemoved_EndsWithZeroOutboundEdges()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        await index.IndexSourceAsync(Request(SourceA, Property("title", "Umbraco.TextBox", "Hello")));
        Assert.Empty(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task CultureSpecificEdges_RemainDistinguishable()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(new DependencyScanRequest(
            SourceA,
            [
                new DependencyScanProperty(
                    "cta",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [
                        new DependencyScanValue("en-US", TargetA.ToString()),
                        new DependencyScanValue("da-DK", TargetB.ToString()),
                    ],
                    VariesByCulture: true),
            ]));

        var deps = await index.GetDependenciesFromAsync(SourceA);
        Assert.Equal(2, deps.Count);
        Assert.Contains(deps, d => d.Culture == "en-US" && d.TargetKey == TargetA);
        Assert.Contains(deps, d => d.Culture == "da-DK" && d.TargetKey == TargetB);
    }

    [Fact]
    public void SegmentHandling_IsPreservedInEdgeIdentity()
    {
        var withSegment = Edge(SourceA, "cta", TargetA, segment: "mobile");
        var withoutSegment = Edge(SourceA, "cta", TargetA);
        Assert.NotEqual(withSegment.EdgeKey, withoutSegment.EdgeKey);
        Assert.Equal("mobile", withSegment.Segment);
    }

    [Fact]
    public async Task ContentAndMediaTargets_RemainDistinct()
    {
        var index = CreateIndex();
        var mediaJson = System.Text.Json.JsonSerializer.Serialize(new[] { new { mediaKey = MediaTarget.ToString() } });
        await index.IndexSourceAsync(Request(
            SourceA,
            Picker("page", TargetA),
            Property("image", Constants.PropertyEditors.Aliases.MediaPicker3, mediaJson)));

        var deps = await index.GetDependenciesFromAsync(SourceA);
        Assert.Contains(deps, d => d.TargetKind == DependencyTargetKind.Content);
        Assert.Contains(deps, d => d.TargetKind == DependencyTargetKind.Media);
    }

    [Fact]
    public async Task RemovingSource_RemovesOutboundEdges()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        await index.RemoveSourceAsync(SourceA);
        Assert.Empty(await index.GetDependenciesFromAsync(SourceA));
        Assert.Empty(await index.GetDependentsOfAsync(TargetA));
    }

    [Fact]
    public async Task TargetRemoval_DoesNotClearInboundEdges()
    {
        var index = CreateIndex();
        await index.IndexSourceAsync(Request(SourceA, Picker("cta", TargetA)));
        Assert.Null(typeof(IDependencyIndex).GetMethod("RemoveTargetAsync"));
        Assert.Single(await index.GetDependentsOfAsync(TargetA));
    }

    [Fact]
    public async Task RepeatedIndexing_IsIdempotent()
    {
        var index = CreateIndex();
        var request = Request(SourceA, Picker("cta", TargetA));
        await index.IndexSourceAsync(request);
        await index.IndexSourceAsync(request);
        Assert.Equal(1, (await index.GetDiagnosticsAsync()).EdgeCount);
    }

    [Fact]
    public async Task ConcurrentSourceReplacement_DoesNotCreateMixedPermanentState()
    {
        var index = CreateIndex();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(async i =>
        {
            var target = i % 2 == 0 ? TargetA : TargetB;
            await index.IndexSourceAsync(Request(SourceA, Picker("cta", target)));
        }));

        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
    }

    [Fact]
    public async Task Rebuild_IndexesMultipleItems_AndRemovesStaleSources()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.ReplaceSourceEdgesAsync(SourceB, [Edge(SourceB, "old", TargetA)]);

        var index = CreateIndex(store, new FixedEnumerator([Request(SourceA, Picker("cta", TargetB))]));
        var rebuild = await index.RebuildAsync();

        Assert.Equal(1, rebuild.SourcesScanned);
        Assert.Equal(1, rebuild.SourcesIndexed);
        Assert.Empty(await index.GetDependenciesFromAsync(SourceB));
        Assert.Single(await index.GetDependenciesFromAsync(SourceA));
        Assert.NotNull((await index.GetDiagnosticsAsync()).LastRebuildCompletedUtc);
    }

    [Fact]
    public async Task Rebuild_ContinuesAfterRecoverableItemFailure()
    {
        var store = new InMemoryDependencyIndexStore();
        var failingEngine = new FailingEngine(SourceA);
        var index = CreateIndex(
            store,
            new FixedEnumerator([
                Request(SourceA, Picker("cta", TargetA)),
                Request(SourceB, Picker("cta", TargetB)),
            ]),
            failingEngine);

        var rebuild = await index.RebuildAsync();
        Assert.Equal(2, rebuild.SourcesScanned);
        Assert.Equal(1, rebuild.SourcesFailed);
        Assert.Equal(1, rebuild.SourcesIndexed);
        Assert.Single(await index.GetDependenciesFromAsync(SourceB));

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsHealthy);
        Assert.False(diagnostics.IsRebuilding);
        Assert.StartsWith("RebuildIncomplete", diagnostics.LastError);
    }

    [Fact]
    public async Task Rebuild_Cancellation_ClearsInProgressAndMarksUnhealthy()
    {
        var store = new InMemoryDependencyIndexStore();
        var cts = new CancellationTokenSource();
        var index = CreateIndex(store, enumerator: new CancellingEnumerator(cts));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => index.RebuildAsync(cts.Token));

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsRebuilding);
        Assert.False(diagnostics.IsHealthy);
        Assert.Equal("RebuildCancelled", diagnostics.LastError);
    }

    [Fact]
    public async Task Rebuild_Cancellation_Propagates()
    {
        var cts = new CancellationTokenSource();
        var index = CreateIndex(enumerator: new CancellingEnumerator(cts));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => index.RebuildAsync(cts.Token));
    }

    [Fact]
    public async Task GetDiagnostics_ClearsStaleRebuildFlag_WhenNoRebuildOwner()
    {
        var store = new InMemoryDependencyIndexStore();
        await store.SetMetaAsync(ContentGuardIndexConstants.MetaRebuildInProgress, "1");
        var index = CreateIndex(store);

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsRebuilding);
        Assert.False(diagnostics.IsHealthy);
        Assert.Equal("RebuildInterrupted", diagnostics.LastError);
    }

    [Fact]
    public async Task OverlappingRebuilds_AreSerialized()
    {
        var store = new InMemoryDependencyIndexStore();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var enumerator = new GatedEnumerator(gate, started, Request(SourceA, Picker("cta", TargetA)));
        var index = CreateIndex(store, enumerator);

        var first = index.RebuildAsync();
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var secondStarted = false;
        var second = Task.Run(async () =>
        {
            secondStarted = true;
            await index.RebuildAsync();
        });

        await Task.Delay(50);
        Assert.True(secondStarted);
        // Second must still be waiting on the rebuild gate while first holds it.
        Assert.False(second.IsCompleted);

        gate.SetResult();
        await first;
        await second;

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.False(diagnostics.IsRebuilding);
    }

    [Fact]
    public void EdgeIdentity_IsDeterministic()
    {
        var a = DependencyEdgeIdentity.Compute(SourceA, "cta", "en-US", null, "cta", TargetA, DependencyTargetKind.Content, DependencyType.ContentReference);
        var b = DependencyEdgeIdentity.Compute(SourceA, "cta", "en-US", null, "cta", TargetA, DependencyTargetKind.Content, DependencyType.ContentReference);
        Assert.Equal(a, b);
        Assert.NotEqual(
            a,
            DependencyEdgeIdentity.Compute(SourceA, "cta", "da-DK", null, "cta", TargetA, DependencyTargetKind.Content, DependencyType.ContentReference));
    }

    [Fact]
    public void MigrationPlan_IsSafeAndPackageScoped()
    {
        var plan = new ContentGuardPackageMigrationPlan();
        Assert.Equal(ContentGuardConstants.PackageId, plan.PackageId);
        Assert.Contains("content-guard-index-v1", plan.FinalState, StringComparison.Ordinal);
        Assert.True(typeof(CreateContentGuardIndexTables).IsSubclassOf(typeof(global::Umbraco.Cms.Infrastructure.Migrations.AsyncMigrationBase)));
    }

    [Fact]
    public void Schema_DefinesSourceAndTargetIndexes_AndUniqueEdgeKey()
    {
        Assert.Equal(
            ContentGuardIndexConstants.DependencyTableName,
            typeof(DependencyEdgeDto).GetCustomAttributes(typeof(NPoco.TableNameAttribute), false)
                .Cast<NPoco.TableNameAttribute>().Single().Value);

        var edgeKeyIndex = typeof(DependencyEdgeDto).GetProperty(nameof(DependencyEdgeDto.EdgeKey))!
            .GetCustomAttributes(typeof(IndexAttribute), false).Cast<IndexAttribute>().Single();
        Assert.Equal(IndexTypes.UniqueNonClustered, edgeKeyIndex.IndexType);

        var sourceIndex = typeof(DependencyEdgeDto).GetProperty(nameof(DependencyEdgeDto.SourceKey))!
            .GetCustomAttributes(typeof(IndexAttribute), false).Cast<IndexAttribute>().Single();
        Assert.Equal(IndexTypes.NonClustered, sourceIndex.IndexType);

        var targetIndex = typeof(DependencyEdgeDto).GetProperty(nameof(DependencyEdgeDto.TargetKey))!
            .GetCustomAttributes(typeof(IndexAttribute), false).Cast<IndexAttribute>().Single();
        Assert.Equal(IndexTypes.NonClustered, targetIndex.IndexType);
    }

    [Fact]
    public void SourceQuery_UsesSourceKeyPredicate_NotFullScanPattern()
    {
        var source = File.ReadAllText(Path.Combine(
            FindRepoRoot(),
            "src/Extensions/ContentGuard/UMBFY.Umbraco.ContentGuard/Dependencies/Index/Persistence/NPocoDependencyIndexStore.cs"));
        Assert.Contains("WHERE sourceKey = @0", source, StringComparison.Ordinal);
        Assert.Contains("WHERE targetKey = @0", source, StringComparison.Ordinal);
        Assert.DoesNotContain("SELECT * FROM umbfyContentGuardDependency\"", source, StringComparison.Ordinal);
    }

    private static DependencyScanRequest Request(Guid source, params DependencyScanProperty[] properties) =>
        new(source, properties);

    private static DependencyScanProperty Picker(string alias, Guid target) =>
        Property(alias, Constants.PropertyEditors.Aliases.ContentPicker, target.ToString());

    private static DependencyScanProperty Property(string alias, string editor, object? value) =>
        new(alias, editor, [new DependencyScanValue(null, value)]);

    private static IndexedDependencyEdge Edge(Guid source, string property, Guid target, string? segment = null) =>
        IndexedDependencyEdge.From(
            new ContentDependency(
                new DependencySource(source, property, Segment: segment),
                new DependencyTarget(target, DependencyTargetKind.Content),
                DependencyType.ContentReference,
                DependencyPath.Empty.Append(property),
                "test"),
            DateTimeOffset.UtcNow);

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
                return dir.FullName;
            dir = dir.Parent;
        }

        throw new InvalidOperationException("Repo root not found.");
    }

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class FixedEnumerator(DependencyScanRequest[] requests) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();
                yield return request;
                await Task.Yield();
            }
        }
    }

    private sealed class CancellingEnumerator(CancellationTokenSource cts) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            cts.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield break;
        }
    }

    private sealed class GatedEnumerator(
        TaskCompletionSource gate,
        TaskCompletionSource started,
        DependencyScanRequest request) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            started.TrySetResult();
            await gate.Task.WaitAsync(cancellationToken);
            yield return request;
        }
    }

    private sealed class FailingEngine(Guid failingSource) : IDependencyEngine
    {
        private readonly DependencyEngine _inner = new(
            [new ContentPickerScanner()],
            new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance);

        public DependencyResult AnalyzeContent(global::Umbraco.Cms.Core.Models.IContent content) =>
            throw new NotSupportedException();

        public DependencyResult Analyze(DependencyScanRequest request)
        {
            if (request.ContentKey == failingSource)
                throw new InvalidOperationException("Simulated scan failure");
            return _inner.Analyze(request);
        }
    }
}
