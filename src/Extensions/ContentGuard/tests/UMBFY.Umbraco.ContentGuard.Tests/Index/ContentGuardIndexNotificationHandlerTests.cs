using System.Reflection;
using System.Runtime.CompilerServices;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Index;

public sealed class ContentGuardIndexNotificationHandlerTests
{
    private static readonly Guid Source = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public void Handlers_ImplementExpectedNotificationContracts()
    {
        Assert.Contains(typeof(INotificationAsyncHandler<ContentSavedNotification>), typeof(ContentGuardContentSavedIndexHandler).GetInterfaces());
        Assert.Contains(typeof(INotificationAsyncHandler<MediaSavedNotification>), typeof(ContentGuardMediaSavedIndexHandler).GetInterfaces());
        Assert.Contains(typeof(INotificationAsyncHandler<ContentMovedToRecycleBinNotification>), typeof(ContentGuardContentMovedToRecycleBinIndexHandler).GetInterfaces());
        Assert.Contains(typeof(INotificationAsyncHandler<ContentDeletedNotification>), typeof(ContentGuardContentDeletedIndexHandler).GetInterfaces());
        Assert.Contains(typeof(INotificationAsyncHandler<MediaDeletedNotification>), typeof(ContentGuardMediaDeletedIndexHandler).GetInterfaces());
    }

    [Fact]
    public async Task ContentSaved_IndexesOutboundDependencies()
    {
        var capturing = new CapturingIndex(CreateIndex(new InMemoryDependencyIndexStore()));
        var handler = new ContentGuardContentSavedIndexHandler(capturing, NullLogger<ContentGuardContentSavedIndexHandler>.Instance);
        var content = ContentStub.Create(Source);
        await handler.HandleAsync(new ContentSavedNotification(content, new EventMessages()), CancellationToken.None);
        Assert.Contains(Source, capturing.IndexedKeys);
    }

    [Fact]
    public async Task ContentDeleted_RemovesOutboundEdges()
    {
        var store = new InMemoryDependencyIndexStore();
        var index = CreateIndex(store);
        await index.IndexSourceAsync(new DependencyScanRequest(
            Source,
            [
                new DependencyScanProperty(
                    "cta",
                    Constants.PropertyEditors.Aliases.ContentPicker,
                    [new DependencyScanValue(null, Target.ToString())]),
            ]));

        var handler = new ContentGuardContentDeletedIndexHandler(index, NullLogger<ContentGuardContentDeletedIndexHandler>.Instance);
        await handler.HandleAsync(new ContentDeletedNotification(ContentStub.Create(Source), new EventMessages()), CancellationToken.None);
        Assert.Empty(await index.GetDependenciesFromAsync(Source));
    }

    private static DependencyIndex CreateIndex(InMemoryDependencyIndexStore store) =>
        new(
            new DependencyEngine([new ContentPickerScanner()], new TestElementPropertySchema(), NullLogger<DependencyEngine>.Instance),
            store,
            new EmptyEnumerator(),
            NullLogger<DependencyIndex>.Instance);

    private sealed class EmptyEnumerator : IDependencyIndexContentEnumerator
    {
        public async IAsyncEnumerable<DependencyScanRequest> EnumerateAsync(
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class CapturingIndex(IDependencyIndex inner) : IDependencyIndex
    {
        public List<Guid> IndexedKeys { get; } = [];

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.GetDependenciesFromAsync(sourceKey, cancellationToken);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(Guid targetKey, CancellationToken cancellationToken = default) =>
            inner.GetDependentsOfAsync(targetKey, cancellationToken);

        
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
            CancellationToken cancellationToken = default) =>
            inner.GetDependentsOfPagedAsync(targetKey, skip, take, sourceKeys, cancellationToken);

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey,
            CancellationToken cancellationToken = default) =>
            inner.GetDistinctDependentSourceKeysAsync(targetKey, cancellationToken);

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip,
            int take,
            CancellationToken cancellationToken = default) =>
            inner.GetAllEdgesPagedAsync(skip, take, cancellationToken);

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(IContentBase content, CancellationToken cancellationToken = default)
        {
            IndexedKeys.Add(content.Key);
            return Task.FromResult(DependencyIndexUpdateResult.Success(0));
        }

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            inner.IndexSourceAsync(request, cancellationToken);

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges, CancellationToken cancellationToken = default) =>
            inner.ReplaceSourceDependenciesAsync(sourceKey, edges, cancellationToken);

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            inner.RemoveSourceAsync(sourceKey, cancellationToken);

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            inner.RebuildAsync(cancellationToken);

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            inner.GetDiagnosticsAsync(cancellationToken);
    }

    private class ContentStub : DispatchProxy
    {
        private Guid _key;

        public static IContent Create(Guid key)
        {
            var proxy = DispatchProxy.Create<IContent, ContentStub>();
            var stub = (ContentStub)(object)proxy;
            stub._key = key;
            return proxy;
        }

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is null)
                return null;

            if (targetMethod.Name is "get_Key")
                return _key;

            if (targetMethod.Name is "get_Properties")
                return new PropertyCollection();

            var type = targetMethod.ReturnType;
            if (type == typeof(void))
                return null;
            if (type.IsValueType)
                return Activator.CreateInstance(type);
            return null;
        }
    }
}
