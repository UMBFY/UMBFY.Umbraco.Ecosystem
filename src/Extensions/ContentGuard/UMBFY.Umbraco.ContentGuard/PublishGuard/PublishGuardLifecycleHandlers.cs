using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.PublishGuard;

public sealed class PublishGuardLifecycleGuard
{
    private readonly IPublishGuardService _publishGuard;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<PublishGuardLifecycleGuard> _logger;

    public PublishGuardLifecycleGuard(
        IPublishGuardService publishGuard,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<PublishGuardLifecycleGuard> logger)
    {
        _publishGuard = publishGuard;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    public async Task GuardAsync(
        IReadOnlyList<(Guid Key, string Name, IReadOnlyCollection<string>? Cultures)> sources,
        Action<EventMessage> cancel,
        CancellationToken cancellationToken)
    {
        if (sources.Count == 0)
            return;

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        var blocked = new List<string>();

        foreach (var (key, name, cultures) in sources)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool allowed;
            try
            {
                allowed = await _publishGuard
                    .CanProceedWithPublishAsync(key, cultures, user, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                // Fail closed for unexpected Publish Guard evaluation failures.
                // Index-maintenance handlers are isolated separately and must not reach here.
                _logger.LogError(
                    ex,
                    "Publish Guard evaluation threw unexpectedly for {SourceKey}; blocking publish (fail-closed).",
                    key);
                allowed = false;
            }

            if (!allowed)
                blocked.Add(string.IsNullOrWhiteSpace(name) ? key.ToString("D") : name);
        }

        if (blocked.Count == 0)
            return;

        var label = blocked.Count == 1
            ? $"'{blocked[0]}' cannot be published because Content Guard Publish Guard prevented the operation."
            : $"{blocked.Count} selected items cannot be published because Content Guard Publish Guard prevented the operation.";

        _logger.LogInformation(
            "Publish Guard cancelled publication for {Count} source(s).",
            blocked.Count);

        cancel(new EventMessage("Content Guard", label, EventMessageType.Error));
    }
}

public sealed class PublishGuardContentPublishingHandler
    : INotificationAsyncHandler<ContentPublishingNotification>
{
    private readonly PublishGuardLifecycleGuard _guard;

    public PublishGuardContentPublishingHandler(PublishGuardLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(ContentPublishingNotification notification, CancellationToken cancellationToken)
    {
        // Culture-specific publish context is not exposed on ContentPublishingNotification in U17/U18.
        // Evaluate all outbound indexed dependencies (fail-safe). Scheduled publish also raises this notification.
        var sources = notification.PublishedEntities
            .Select(e => (e.Key, e.Name ?? string.Empty, (IReadOnlyCollection<string>?)null))
            .ToList();
        return _guard.GuardAsync(sources, notification.CancelOperation, cancellationToken);
    }
}

public sealed class PublishGuardContentSendingToPublishHandler
    : INotificationAsyncHandler<ContentSendingToPublishNotification>
{
    private readonly PublishGuardLifecycleGuard _guard;

    public PublishGuardContentSendingToPublishHandler(PublishGuardLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(ContentSendingToPublishNotification notification, CancellationToken cancellationToken)
    {
        var entity = notification.Entity;
        var sources = new List<(Guid, string, IReadOnlyCollection<string>?)>
        {
            (entity.Key, entity.Name ?? string.Empty, null),
        };
        return _guard.GuardAsync(sources, notification.CancelOperation, cancellationToken);
    }
}
