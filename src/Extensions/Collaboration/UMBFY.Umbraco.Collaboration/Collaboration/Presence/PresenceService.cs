using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Collaboration.Configuration;
using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Domain;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Presence business rules. No SignalR dependency.
/// </summary>
public sealed class PresenceService : IPresenceService
{
    private readonly IPresenceStore _store;
    private readonly PresenceOptions _options;
    private readonly TimeProvider _timeProvider;
    private readonly object _mutationGate = new();
    private readonly ConcurrentDictionary<string, UserPresenceState> _lastEmittedStatus =
        new(StringComparer.OrdinalIgnoreCase);

    public PresenceService(
        IPresenceStore store,
        IOptions<PresenceOptions> options,
        TimeProvider? timeProvider = null)
    {
        _store = store ?? throw new ArgumentNullException(nameof(store));
        ArgumentNullException.ThrowIfNull(options);
        _options = options.Value;
        _options.Validate();
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<PresenceStatus?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<PresenceStatus?>(null);
    }

    public Task<PresenceMutationResult> RegisterSessionAsync(
        CollaborationConnectionContext connection,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(connection);
        cancellationToken.ThrowIfCancellationRequested();

        DateTimeOffset now = _timeProvider.GetUtcNow();
        CollaborationUser user = new(
            connection.UserKey,
            string.IsNullOrWhiteSpace(connection.DisplayName) ? "Backoffice user" : connection.DisplayName);

        PresenceSession session = new(
            sessionId: Guid.NewGuid().ToString("N"),
            user: user,
            connectionId: connection.ConnectionId,
            connectedAt: now,
            lastSeenAt: now,
            lastActiveAt: now,
            isActive: true);

        lock (_mutationGate)
        {
            _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

            IReadOnlyList<PresenceSession> currentSessions = _store
                .GetSessionsForUserAsync(connection.UserKey, cancellationToken)
                .GetAwaiter()
                .GetResult();
            UserPresence current = Aggregate(currentSessions, now)
                ?? throw new InvalidOperationException("Registered session must produce presence.");

            PresenceChange? change = Observe(current, removed: false);
            return Task.FromResult(
                change is null
                    ? PresenceMutationResult.Unchanged(current)
                    : PresenceMutationResult.Changed(current, change));
        }
    }

    public Task<PresenceMutationResult> HeartbeatAsync(
        string connectionId,
        bool isActive,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(PresenceMutationResult.NotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        lock (_mutationGate)
        {
            PresenceSession? session = _store.FindByConnectionIdAsync(connectionId, cancellationToken)
                .GetAwaiter()
                .GetResult();
            if (session is null)
            {
                return Task.FromResult(PresenceMutationResult.NotFound);
            }

            if (isActive)
            {
                session.MarkActive(now);
            }
            else
            {
                session.MarkInactive(now);
            }

            _store.UpsertSessionAsync(session, cancellationToken).GetAwaiter().GetResult();

            IReadOnlyList<PresenceSession> currentSessions = _store
                .GetSessionsForUserAsync(session.UserKey, cancellationToken)
                .GetAwaiter()
                .GetResult();
            UserPresence current = Aggregate(currentSessions, now)
                ?? throw new InvalidOperationException("Heartbeat must produce presence for an existing session.");

            PresenceChange? change = Observe(current, removed: false);
            return Task.FromResult(
                change is null
                    ? PresenceMutationResult.Unchanged(current)
                    : PresenceMutationResult.Changed(current, change));
        }
    }

    public Task<PresenceMutationResult> MarkActivityAsync(
        string connectionId,
        CancellationToken cancellationToken = default) =>
        HeartbeatAsync(connectionId, isActive: true, cancellationToken);

    public Task<PresenceMutationResult> DisconnectSessionAsync(
        string connectionId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult(PresenceMutationResult.NotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        lock (_mutationGate)
        {
            PresenceSession? removed = _store.RemoveByConnectionIdAsync(connectionId, cancellationToken)
                .GetAwaiter()
                .GetResult();
            if (removed is null)
            {
                return Task.FromResult(PresenceMutationResult.NotFound);
            }

            IReadOnlyList<PresenceSession> remaining = _store
                .GetSessionsForUserAsync(removed.UserKey, cancellationToken)
                .GetAwaiter()
                .GetResult();

            if (remaining.Count == 0)
            {
                UserPresence offline = new(
                    removed.User,
                    UserPresenceState.Offline,
                    lastSeenAt: removed.LastSeenAt,
                    lastActiveAt: removed.LastActiveAt,
                    activeSessionCount: 0);
                PresenceChange? change = Observe(offline, removed: true);
                return Task.FromResult(
                    change is null
                        ? PresenceMutationResult.Unchanged(offline)
                        : PresenceMutationResult.Offline(change));
            }

            UserPresence current = Aggregate(remaining, now)
                ?? throw new InvalidOperationException("Remaining sessions must produce presence.");
            PresenceChange? statusChange = Observe(current, removed: false);
            return Task.FromResult(
                statusChange is null
                    ? PresenceMutationResult.Unchanged(current)
                    : PresenceMutationResult.Changed(current, statusChange));
        }
    }

    public async Task<IReadOnlyList<UserPresence>> GetOnlineUsersAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        IReadOnlyList<PresenceSession> sessions = await _store.GetAllSessionsAsync(cancellationToken).ConfigureAwait(false);

        return sessions
            .GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase)
            .Select(g => Aggregate(g.ToList(), now))
            .Where(p => p is not null && p.Status is UserPresenceState.Online or UserPresenceState.Away)
            .Select(p => p!)
            .OrderBy(p => p.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public async Task<UserPresence?> GetUserPresenceAsync(string userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(userKey))
        {
            return null;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        IReadOnlyList<PresenceSession> sessions = await _store
            .GetSessionsForUserAsync(userKey, cancellationToken)
            .ConfigureAwait(false);
        return Aggregate(sessions, now);
    }

    public Task<PresenceExpiryResult> ExpireStaleSessionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        DateTimeOffset now = _timeProvider.GetUtcNow();
        List<PresenceChange> changes = new();
        IReadOnlyList<PresenceSession> expired;

        lock (_mutationGate)
        {
            expired = _store
                .RemoveExpiredAsync(now, _options.SessionExpiresAfter, cancellationToken)
                .GetAwaiter()
                .GetResult();

            foreach (IGrouping<string, PresenceSession> group in expired.GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase))
            {
                IReadOnlyList<PresenceSession> remaining = _store
                    .GetSessionsForUserAsync(group.Key, cancellationToken)
                    .GetAwaiter()
                    .GetResult();

                CollaborationUser user = group.First().User;
                if (remaining.Count == 0)
                {
                    PresenceSession last = group.OrderByDescending(s => s.LastSeenAt).First();
                    UserPresence offline = new(
                        user,
                        UserPresenceState.Offline,
                        lastSeenAt: last.LastSeenAt,
                        lastActiveAt: last.LastActiveAt,
                        activeSessionCount: 0);
                    PresenceChange? offlineChange = Observe(offline, removed: true);
                    if (offlineChange is not null)
                    {
                        changes.Add(offlineChange);
                    }

                    continue;
                }

                UserPresence after = Aggregate(remaining, now)!;
                PresenceChange? change = Observe(after, removed: false);
                if (change is not null)
                {
                    changes.Add(change);
                }
            }

            // Recompute Away/Online for remaining users without requiring a client heartbeat.
            IReadOnlyList<PresenceSession> all = _store.GetAllSessionsAsync(cancellationToken).GetAwaiter().GetResult();
            foreach (IGrouping<string, PresenceSession> group in all.GroupBy(s => s.UserKey, StringComparer.OrdinalIgnoreCase))
            {
                UserPresence? presence = Aggregate(group.ToList(), now);
                if (presence is null)
                {
                    continue;
                }

                PresenceChange? change = Observe(presence, removed: false);
                if (change is not null)
                {
                    changes.Add(change);
                }
            }
        }

        return Task.FromResult(new PresenceExpiryResult(changes, expired));
    }

