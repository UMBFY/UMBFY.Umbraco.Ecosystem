using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.SafeDelete;

/// <summary>
/// Shared cancellation logic for Content/Media delete and recycle-bin lifecycle notifications.
/// </summary>
public sealed class SafeDeleteLifecycleGuard
{
    private readonly ISafeDeleteService _safeDelete;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<SafeDeleteLifecycleGuard> _logger;

    public SafeDeleteLifecycleGuard(
        ISafeDeleteService safeDelete,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<SafeDeleteLifecycleGuard> logger)
    {
        _safeDelete = safeDelete;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    public async Task GuardAsync(
        IReadOnlyList<(Guid Key, DependencyTargetKind Kind, string Name)> targets,
        Action<EventMessage> cancel,
        CancellationToken cancellationToken)
    {
        if (targets.Count == 0)
            return;

        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        var blocked = new List<string>();

        foreach (var (key, kind, name) in targets)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var allowed = await _safeDelete
                .CanProceedWithDestructionAsync(key, kind, user, cancellationToken)
                .ConfigureAwait(false);
            if (!allowed)
                blocked.Add(string.IsNullOrWhiteSpace(name) ? key.ToString("D") : name);
        }

        if (blocked.Count == 0)
            return;

        var label = blocked.Count == 1
            ? $"'{blocked[0]}' cannot be deleted because Content Guard Safe Delete prevented the operation."
            : $"{blocked.Count} selected items cannot be deleted because Content Guard Safe Delete prevented the operation.";

        _logger.LogInformation(
            "Safe Delete cancelled destructive operation for {Count} target(s).",
            blocked.Count);

        cancel(new EventMessage("Content Guard", label, EventMessageType.Error));
    }
}

public sealed class SafeDeleteContentMovingToRecycleBinHandler
    : INotificationAsyncHandler<ContentMovingToRecycleBinNotification>
{
    private readonly SafeDeleteLifecycleGuard _guard;

    public SafeDeleteContentMovingToRecycleBinHandler(SafeDeleteLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(ContentMovingToRecycleBinNotification notification, CancellationToken cancellationToken)
    {
        var targets = notification.MoveInfoCollection
            .Select(i => (i.Entity.Key, DependencyTargetKind.Content, i.Entity.Name ?? string.Empty))
            .ToList();
        return _guard.GuardAsync(targets, notification.CancelOperation, cancellationToken);
    }
}

public sealed class SafeDeleteContentDeletingHandler
    : INotificationAsyncHandler<ContentDeletingNotification>
{
    private readonly SafeDeleteLifecycleGuard _guard;

    public SafeDeleteContentDeletingHandler(SafeDeleteLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(ContentDeletingNotification notification, CancellationToken cancellationToken)
    {
        var targets = notification.DeletedEntities
            .Select(e => (e.Key, DependencyTargetKind.Content, e.Name ?? string.Empty))
            .ToList();
        return _guard.GuardAsync(targets, notification.CancelOperation, cancellationToken);
    }
}

public sealed class SafeDeleteMediaMovingToRecycleBinHandler
    : INotificationAsyncHandler<MediaMovingToRecycleBinNotification>
{
    private readonly SafeDeleteLifecycleGuard _guard;

    public SafeDeleteMediaMovingToRecycleBinHandler(SafeDeleteLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(MediaMovingToRecycleBinNotification notification, CancellationToken cancellationToken)
    {
        var targets = notification.MoveInfoCollection
            .Select(i => (i.Entity.Key, DependencyTargetKind.Media, i.Entity.Name ?? string.Empty))
            .ToList();
        return _guard.GuardAsync(targets, notification.CancelOperation, cancellationToken);
    }
}

public sealed class SafeDeleteMediaDeletingHandler
    : INotificationAsyncHandler<MediaDeletingNotification>
{
    private readonly SafeDeleteLifecycleGuard _guard;

    public SafeDeleteMediaDeletingHandler(SafeDeleteLifecycleGuard guard) => _guard = guard;

    public Task HandleAsync(MediaDeletingNotification notification, CancellationToken cancellationToken)
    {
        var targets = notification.DeletedEntities
            .Select(e => (e.Key, DependencyTargetKind.Media, e.Name ?? string.Empty))
            .ToList();
        return _guard.GuardAsync(targets, notification.CancelOperation, cancellationToken);
    }
}
