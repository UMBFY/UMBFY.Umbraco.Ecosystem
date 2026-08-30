using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Infrastructure;
using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Realtime;

/// <summary>
/// SignalR adapter for presence snapshots and meaningful state changes.
/// </summary>
public sealed class SignalRPresenceChangePublisher : IPresenceChangePublisher
{
    public const string PresenceChangedMethod = "PresenceChanged";
    public const string PresenceSnapshotMethod = "PresenceSnapshot";

    private readonly IHubContext<CollaborationHub> _hubContext;

    public SignalRPresenceChangePublisher(IHubContext<CollaborationHub> hubContext)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
    }

    public Task PublishSnapshotAsync(
        string connectionId,
        IReadOnlyList<UserPresence> snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        PresenceUserDto[] dto = snapshot.Select(PresenceUserDto.From).ToArray();
        return _hubContext.Clients.Client(connectionId)
            .SendAsync(PresenceSnapshotMethod, dto, cancellationToken);
    }

    public Task PublishChangeAsync(PresenceChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        cancellationToken.ThrowIfCancellationRequested();

        PresenceChangeDto dto = PresenceChangeDto.From(change);
        return _hubContext.Clients.All.SendAsync(PresenceChangedMethod, dto, cancellationToken);
    }
}

public sealed class SignalRResourcePresenceChangePublisher : IResourcePresenceChangePublisher
{
    public const string ResourcePresenceChangedMethod = "ResourcePresenceChanged";
    public const string ResourcePresenceSnapshotMethod = "ResourcePresenceSnapshot";

    private readonly IHubContext<CollaborationHub> _hubContext;
    private readonly IPresenceStore _store;
    private readonly IOptions<CollaborationPrivacyOptions> _privacy;

