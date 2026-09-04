using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.ContentGuard.PublishGuard;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Xunit;

namespace UMBFY.Umbraco.ContentGuard.Tests.PublishGuard;

public sealed class PublishGuardLifecycleHandlerTests
{
    [Fact]
    public async Task ContentPublishing_IsCancelled_WhenBlocked()
    {
        var content = KeyNameContent.Create(Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"), "Home");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(allow: false)));
        var notification = new ContentPublishingNotification(content, new EventMessages());

        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task ContentPublishing_IsNotCancelled_WhenAllowed()
    {
        var content = KeyNameContent.Create(Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"), "About");
        var handler = new PublishGuardContentPublishingHandler(
            CreateGuard(new ScriptedPublishGuard(allow: true)));
        var notification = new ContentPublishingNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.False(notification.Cancel);
    }

    [Fact]
    public async Task ContentSendingToPublish_IsCancelled_WhenBlocked()
    {
        var content = KeyNameContent.Create(Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"), "Draft");
        var handler = new PublishGuardContentSendingToPublishHandler(
            CreateGuard(new ScriptedPublishGuard(allow: false)));
        var notification = new ContentSendingToPublishNotification(content, new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
    }

    [Fact]
    public async Task BulkPublishing_CancelsEntireOperation_WhenAnyTargetBlocked()
    {
        var safe = KeyNameContent.Create(Guid.Parse("11111111-1111-1111-1111-111111111111"), "Safe");
        var blocked = KeyNameContent.Create(Guid.Parse("22222222-2222-2222-2222-222222222222"), "Blocked");
        var scripted = new ScriptedPublishGuard(key => key != blocked.Key);
        var handler = new PublishGuardContentPublishingHandler(CreateGuard(scripted));
        var notification = new ContentPublishingNotification([safe, blocked], new EventMessages());
        await handler.HandleAsync(notification, CancellationToken.None);
        Assert.True(notification.Cancel);
        Assert.Equal(2, scripted.Calls);
    }

    [Fact]
    public async Task LifecycleGuard_FailsClosed_ForMixedBulkTargets()
    {
        var calls = 0;
        var guard = CreateGuard(new ScriptedPublishGuard(key =>
        {
            calls++;
            return key != Guid.Parse("22222222-2222-2222-2222-222222222222");
        }));

        EventMessage? cancelled = null;
        await guard.GuardAsync(
            [
                (Guid.Parse("11111111-1111-1111-1111-111111111111"), "Safe", null),
                (Guid.Parse("22222222-2222-2222-2222-222222222222"), "Blocked", null),
            ],
            msg => cancelled = msg,
            CancellationToken.None);

        Assert.Equal(2, calls);
        Assert.NotNull(cancelled);
        Assert.Equal(EventMessageType.Error, cancelled!.MessageType);
    }

    [Fact]
    public void ContentPublishingNotification_IsCancelable_AndUsedForScheduledPublishPath()
    {
        // Platform evidence: ScheduledPublishingJob → PerformScheduledPublish enters the ContentService
        // publish pipeline, which raises cancelable ContentPublishingNotification. There is no separate
        // ScheduledPublishNotification in U17/U18.
        Assert.Contains(
            typeof(ICancelableNotification),
            typeof(ContentPublishingNotification).GetInterfaces());
        Assert.True(typeof(PublishGuardContentPublishingHandler).IsSealed);
        Assert.Contains(
            typeof(INotificationAsyncHandler<ContentPublishingNotification>),
            typeof(PublishGuardContentPublishingHandler).GetInterfaces());
    }

    private static PublishGuardLifecycleGuard CreateGuard(IPublishGuardService publishGuard) =>
        new(publishGuard, new NullBackOfficeSecurityAccessor(), NullLogger<PublishGuardLifecycleGuard>.Instance);

    private sealed class ScriptedPublishGuard : IPublishGuardService
    {
        private readonly Func<Guid, bool> _allow;
        public int Calls { get; private set; }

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
            Calls++;
            return Task.FromResult(_allow(sourceKey));
        }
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
}

public sealed class PublishGuardApiMappingTests
{
    [Fact]
    public void ResponseModel_DoesNotExposeTotalFindingCount()
    {
        var props = typeof(UMBFY.Umbraco.ContentGuard.Api.Models.PublishGuardTargetResponseModel)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.Ordinal);
        Assert.DoesNotContain("TotalFindingCount", props);
        Assert.Contains("VisibleFindingTotal", props);
        Assert.Contains("HasRestrictedFindings", props);
    }
}
