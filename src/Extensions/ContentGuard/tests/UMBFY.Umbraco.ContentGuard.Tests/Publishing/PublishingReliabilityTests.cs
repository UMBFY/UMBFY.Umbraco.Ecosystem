using System.Reflection;
using UMBFY.Umbraco.ContentGuard.Dependencies.Engine;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index.Notifications;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Dependencies.Scanners;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using UMBFY.Umbraco.ContentGuard.Tests.Helpers;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.Publishing;

/// <summary>
/// Cross-cutting publishing reliability: Multi URL null GUID scanning must not abort indexing,
/// index maintenance failures must not cancel publish, and Publish Guard remains fail-closed for policy.
/// </summary>
public sealed class PublishingReliabilityTests
{
    private static readonly Guid Source = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid Target = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");

    [Fact]
    public void MultiUrl_NullUnique_Does_Not_Abort_DependencyEngine_Analyze()
    {
        var engine = new DependencyEngine(
            [new MultiUrlPickerScanner()],
            new TestElementPropertySchema(),
            NullLogger<DependencyEngine>.Instance);

        var json = $$"""
            [
              { "unique": "{{Target}}" },
              { "unique": null },
              { "unique": "not-a-guid" }
            ]
            """;

        var result = engine.Analyze(new DependencyScanRequest(
            Source,
            [
                new DependencyScanProperty(
                    "links",
                    Constants.PropertyEditors.Aliases.MultiUrlPicker,
                    [new DependencyScanValue(null, json)]),
            ]));

        Assert.Single(result.Dependencies);
        Assert.Equal(Target, result.Dependencies[0].Target.Key);
        Assert.DoesNotContain(
            result.Diagnostics,
            d => d.Severity == DiagnosticSeverity.Error
                 && d.Message.Contains("Null", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task ContentSaved_IndexFailure_Does_Not_Throw_And_Retries_Once()
    {
        var failing = new FailThenSucceedIndex();
        var handler = new ContentGuardContentSavedIndexHandler(
            failing,
            NullLogger<ContentGuardContentSavedIndexHandler>.Instance);

        await handler.HandleAsync(
            new ContentSavedNotification(ContentStub.Create(Source), new EventMessages()),
            CancellationToken.None);

        Assert.Equal(2, failing.Attempts);
        Assert.True(failing.LastSucceeded);
    }

    [Fact]
    public async Task ContentSaved_ThrowingIndex_Does_Not_Propagate()
    {
        var handler = new ContentGuardContentSavedIndexHandler(
            new AlwaysThrowingIndex(),
            NullLogger<ContentGuardContentSavedIndexHandler>.Instance);

        var ex = await Record.ExceptionAsync(() =>
            handler.HandleAsync(
                new ContentSavedNotification(ContentStub.Create(Source), new EventMessages()),
                CancellationToken.None));

        Assert.Null(ex);
    }

    [Fact]
    public async Task PublishGuard_Allowed_Does_Not_Cancel_Publishing()
    {
        var content = KeyNameContent.Create(Source, "Home");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(allow: true)));
        var notification = new ContentPublishingNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.False(notification.Cancel);
    }

    [Fact]
    public async Task PublishGuard_Blocked_Cancels_Publishing()
    {
        var content = KeyNameContent.Create(Source, "Home");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(allow: false)));
        var notification = new ContentPublishingNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task BulkPublishing_Cancels_When_Any_Blocked()
    {
        var safe = KeyNameContent.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Safe");
        var blocked = KeyNameContent.Create(Guid.Parse("33333333-3333-3333-3333-333333333333"), "Blocked");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(key => key != blocked.Key)));
        var notification = new ContentPublishingNotification([safe, blocked], new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task ScheduledPublish_Path_Uses_ContentPublishingNotification()
    {
        // U17/U18 scheduled publish enters the same cancelable ContentPublishingNotification pipeline.
        Assert.Contains(
            typeof(ICancelableNotification),
            typeof(ContentPublishingNotification).GetInterfaces());

        var content = KeyNameContent.Create(Source, "Scheduled");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(allow: true)));
        var notification = new ContentPublishingNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.False(notification.Cancel);
    }

    [Fact]
    public async Task Multilingual_Publish_Uses_Culture_Agnostic_Guard_On_Notification()
    {
        // ContentPublishingNotification does not expose culture list in U17/U18; guard evaluates all outbound edges.
        var content = KeyNameContent.Create(Source, "Multi");
        var scripted = new ScriptedPublishGuard(allow: true);
        var handler = new PublishGuardContentPublishingHandler(CreateGuard(scripted));
        await handler.HandleAsync(new ContentPublishingNotification(content, new EventMessages()), CancellationToken.None);
        Assert.Single(scripted.CulturesPassed);
        Assert.Null(scripted.CulturesPassed[0]);
    }

    [Fact]
    public async Task PublishGuard_Unexpected_Throw_Fails_Closed_Without_Escaping_Handler()
    {
        var content = KeyNameContent.Create(Source, "Home");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ThrowingPublishGuard()));
        var notification = new ContentPublishingNotification(content, new EventMessages());

        var ex = await Record.ExceptionAsync(() =>
            handler.HandleAsync(notification, CancellationToken.None));

        Assert.Null(ex);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task ContentDeleted_RemoveFailure_Does_Not_Propagate()
    {
        var handler = new ContentGuardContentDeletedIndexHandler(
            new AlwaysThrowingIndex(),
            NullLogger<ContentGuardContentDeletedIndexHandler>.Instance);

        var ex = await Record.ExceptionAsync(() =>
            handler.HandleAsync(
                new ContentDeletedNotification(ContentStub.Create(Source), new EventMessages()),
                CancellationToken.None));

        Assert.Null(ex);
    }

    private static PublishGuardLifecycleGuard CreateGuard(IPublishGuardService publishGuard) =>
        new(publishGuard, new NullBackOfficeSecurityAccessor(), NullLogger<PublishGuardLifecycleGuard>.Instance);

    private sealed class ScriptedPublishGuard : IPublishGuardService
    {
        private readonly Func<Guid, bool> _allow;
        public List<IReadOnlyCollection<string>?> CulturesPassed { get; } = [];

        public ScriptedPublishGuard(bool allow) => _allow = _ => allow;
        public ScriptedPublishGuard(Func<Guid, bool> allow) => _allow = allow;

        public Task<PublishGuardTargetResult> EvaluateAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PublishGuardBulkResult> EvaluateManyAsync(
            IReadOnlyList<(Guid SourceKey, IReadOnlyCollection<string>? Cultures)> sources,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> TryConfirmAsync(
            Guid sourceKey,
            string fingerprint,
            string context,
            IUser user,
            IReadOnlyCollection<string>? culturesInScope,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> CanProceedWithPublishAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default)
        {
            CulturesPassed.Add(culturesInScope);
            return Task.FromResult(_allow(sourceKey));
        }
    }

    private sealed class ThrowingPublishGuard : IPublishGuardService
    {
        public Task<PublishGuardTargetResult> EvaluateAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<PublishGuardBulkResult> EvaluateManyAsync(
            IReadOnlyList<(Guid SourceKey, IReadOnlyCollection<string>? Cultures)> sources,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<bool> TryConfirmAsync(
            Guid sourceKey,
            string fingerprint,
            string context,
            IUser user,
            IReadOnlyCollection<string>? culturesInScope,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<bool> CanProceedWithPublishAsync(
            Guid sourceKey,
            IReadOnlyCollection<string>? culturesInScope,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("simulated Publish Guard failure");
    }

    private sealed class FailThenSucceedIndex : IDependencyIndex
    {
        public int Attempts { get; private set; }
        public bool LastSucceeded { get; private set; }

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content,
            CancellationToken cancellationToken = default)
        {
            Attempts++;
            if (Attempts == 1)
            {
                LastSucceeded = false;
                return Task.FromResult(DependencyIndexUpdateResult.Failed("IndexingFailure"));
            }

            LastSucceeded = true;
            return Task.FromResult(DependencyIndexUpdateResult.Success(0));
        }

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(EmptyPage(skip, take));

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            Task.FromResult(EmptyPage(skip, take));

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges, CancellationToken cancellationToken = default) =>
            Task.FromResult(DependencyIndexUpdateResult.Success(0));

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class AlwaysThrowingIndex : IDependencyIndex
    {
        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            IContentBase content, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index boom");

        public Task<DependencyIndexUpdateResult> IndexSourceAsync(
            DependencyScanRequest request, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("index boom");

        public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("remove boom");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromAsync(Guid sourceKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfAsync(Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependenciesFromManyAsync(
            IReadOnlyCollection<Guid> sourceKeys, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<IReadOnlyList<IndexedDependencyEdge>> GetDependentsOfManyAsync(
            IReadOnlyCollection<Guid> targetKeys, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<PagedDependencyEdges> GetDependentsOfPagedAsync(
            Guid targetKey, int skip, int take, IReadOnlyCollection<Guid>? sourceKeys = null, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<IReadOnlyList<Guid>> GetDistinctDependentSourceKeysAsync(
            Guid targetKey, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
            int skip, int take, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<DependencyIndexUpdateResult> ReplaceSourceDependenciesAsync(
            Guid sourceKey, IReadOnlyList<IndexedDependencyEdge> edges, CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<DependencyIndexRebuildResult> RebuildAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");

        public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("boom");
    }

    private static PagedDependencyEdges EmptyPage(int skip, int take) =>
        new() { Items = [], Total = 0, Skip = skip, Take = take };

    private sealed class NullBackOfficeSecurityAccessor : IBackOfficeSecurityAccessor
    {
        public IBackOfficeSecurity? BackOfficeSecurity { get; set; }
    }

    private abstract class KeyNameProxy : DispatchProxy
    {
        public Guid Key { get; set; }
        public string Name { get; set; } = string.Empty;

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            if (targetMethod is null)
                return null;

            return targetMethod.Name switch
            {
                "get_Key" => Key,
                "set_Key" => null,
                "get_Name" => Name,
                "set_Name" => null,
                "get_HasIdentity" => true,
                "get_Trashed" => false,
                "GetCultureName" => Name,
                _ when targetMethod.ReturnType == typeof(void) => null,
                _ when targetMethod.ReturnType == typeof(bool) => false,
                _ when targetMethod.ReturnType.IsValueType => Activator.CreateInstance(targetMethod.ReturnType),
                _ => null,
            };
        }
    }

    private class KeyNameContent : KeyNameProxy
    {
        public static IContent Create(Guid key, string name)
        {
            var proxy = Create<IContent, KeyNameContent>();
            ((KeyNameContent)(object)proxy!).Key = key;
            ((KeyNameContent)(object)proxy).Name = name;
            return proxy;
        }
    }

    private class ContentStub : DispatchProxy
    {
        private Guid _key;

        public static IContent Create(Guid key)
        {
            var proxy = DispatchProxy.Create<IContent, ContentStub>();
            ((ContentStub)(object)proxy)._key = key;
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
