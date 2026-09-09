using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Realtime;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class RebuildProgressTests
{
    private static readonly Guid SourceA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SourceB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public async Task Rebuild_PersistsProgress_AndEmitsBatchedIndexProgress()
    {
        var store = new InMemoryDependencyIndexStore();
        var publisher = new TrackingPublisher();
        var requests = Enumerable.Range(0, 60)
            .Select(i => Request(Guid.Parse($"33333333-3333-3333-3333-{i:D12}"), Target))
            .ToArray();
        var index = CreateIndex(store, new FixedBatchEnumerator(requests), publisher);

        var result = await index.RebuildAsync();

        Assert.Equal(60, result.SourcesScanned);
        Assert.True(result.SourcesFailed == 0);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexRebuilding);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexProgress);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexReady);

        // Batch size 50 → one mid-progress at 50, plus final tick at 60.
        var progressEvents = publisher.Events.Where(e => e.Kind == ContentGuardChangeKind.IndexProgress).ToList();
        Assert.True(progressEvents.Count >= 2);
        Assert.True(progressEvents.Count < requests.Length, "Must not emit per-source progress events");
        Assert.Equal(50, progressEvents[0].Index?.ProcessedSources);
        Assert.Equal(60, progressEvents[0].Index?.TotalSources);
        Assert.Equal(60, progressEvents[^1].Index?.ProcessedSources);

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.False(diagnostics.IsRebuilding);
        Assert.Null(diagnostics.RebuildProcessedSources);
        Assert.Null(diagnostics.RebuildStartedUtc);
    }

    [Fact]
    public async Task Rebuild_WhileRunning_ExposesProcessedAndTotal()
    {
        var store = new InMemoryDependencyIndexStore();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var requests = Enumerable.Range(0, 55)
            .Select(i => Request(Guid.Parse($"44444444-4444-4444-4444-{i:D12}"), Target))
            .ToArray();
        var enumerator = new GatedEnumerator(requests, releaseAfter: 50, gate);
        var index = CreateIndex(store, enumerator, new TrackingPublisher());

        var rebuild = index.RebuildAsync();
        await gate.Task.WaitAsync(TimeSpan.FromSeconds(5));

        var mid = await index.GetDiagnosticsAsync();
        Assert.True(mid.IsRebuilding);
        Assert.NotNull(mid.RebuildStartedUtc);
        Assert.Equal(50, mid.RebuildProcessedSources);
        Assert.Equal(55, mid.RebuildTotalSources);

        enumerator.Release();
        await rebuild;

        var done = await index.GetDiagnosticsAsync();
        Assert.True(done.IsHealthy);
        Assert.False(done.IsRebuilding);
    }

    [Fact]
    public async Task Rebuild_Failure_ClearsProgress_AndEmitsIndexFailed()
    {
        var store = new InMemoryDependencyIndexStore();
        var publisher = new TrackingPublisher();
        var engine = new ThrowingEngine();
        var index = new DependencyIndex(
            engine,
            store,
            new FixedBatchEnumerator([Request(SourceA, Target), Request(SourceB, Target)]),
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);

        await index.RebuildAsync();

        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexFailed);
        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.False(diagnostics.IsHealthy);
        Assert.Null(diagnostics.RebuildProcessedSources);
        Assert.Contains("RebuildIncomplete", diagnostics.LastError ?? string.Empty, StringComparison.Ordinal);
    }

    private static DependencyIndex CreateIndex(
        InMemoryDependencyIndexStore store,
        IDependencyIndexContentEnumerator enumerator,
        IContentGuardInvalidationPublisher publisher) =>
        new(
            new DependencyEngine(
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
                NullLogger<DependencyEngine>.Instance),
            store,
            enumerator,
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);

    private static DependencyScanRequest Request(Guid source, Guid target) =>
        new(
            source,
            [
                new DependencyScanProperty(
                    "cta",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [new DependencyScanValue(null, target.ToString("D"))]),
            ]);

    private sealed class TrackingPublisher : IContentGuardInvalidationPublisher
    {
        public List<ContentGuardChangedEvent> Events { get; } = [];

        public Task PublishAsync(ContentGuardChangedEvent change, CancellationToken cancellationToken = default)
        {
            Events.Add(change);
            return Task.CompletedTask;
        }
    }

    private sealed class FixedBatchEnumerator(IReadOnlyList<DependencyScanRequest> requests)
        : IDependencyIndexContentEnumerator
    {
        public IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            CancellationToken cancellationToken = default) =>
            EnumerateCore(cancellationToken);

        public Task<long?> TryEstimateTotalAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<long?>(requests.Count);

        private async IAsyncEnumerable<DependencyScanRequest> EnumerateCore(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Yield();
                yield return request;
            }
        }
    }

    private sealed class GatedEnumerator(
        IReadOnlyList<DependencyScanRequest> requests,
        int releaseAfter,
        TaskCompletionSource gate) : IDependencyIndexContentEnumerator
    {
        private readonly TaskCompletionSource _continue =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _continue.TrySetResult();

        public Task<long?> TryEstimateTotalAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<long?>(requests.Count);

        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var count = 0;
            foreach (var request in requests)
            {
                cancellationToken.ThrowIfCancellationRequested();
                count++;
                yield return request;
                if (count == releaseAfter)
                {
                    gate.TrySetResult();
                    await _continue.Task.WaitAsync(cancellationToken);
                }
            }
        }
    }

    private sealed class ThrowingEngine : IDependencyEngine
    {
        public DependencyResult AnalyzeContent(IContent content) =>
            throw new InvalidOperationException("boom");

        public DependencyResult Analyze(DependencyScanRequest request) =>
            throw new InvalidOperationException("boom");
    }
}
