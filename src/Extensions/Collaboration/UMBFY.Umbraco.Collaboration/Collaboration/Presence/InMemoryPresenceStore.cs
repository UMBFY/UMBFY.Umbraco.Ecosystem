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

    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _connectionsByResource =
        new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Tracks the last indexed resource key per connection so in-place session mutations
    /// still reindex correctly when the same <see cref="PresenceSession"/> instance is upserted.
    /// </summary>
    private readonly ConcurrentDictionary<string, string> _indexedResourceByConnection =
        new(StringComparer.Ordinal);

    public Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);
        cancellationToken.ThrowIfCancellationRequested();

        if (context.Status.Resource is null)
        {
            return Task.FromResult<PresenceStatus?>(null);
        }

        // Resource-scoped status projection for COL-00/COL-03 compatibility surface.
        if (!_connectionsByResource.TryGetValue(context.Status.Resource.Key, out ConcurrentDictionary<string, byte>? connections)
            || connections.IsEmpty)
        {
            return Task.FromResult<PresenceStatus?>(null);
        }

        return Task.FromResult<PresenceStatus?>(context.Status);
    }

    public Task UpsertSessionAsync(PresenceSession session, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(session);
        cancellationToken.ThrowIfCancellationRequested();

        _byConnection.AddOrUpdate(
            session.ConnectionId,
            addValueFactory: conn =>
            {
                AttachUserIndex(session.UserKey, conn);
                ReindexResource(conn, previousIndexedKey: null, session.CurrentResource?.ResourceKey);
                return session;
            },
            updateValueFactory: (conn, existing) =>
            {
                if (!string.Equals(existing.UserKey, session.UserKey, StringComparison.OrdinalIgnoreCase))
                {
                    DetachUserIndex(existing.UserKey, conn);
                    AttachUserIndex(session.UserKey, conn);
                }

                _indexedResourceByConnection.TryGetValue(conn, out string? previousIndexedKey);
                ReindexResource(conn, previousIndexedKey, session.CurrentResource?.ResourceKey);
                return session;
            });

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

    public Task<IReadOnlyList<PresenceSession>> GetSessionsForResourceAsync(
        string resourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        if (!_connectionsByResource.TryGetValue(resourceKey, out ConcurrentDictionary<string, byte>? connections))
        {
            return Task.FromResult<IReadOnlyList<PresenceSession>>(Array.Empty<PresenceSession>());
        }

        List<PresenceSession> sessions = new();
        foreach (string connectionId in connections.Keys)
        {
            if (_byConnection.TryGetValue(connectionId, out PresenceSession? session)
                && session.CurrentResource is not null
                && string.Equals(session.CurrentResource.ResourceKey, resourceKey, StringComparison.OrdinalIgnoreCase))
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
        _indexedResourceByConnection.TryRemove(connectionId, out string? indexedKey);
        DetachResourceIndex(indexedKey ?? session.CurrentResource?.ResourceKey, connectionId);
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
                _indexedResourceByConnection.TryRemove(session.ConnectionId, out string? indexedKey);
                DetachResourceIndex(indexedKey ?? session.CurrentResource?.ResourceKey, session.ConnectionId);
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

    private void ReindexResource(string connectionId, string? previousIndexedKey, string? newResourceKey)
    {
        if (string.Equals(previousIndexedKey, newResourceKey, StringComparison.OrdinalIgnoreCase))
        {
            if (!string.IsNullOrWhiteSpace(newResourceKey))
            {
                _indexedResourceByConnection[connectionId] = newResourceKey;
            }

            return;
        }

        DetachResourceIndex(previousIndexedKey, connectionId);
        if (string.IsNullOrWhiteSpace(newResourceKey))
        {
            _indexedResourceByConnection.TryRemove(connectionId, out _);
            return;
        }

        AttachResourceIndex(newResourceKey, connectionId);
        _indexedResourceByConnection[connectionId] = newResourceKey;
    }

    private void AttachResourceIndex(string? resourceKey, string connectionId)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return;
        }

        ConcurrentDictionary<string, byte> connections = _connectionsByResource.GetOrAdd(
            resourceKey,
            static _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
        connections[connectionId] = 0;
    }

    private void DetachResourceIndex(string? resourceKey, string connectionId)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return;
        }

        if (!_connectionsByResource.TryGetValue(resourceKey, out ConcurrentDictionary<string, byte>? connections))
        {
            return;
        }

        connections.TryRemove(connectionId, out _);
        if (connections.IsEmpty)
        {
            _connectionsByResource.TryRemove(resourceKey, out _);
        }
    }
}
