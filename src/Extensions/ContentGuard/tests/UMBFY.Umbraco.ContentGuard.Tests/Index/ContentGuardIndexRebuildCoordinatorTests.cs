using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class ContentGuardIndexRebuildCoordinatorTests
{
    [Fact]
    public async Task RequestRebuild_Accepted_ThenAlreadyRunning()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = CreateIndex(store, delayMs: 200);
        await using var provider = BuildProvider(index);
        var lifetime = new TestHostLifetime();
        var coordinator = new ContentGuardIndexRebuildCoordinator(
            provider.GetRequiredService<IServiceScopeFactory>(),
            index,
            lifetime,
            NullLogger<ContentGuardIndexRebuildCoordinator>.Instance);

        var first = await coordinator.RequestRebuildAsync();
        Assert.Equal(ContentGuardIndexRebuildAcceptance.Accepted, first.Acceptance);
        Assert.True(first.IsRebuilding);

        var second = await coordinator.RequestRebuildAsync();
        Assert.Equal(ContentGuardIndexRebuildAcceptance.AlreadyRunning, second.Acceptance);
        Assert.True(second.IsRebuilding);

        await WaitForAsync(async () => !(await coordinator.GetStatusAsync()).IsRebuilding, TimeSpan.FromSeconds(5));
        var status = await coordinator.GetStatusAsync();
        Assert.True(status.IsHealthy);
        Assert.NotNull(status.LastRebuildCompletedUtc);
        Assert.NotNull(status.LastSuccessfulIndexUtc);
        Assert.Null(status.LastErrorSummary);
        lifetime.Stop();
    }

    [Fact]
    public async Task EmptyRebuild_SetsLastSuccessfulIndexUtc()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = CreateIndex(store, delayMs: 0);
        var result = await index.RebuildAsync();
        Assert.Equal(0, result.SourcesScanned);

        var diagnostics = await index.GetDiagnosticsAsync();
        Assert.True(diagnostics.IsHealthy);
        Assert.NotNull(diagnostics.LastRebuildCompletedUtc);
        Assert.NotNull(diagnostics.LastSuccessfulIndexUtc);
    }

    [Fact]
    public void ErrorSummaries_AreSafe()
    {
        Assert.Equal(
            "Rebuild completed with some source failures.",
            ContentGuardIndexErrorSummaries.ToSafeSummary("RebuildIncomplete:3"));
        Assert.Equal(
            "Dependency index rebuild found no sources even though the site has content or media. Rebuild again or check logs.",
            ContentGuardIndexErrorSummaries.ToSafeSummary("RebuildEmptyOnPopulatedSite"));
        Assert.Equal(
            "Dependency index reported an error.",
            ContentGuardIndexErrorSummaries.ToSafeSummary("Unexpected:secret"));
        Assert.Null(ContentGuardIndexErrorSummaries.ToSafeSummary(null));
    }

    private static DependencyIndex CreateIndex(InMemoryDependencyIndexStore store, int delayMs)
    {
        var enumerator = delayMs <= 0
            ? (IDependencyIndexContentEnumerator)new EmptyEnumerator()
            : new SlowEmptyEnumerator(delayMs);
        return new DependencyIndex(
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
            NullLogger<DependencyIndex>.Instance);
    }

    private static ServiceProvider BuildProvider(IDependencyIndex index)
    {
        var services = new ServiceCollection();
        services.AddSingleton(index);
        return services.BuildServiceProvider();
    }

    private static async Task WaitForAsync(Func<Task<bool>> condition, TimeSpan timeout)
    {
        var start = DateTime.UtcNow;
        while (!await condition())
        {
            if (DateTime.UtcNow - start > timeout)
                throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(50);
        }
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

    private sealed class SlowEmptyEnumerator(int delayMs) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.Delay(delayMs, cancellationToken);
            yield break;
        }
    }

    private sealed class TestHostLifetime : IHostApplicationLifetime
    {
        private readonly CancellationTokenSource _stopping = new();
        private readonly CancellationTokenSource _stopped = new();

        public CancellationToken ApplicationStarted => CancellationToken.None;
        public CancellationToken ApplicationStopping => _stopping.Token;
        public CancellationToken ApplicationStopped => _stopped.Token;
        public void StopApplication() => Stop();
        public void Stop()
        {
            _stopping.Cancel();
            _stopped.Cancel();
        }
    }
}
