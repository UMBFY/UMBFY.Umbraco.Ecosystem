using System.Collections.Immutable;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Realtime;
using Umbraco.Cms.Core.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Realtime;

public sealed class ContentGuardInvalidationTests
{
    [Fact]
    public async Task SuccessfulIndexSource_EmitsDependencyChanged()
    {
        var publisher = new TrackingPublisher();
        var store = new InMemoryDependencyIndexStore();
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);

        var key = Guid.NewGuid();
        var result = await index.IndexSourceAsync(
            new DependencyScanRequest(key, ImmutableArray<DependencyScanProperty>.Empty),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.DependencyChanged && e.SourceKey == key);
    }

    [Fact]
    public async Task FailedIndexSource_DoesNotEmitDependencyChanged()
    {
        var publisher = new TrackingPublisher();
        var store = new ThrowingStore();
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);

        var result = await index.IndexSourceAsync(
            new DependencyScanRequest(Guid.NewGuid(), ImmutableArray<DependencyScanProperty>.Empty),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.DoesNotContain(publisher.Events, e => e.Kind == ContentGuardChangeKind.DependencyChanged);
    }

    [Fact]
    public async Task Rebuild_EmitsRebuildingThenReady_WithoutPerSourceEvents()
    {
        var publisher = new TrackingPublisher();
        var store = new InMemoryDependencyIndexStore();
        var key = Guid.NewGuid();
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new FixedEnumerator(new DependencyScanRequest(key, ImmutableArray<DependencyScanProperty>.Empty)),
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);

        await index.RebuildAsync(CancellationToken.None);

        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexRebuilding);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexReady);
        Assert.DoesNotContain(publisher.Events, e => e.Kind == ContentGuardChangeKind.DependencyChanged);
    }

    [Fact]
    public async Task Bootstrap_EmitsInitializing_BeforeRebuild()
    {
        var publisher = new TrackingPublisher();
        var store = new InMemoryDependencyIndexStore();
        var index = new DependencyIndex(
            new NoOpEngine(),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance,
            invalidationPublisher: publisher);
        var bootstrap = new ContentGuardIndexBootstrap(
            NoOpContentGuardIndexSchemaInitializer.Instance,
            store,
            index,
            new FixedRunReadiness(),
            new FixedProbe(false),
            NullLogger<ContentGuardIndexBootstrap>.Instance,
            publisher);

        await bootstrap.RunAsync(CancellationToken.None);

        Assert.Equal(ContentGuardChangeKind.IndexInitializing, publisher.Events[0].Kind);
        Assert.Contains(publisher.Events, e => e.Kind == ContentGuardChangeKind.IndexReady);
    }

    [Fact]
    public void ChangedEvent_HasNoContentPayloadFields()
    {
        var evt = ContentGuardChangedEvent.Create(
            ContentGuardChangeKind.DependencyChanged,
            sourceKey: Guid.NewGuid());
        var json = System.Text.Json.JsonSerializer.Serialize(evt);
        Assert.DoesNotContain("displayName", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("property", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("@", json, StringComparison.Ordinal);
        Assert.Contains("eventId", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("kind", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Hub_RequiresBackOfficeAccess()
    {
        var attr = typeof(ContentGuardHub)
            .GetCustomAttributes(typeof(Microsoft.AspNetCore.Authorization.AuthorizeAttribute), true)
            .OfType<Microsoft.AspNetCore.Authorization.AuthorizeAttribute>()
            .Single();
        Assert.Equal("BackOfficeAccess", attr.Policy);
        Assert.Equal("/umbraco/contentGuardHub", ContentGuardConstants.HubPath);
    }

    private sealed class TrackingPublisher : IContentGuardInvalidationPublisher
    {
        public List<ContentGuardChangedEvent> Events { get; } = [];

        public Task PublishAsync(ContentGuardChangedEvent change, CancellationToken cancellationToken = default)
        {
            Events.Add(change);
            return Task.CompletedTask;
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

    private sealed class FixedEnumerator(DependencyScanRequest request) : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield return request;
        }
    }

    private sealed class FixedProbe(bool hasSources) : IContentGuardIndexableSiteProbe
    {
        public bool HasIndexableSources() => hasSources;
    }

    private sealed class ThrowingStore : IDependencyIndexStore
    {
        public Task ReplaceSourceEdgesAsync(
            Guid sourceKey,
            IReadOnlyList<IndexedDependencyEdge> edges,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task RemoveSourcesNotInAsync(
            IReadOnlyCollection<Guid> liveSourceKeys,
            CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetsAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourceAsync(
            Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourcesAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<PagedDependencyEdges> GetByTargetPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedDependencyEdges { Items = [], Total = 0, Skip = 0, Take = 0 });

        public Task<IReadOnlyList<Guid>> GetDistinctSourceKeysByTargetAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult(new PagedDependencyEdges { Items = [], Total = 0, Skip = 0, Take = 0 });

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new DependencyIndexDiagnostics
            {
                EdgeCount = 0,
                SourceCount = 0,
                LastRebuildCompletedUtc = null,
                LastSuccessfulIndexUtc = null,
                LastError = null,
                IsRebuilding = false,
                IsHealthy = false,
            });

        public Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private sealed class FixedRunReadiness : IContentGuardUmbracoHostReadiness
    {
        public global::Umbraco.Cms.Core.RuntimeLevel Level => global::Umbraco.Cms.Core.RuntimeLevel.Run;
        public bool IsReadyForPackageInitialization => true;
    }
}
