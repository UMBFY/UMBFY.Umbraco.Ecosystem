using System.Collections.Concurrent;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Thread-safe in-memory presence store. Ephemeral only — no SQL or history.
/// </summary>
public sealed class InMemoryPresenceStore : IPresenceStore
{
    private readonly ConcurrentDictionary<string, PresenceSession> _byConnection =
        new(StringComparer.Ordinal);

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connectionsByUser =
        new(StringComparer.OrdinalIgnoreCase);

    public Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // Resource-scoped presence is COL-03.
        return Task.FromResult<PresenceStatus?>(null);
    }

    public Task UpsertSessionAsync(PresenceSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();

        _byConnection.AddOrUpdate(
            session.ConnectionId,
            session,
            (_, existing) =>
            {
                // Preserve original session id/connected-at when reconnecting the same connection id mid-lifecycle.
                if (!string.Equals(existing.UserKey, session.UserKey, StringComparison.OrdinalIgnoreCase))
                {
                    DetachUserIndex(existing.UserKey, existing.ConnectionId);
                    AttachUserIndex(session.UserKey, session.ConnectionId);
                    return session;
                }

                return session;
            });

        AttachUserIndex(session.UserKey, session.ConnectionId);
        return Task.CompletedTask;
    }

    public Task<PresenceSession?> FindByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        _byConnection.TryGetValue(connectionId, out PresenceSession? session);
        return Task.FromResult(session);
    }

    public Task<IReadOnlyList<PresenceSession>> GetSessionsForUserAsync(string userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(userKey))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        if (!_connectionsByUser.TryGetValue(userKey, out ConcurrentDictionary<string, byte>? connections))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        List<PresenceSession> sessions = new();
        foreach (string connectionId in connections.Keys)
        {
            if (_byConnection.TryGetValue(connectionId, out PresenceSession? session))
            {
                sessions.Add(session);
            }
        }

        return Task.FromResult<IReadOnlyList<PresenceSession>>(sessions);
    }

    public Task<IReadOnlyList<PresenceSession>> GetAllSessionsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<PresenceSession>>(_byConnection.Values.ToArray());
    }

    public Task<PresenceSession?> RemoveByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(connectionId))
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        if (!_byConnection.TryRemove(connectionId, out PresenceSession? session))
        {
            return Task.FromResult<PresenceSession?>(null);
        }

        DetachUserIndex(session.UserKey, connectionId);
        return Task.FromResult<PresenceSession?>(session);
    }

    public Task<IReadOnlyList<PresenceSession>> RemoveExpiredAsync(
        DateTimeOffset utcNow,
        TimeSpan sessionExpiresAfter,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (sessionExpiresAfter <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(sessionExpiresAfter));
        }

        DateTimeOffset threshold = utcNow - sessionExpiresAfter;
        List<PresenceSession> removed = new();

        foreach (KeyValuePair<string, PresenceSession> pair in _byConnection)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (pair.Value.LastSeenAt >= threshold)
            {
                continue;
            }

            if (_byConnection.TryRemove(pair.Key, out PresenceSession? session))
            {
                DetachUserIndex(session.UserKey, session.ConnectionId);
                removed.Add(session);
            }
        }

        return Task.FromResult<IReadOnlyList<PresenceSession>>(removed);
    }

    private void AttachUserIndex(string userKey, string connectionId)
    {
        ConcurrentDictionary<string, byte> connections = _connectionsByUser.GetOrAdd(
            userKey,
            static _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
        connections[connectionId] = 0;
    }

    private void DetachUserIndex(string userKey, string connectionId)
    {
        if (!_connectionsByUser.TryGetValue(userKey, out ConcurrentDictionary<string, byte>? connections))
        {
            return;
        }

        connections.TryRemove(connectionId, out _);
        if (connections.IsEmpty)
        {
            _connectionsByUser.TryRemove(userKey, out _);
        }
    }
}
