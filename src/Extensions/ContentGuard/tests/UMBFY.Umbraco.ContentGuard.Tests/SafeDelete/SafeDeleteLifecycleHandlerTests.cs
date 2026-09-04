using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using UMBFY.Umbraco.ContentGuard.Policy;
using UMBFY.Umbraco.ContentGuard.SafeDelete;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.SafeDelete;

public sealed class SafeDeleteLifecycleHandlerTests
{
    [Fact]
    public async Task ContentMovingToRecycleBin_IsCancelled_WhenBlocked()
    {
        var content = KeyNameContent.Create(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "Home");
        var handler = new SafeDeleteContentMovingToRecycleBinHandler(
            CreateGuard(new ScriptedSafeDelete(allow: false)));
        var notification = new ContentMovingToRecycleBinNotification(
            new MoveToRecycleBinEventInfo<IContent>(content, "-1,123"),
            new EventMessages());

        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task ContentDeleting_IsCancelled_WhenBlocked()
    {
        var content = KeyNameContent.Create(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "About");
        var handler = new SafeDeleteContentDeletingHandler(
            CreateGuard(new ScriptedSafeDelete(allow: false)));
        var notification = new ContentDeletingNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task MediaMovingToRecycleBin_IsCancelled_WhenBlocked()
    {
        var media = KeyNameMedia.Create(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), "Hero");
        var handler = new SafeDeleteMediaMovingToRecycleBinHandler(
            CreateGuard(new ScriptedSafeDelete(allow: false)));
        var notification = new MediaMovingToRecycleBinNotification(
            new MoveToRecycleBinEventInfo<IMedia>(media, "-1,5"),
            new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task MediaDeleting_IsCancelled_WhenBlocked()
    {
        var media = KeyNameMedia.Create(Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"), "Logo");
        var handler = new SafeDeleteMediaDeletingHandler(
            CreateGuard(new ScriptedSafeDelete(allow: false)));
        var notification = new MediaDeletingNotification(media, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task BulkContentDelete_CancelsEntireOperation_WhenAnyTargetBlocked()
    {
        var safe = KeyNameContent.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Safe");
        var blocked = KeyNameContent.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Blocked");
        var scripted = new ScriptedSafeDelete(key => key != blocked.Key);
        var handler = new SafeDeleteContentDeletingHandler(CreateGuard(scripted));
        var notification = new ContentDeletingNotification([safe, blocked], new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task UnreferencedContent_IsNotCancelled()
    {
        var content = KeyNameContent.Create(Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee"), "Orphan");
        var handler = new SafeDeleteContentMovingToRecycleBinHandler(
            CreateGuard(new ScriptedSafeDelete(allow: true)));
        var notification = new ContentMovingToRecycleBinNotification(
            new MoveToRecycleBinEventInfo<IContent>(content, "-1,9"),
            new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.False(notification.Cancel);
    }

    [Fact]
    public async Task LifecycleGuard_FailsClosed_ForMixedBulkTargets()
    {
        var calls = 0;
        var guard = CreateGuard(new ScriptedSafeDelete(key =>
        {
            calls++;
            return key != Guid.Parse("22222222-2222-2222-2222-222222222222");
        }));

        EventMessage? cancelled = null;
        await guard.GuardAsync(
            [
                (Guid.Parse("11111111-1111-1111-1111-111111111111"), DependencyTargetKind.Content, "Safe"),
                (Guid.Parse("22222222-2222-2222-2222-222222222222"), DependencyTargetKind.Content, "Blocked"),
            ],
            msg => cancelled = msg,
            CancellationToken.None);

        Assert.Equal(2, calls);
        Assert.NotNull(cancelled);
        Assert.Equal(EventMessageType.Error, cancelled!.MessageType);
    }

    private static SafeDeleteLifecycleGuard CreateGuard(ISafeDeleteService safeDelete) =>
        new(safeDelete, new NullBackOfficeSecurityAccessor(), NullLogger<SafeDeleteLifecycleGuard>.Instance);

    private sealed class ScriptedSafeDelete : ISafeDeleteService
    {
        private readonly Func<Guid, bool> _allow;

        public ScriptedSafeDelete(bool allow) => _allow = _ => allow;

        public ScriptedSafeDelete(Func<Guid, bool> allow) => _allow = allow;

        public Task<SafeDeleteTargetResult> EvaluateAsync(
            Guid targetKey, DependencyTargetKind targetKind, IUser? user, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<SafeDeleteBulkResult> EvaluateManyAsync(
            IReadOnlyList<(Guid TargetKey, DependencyTargetKind TargetKind)> targets,
            IUser? user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> TryConfirmAsync(
            Guid targetKey, DependencyTargetKind targetKind, string fingerprint, IUser user,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> CanProceedWithDestructionAsync(
            Guid targetKey, DependencyTargetKind targetKind, IUser? user, CancellationToken cancellationToken = default) =>
            Task.FromResult(_allow(targetKey));
    }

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

    private class KeyNameMedia : KeyNameProxy
    {
        public static IMedia Create(Guid key, string name)
        {
            var proxy = Create<IMedia, KeyNameMedia>();
            ((KeyNameMedia)(object)proxy!).Key = key;
            ((KeyNameMedia)(object)proxy).Name = name;
            return proxy;
        }
    }
}
public sealed class SafeDeleteApiMappingTests
{
    [Fact]
    public void ResponseModel_DoesNotExposeTotalDependencyCountProperty()
    {
        var props = typeof(UMBFY.Umbraco.ContentGuard.Api.Models.SafeDeleteTargetResponseModel)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain("TotalDependencyCount", props);
        Assert.Contains("VisibleDependencyTotal", props);
        Assert.Contains("HasRestrictedDependencies", props);
        Assert.Contains("TargetDisplayName", props);
    }
}

public sealed class ContentGuardPolicyEvaluatorTests
{
    private readonly ContentGuardPolicyEvaluator _sut = new();

    [Theory]
    [InlineData(SafeDeletePolicyMode.Warn, ContentGuardDecisionKind.Warning)]
    [InlineData(SafeDeletePolicyMode.RequireConfirmation, ContentGuardDecisionKind.RequiresConfirmation)]
    [InlineData(SafeDeletePolicyMode.Block, ContentGuardDecisionKind.Blocked)]
    public void Dependencies_MapToPolicyDecision(SafeDeletePolicyMode policy, ContentGuardDecisionKind expected)
    {
        Assert.Equal(expected, _sut.EvaluateSafeDelete(policy, 2, ContentGuardIndexTrust.Trusted));
    }

    [Fact]
    public void UntrustedIndex_IsAlwaysIndeterminate()
    {
        Assert.Equal(
            ContentGuardDecisionKind.Indeterminate,
            _sut.EvaluateSafeDelete(SafeDeletePolicyMode.Warn, 0, ContentGuardIndexTrust.Unhealthy));
        Assert.Equal(
            ContentGuardDecisionKind.Indeterminate,
            _sut.EvaluateSafeDelete(SafeDeletePolicyMode.Block, 5, ContentGuardIndexTrust.Failed));
    }
}