    public SignalRResourcePresenceChangePublisher(
        IHubContext<CollaborationHub> hubContext,
        IPresenceStore store,
        IOptions<CollaborationPrivacyOptions> privacy)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _privacy = privacy ?? throw new ArgumentNullException(nameof(privacy));
    }

    public Task PublishSnapshotAsync(
        string connectionId,
        ResourcePresenceSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        return _hubContext.Clients.Client(connectionId)
            .SendAsync(
                ResourcePresenceSnapshotMethod,
                ResourcePresenceSnapshotDto.From(snapshot, _privacy.Value),
                cancellationToken);
    }

    public async Task PublishChangeAsync(ResourcePresenceChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        cancellationToken.ThrowIfCancellationRequested();

        string[] connectionIds = await CollaborationRealtimeRecipients
            .GetResourceConnectionIdsAsync(_store, change.Resource.ResourceKey, cancellationToken)
            .ConfigureAwait(false);
        if (connectionIds.Length == 0)
        {
            return;
        }

        await _hubContext.Clients.Clients(connectionIds)
            .SendAsync(
                ResourcePresenceChangedMethod,
                ResourcePresenceChangeDto.From(change, _privacy.Value),
                cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class NullPresenceChangePublisher : IPresenceChangePublisher
{
    public Task PublishSnapshotAsync(
        string connectionId,
        IReadOnlyList<UserPresence> snapshot,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishChangeAsync(PresenceChange change, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class NullResourcePresenceChangePublisher : IResourcePresenceChangePublisher
{
    public Task PublishSnapshotAsync(
        string connectionId,
        ResourcePresenceSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishChangeAsync(ResourcePresenceChange change, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class SignalREditingAwarenessChangePublisher : IEditingAwarenessChangePublisher
{
    public const string ResourceActivityChangedMethod = "ResourceActivityChanged";
    public const string ResourceAwarenessSnapshotMethod = "ResourceAwarenessSnapshot";

    private readonly IHubContext<CollaborationHub> _hubContext;
    private readonly IPresenceStore _store;
    private readonly IOptions<CollaborationPrivacyOptions> _privacy;

    public SignalREditingAwarenessChangePublisher(
        IHubContext<CollaborationHub> hubContext,
        IPresenceStore store,
        IOptions<CollaborationPrivacyOptions> privacy)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _store = store ?? throw new ArgumentNullException(nameof(store));
        _privacy = privacy ?? throw new ArgumentNullException(nameof(privacy));
    }

    public Task PublishSnapshotAsync(
        string connectionId,
        ResourceAwarenessSnapshot snapshot,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionId);
        ArgumentNullException.ThrowIfNull(snapshot);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_privacy.Value.ShowEditingState)
        {
            return Task.CompletedTask;
        }

        return _hubContext.Clients.Client(connectionId)
            .SendAsync(
                ResourceAwarenessSnapshotMethod,
                ResourceAwarenessSnapshotDto.From(snapshot, _privacy.Value),
                cancellationToken);
    }

    public async Task PublishChangeAsync(ResourceActivityChange change, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(change);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_privacy.Value.ShowEditingState)
        {
            return;
        }

        string[] connectionIds = await CollaborationRealtimeRecipients
            .GetResourceConnectionIdsAsync(_store, change.Resource.ResourceKey, cancellationToken)
            .ConfigureAwait(false);
        if (connectionIds.Length == 0)
        {
            return;
        }

        await _hubContext.Clients.Clients(connectionIds)
            .SendAsync(
                ResourceActivityChangedMethod,
                ResourceActivityChangeDto.From(change, _privacy.Value),
                cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class NullEditingAwarenessChangePublisher : IEditingAwarenessChangePublisher
{
    public Task PublishSnapshotAsync(
        string connectionId,
        ResourceAwarenessSnapshot snapshot,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishChangeAsync(ResourceActivityChange change, CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class SignalRChangeNotificationPublisher : IChangeNotificationPublisher
{
    public const string ChangeNotificationReceivedMethod = "ChangeNotificationReceived";

    private readonly IHubContext<CollaborationHub> _hubContext;
    private readonly BoundedEventIdDedupe _eventDedupe = new(TimeSpan.FromMinutes(2));
    private readonly IOptions<CollaborationPrivacyOptions> _privacy;

    public SignalRChangeNotificationPublisher(
        IHubContext<CollaborationHub> hubContext,
        IOptions<CollaborationPrivacyOptions> privacy)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _privacy = privacy ?? throw new ArgumentNullException(nameof(privacy));
    }

    public Task PublishToConnectionsAsync(
        IReadOnlyList<string> connectionIds,
        CollaborationChangeNotification notification,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connectionIds);
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();

        if (connectionIds.Count == 0)
        {
            return Task.CompletedTask;
        }

        if (!_eventDedupe.TryObserve(notification.EventId))
        {
            return Task.CompletedTask;
        }

        ChangeNotificationDto dto = ChangeNotificationDto.From(notification, _privacy.Value);
        return _hubContext.Clients.Clients(connectionIds)
            .SendAsync(ChangeNotificationReceivedMethod, dto, cancellationToken);
    }
}

public sealed class NullChangeNotificationPublisher : IChangeNotificationPublisher
{
    public Task PublishToConnectionsAsync(
        IReadOnlyList<string> connectionIds,
        CollaborationChangeNotification notification,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}

public sealed class SignalRConflictChangePublisher : IConflictChangePublisher
{
    public const string ConflictStateChangedMethod = "ConflictStateChanged";

    private readonly IHubContext<CollaborationHub> _hubContext;

    public SignalRConflictChangePublisher(IHubContext<CollaborationHub> hubContext)
    {
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
    }

    public Task PublishToConnectionAsync(
        string connectionId,
        SessionConflictState state,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.CompletedTask;
        }

        ArgumentNullException.ThrowIfNull(state);
        ConflictStateDto dto = ConflictStateDto.From(state);
        return _hubContext.Clients.Client(connectionId)
            .SendAsync(ConflictStateChangedMethod, dto, cancellationToken);
    }

    public async Task PublishChangesAsync(
        IReadOnlyList<SessionConflictChange> changes,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(changes);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (SessionConflictChange change in changes)
        {
            await PublishToConnectionAsync(change.ConnectionId, change.State, cancellationToken)
                .ConfigureAwait(false);
        }
    }
}

public sealed class NullConflictChangePublisher : IConflictChangePublisher
{
    public Task PublishToConnectionAsync(
        string connectionId,
        SessionConflictState state,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;

    public Task PublishChangesAsync(
        IReadOnlyList<SessionConflictChange> changes,
        CancellationToken cancellationToken = default) =>
        Task.CompletedTask;
}