    private UserPresence? Aggregate(IReadOnlyList<PresenceSession> sessions, DateTimeOffset utcNow)
    {
        if (sessions.Count == 0)
        {
            return null;
        }

        DateTimeOffset lastActiveAt = sessions.Max(s => s.LastActiveAt);
        DateTimeOffset lastSeenAt = sessions.Max(s => s.LastSeenAt);
        bool anyRecentlyActive = sessions.Any(s => utcNow - s.LastActiveAt < _options.AwayAfter);

        UserPresenceState status = anyRecentlyActive
            ? UserPresenceState.Online
            : UserPresenceState.Away;

        CollaborationUser user = sessions
            .OrderByDescending(s => s.LastActiveAt)
            .First()
            .User;

        return new UserPresence(
            user,
            status,
            lastSeenAt,
            lastActiveAt,
            activeSessionCount: sessions.Count);
    }

    /// <summary>
    /// Emits a change only when the user-level status transitions.
    /// Unchanged heartbeats and multi-tab session-count updates do not broadcast.
    /// </summary>
    private PresenceChange? Observe(UserPresence presence, bool removed)
    {
        string userKey = presence.UserKey;

        if (removed || presence.Status == UserPresenceState.Offline)
        {
            if (_lastEmittedStatus.TryRemove(userKey, out _))
            {
                return new PresenceChange(PresenceChangeKind.UserOffline, presence);
            }

            return null;
        }

        if (!_lastEmittedStatus.TryGetValue(userKey, out UserPresenceState prior))
        {
            _lastEmittedStatus[userKey] = presence.Status;
            return new PresenceChange(
                presence.Status == UserPresenceState.Away
                    ? PresenceChangeKind.UserAway
                    : PresenceChangeKind.UserOnline,
                presence);
        }

        if (prior == presence.Status)
        {
            return null;
        }

        _lastEmittedStatus[userKey] = presence.Status;

        if (presence.Status == UserPresenceState.Away)
        {
            return new PresenceChange(PresenceChangeKind.UserAway, presence);
        }

        if (presence.Status == UserPresenceState.Online && prior == UserPresenceState.Away)
        {
            return new PresenceChange(PresenceChangeKind.UserActive, presence);
        }

        return new PresenceChange(PresenceChangeKind.UserOnline, presence);
    }
}
