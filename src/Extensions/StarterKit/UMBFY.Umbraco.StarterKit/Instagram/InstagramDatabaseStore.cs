using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>
/// Keys used for Instagram state in Umbraco's own key/value table. No second database and no new schema: the
/// site's database is already backed up, restored and shared by every node of a multi-server install, which the
/// file-system store is not.
/// </summary>
internal static class InstagramStateKeys
{
    /// <summary>
    /// The list every connection was kept in before 0.105. Still read, and moved to one key per connection on the
    /// next write: a whole-list read-modify-write from two servers at once lost one of the saves.
    /// </summary>
    public const string Connections = "Umbfy.StarterKit.Instagram.Connections";

    /// <summary>0.105: one key per connection, so saves of different connections never touch the same row.</summary>
    public const string ConnectionPrefix = "Umbfy.StarterKit.Instagram.Connection.";

    public static string Connection(Guid connectionId) => ConnectionPrefix + connectionId.ToString("N");
    public const string ImportedFromDisk = "Umbfy.StarterKit.Instagram.ImportedFromDisk";

    public static string Snapshot(Guid connectionId) =>
        "Umbfy.StarterKit.Instagram.Snapshot." + connectionId.ToString("N");

    public static string Token(Guid connectionId) =>
        "Umbfy.StarterKit.Instagram.Token." + connectionId.ToString("N");
}

/// <summary>
/// Access tokens encrypted with DataProtection and stored in the site database, so every node of a multi-server
/// install can read them. The nodes must share their DataProtection keys — without that, a token written by one
/// node cannot be decrypted by another, exactly as for any other protected payload in Umbraco.
/// </summary>
public sealed class DatabaseInstagramTokenService : IInstagramTokenService
{
    private readonly IDataProtector _protector;
    private readonly IKeyValueService _keyValues;
    private readonly ILogger<DatabaseInstagramTokenService> _logger;

    public DatabaseInstagramTokenService(
        IDataProtectionProvider dataProtection,
        IKeyValueService keyValues,
        ILogger<DatabaseInstagramTokenService> logger)
    {
        _protector = dataProtection.CreateProtector(InstagramTokenService.DataProtectionPurpose);
        _keyValues = keyValues;
        _logger = logger;
    }

    public Task SaveAsync(Guid connectionId, string accessToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        _keyValues.SetValue(InstagramStateKeys.Token(connectionId), _protector.Protect(accessToken));
        return Task.CompletedTask;
    }

    public Task<string?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        string? stored = _keyValues.GetValue(InstagramStateKeys.Token(connectionId));
        if (string.IsNullOrEmpty(stored))
        {
            return Task.FromResult<string?>(null);
        }

        try
        {
            return Task.FromResult<string?>(_protector.Unprotect(stored));
        }
        catch (Exception ex)
        {
            // On a multi-server install this is almost always unshared DataProtection keys rather than a corrupt value.
            _logger.LogWarning(
                ex,
                "Instagram token could not be decrypted for connection {ConnectionId}. On multi-server hosting, check that every node shares the same DataProtection key ring.",
                connectionId);
            return Task.FromResult<string?>(null);
        }
    }

    public Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        _keyValues.SetValue(InstagramStateKeys.Token(connectionId), string.Empty);
        return Task.CompletedTask;
    }
}

/// <summary>
/// Connection metadata and feed snapshots in the site database, one row per connection (0.105), so two servers
/// saving different connections at once cannot overwrite each other. Render paths still read from memory (ADR-0015):
/// the cache is refreshed on every write by this node and otherwise re-read on a short interval, which is what
/// lets a snapshot written by another node appear here.
/// </summary>
public sealed class DatabaseInstagramConnectionStore : IInstagramConnectionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = false };
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);

    private readonly IKeyValueService _keyValues;
    private readonly TimeProvider _time;
    private readonly Lock _gate = new();
    private IReadOnlyList<InstagramConnection>? _cachedConnections;
    private DateTimeOffset _connectionsReadAt;
    private readonly Dictionary<Guid, (InstagramFeedSnapshot? Snapshot, DateTimeOffset ReadAt)> _cachedSnapshots = [];

    public DatabaseInstagramConnectionStore(IKeyValueService keyValues, TimeProvider time)
    {
        _keyValues = keyValues;
        _time = time;
    }

    public Task<IReadOnlyList<InstagramConnection>> ListAsync(Guid websiteId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<InstagramConnection>>(ReadConnections(force: true)
            .Where(c => c.WebsiteId == websiteId)
            .OrderBy(c => c.Username, StringComparer.OrdinalIgnoreCase)
            .ToArray());

    /// <summary>Every connection on this install (background sync).</summary>
    public Task<IReadOnlyList<InstagramConnection>> ListAllInternalAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(ReadConnections(force: true));

    public Task<InstagramConnection?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ReadConnections(force: true).FirstOrDefault(c => c.ConnectionId == connectionId));

    public Task SaveAsync(InstagramConnection connection, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            MigrateLegacyListUnlocked();

            // Only this connection's row is written: nothing another server saved meanwhile is replaced.
            _keyValues.SetValue(
                InstagramStateKeys.Connection(connection.ConnectionId),
                JsonSerializer.Serialize(connection, JsonOptions));
            ReadConnectionsUnlocked(force: true);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            MigrateLegacyListUnlocked();

            // An empty row marks the connection deleted, so the pre-0.105 list can never bring it back.
            _keyValues.SetValue(InstagramStateKeys.Connection(connectionId), string.Empty);
            _keyValues.SetValue(InstagramStateKeys.Snapshot(connectionId), string.Empty);
            _cachedSnapshots.Remove(connectionId);
            ReadConnectionsUnlocked(force: true);
        }

        return Task.CompletedTask;
    }

    public Task SaveSnapshotAsync(InstagramFeedSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _keyValues.SetValue(
                InstagramStateKeys.Snapshot(snapshot.ConnectionId),
                JsonSerializer.Serialize(snapshot, JsonOptions));
            _cachedSnapshots[snapshot.ConnectionId] = (snapshot, _time.GetUtcNow());
        }

        return Task.CompletedTask;
    }

    public Task<InstagramFeedSnapshot?> GetSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default) =>
        Task.FromResult(ReadSnapshotCore(connectionId, force: true));

    public Task DeleteSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            _keyValues.SetValue(InstagramStateKeys.Snapshot(connectionId), string.Empty);
            _cachedSnapshots.Remove(connectionId);
        }

        return Task.CompletedTask;
    }

    public IReadOnlyList<InstagramConnection> ListCached(Guid websiteId) =>
        ReadConnections(force: false).Where(c => c.WebsiteId == websiteId).ToArray();

    public InstagramConnection? FindCached(Guid connectionId) =>
        ReadConnections(force: false).FirstOrDefault(c => c.ConnectionId == connectionId);

    public InstagramFeedSnapshot? ReadSnapshot(Guid connectionId) => ReadSnapshotCore(connectionId, force: false);

    private IReadOnlyList<InstagramConnection> ReadConnections(bool force)
    {
        lock (_gate)
        {
            return ReadConnectionsUnlocked(force);
        }
    }

    private IReadOnlyList<InstagramConnection> ReadConnectionsUnlocked(bool force)
    {
        DateTimeOffset now = _time.GetUtcNow();
        if (!force && _cachedConnections is not null && now - _connectionsReadAt < RefreshInterval)
        {
            return _cachedConnections;
        }

        IReadOnlyDictionary<string, string?> rows = _keyValues.FindByKeyPrefix(InstagramStateKeys.ConnectionPrefix)
            ?? new Dictionary<string, string?>();
        List<InstagramConnection> connections = [];
        foreach (string? row in rows.Values)
        {
            // An empty row is a deleted connection; one that cannot be read is skipped, never thrown on a render.
            if (TryRead<InstagramConnection>(row) is { } connection)
            {
                connections.Add(connection);
            }
        }

        // Connections still only in the pre-0.105 list, until a write moves them to their own rows.
        foreach (InstagramConnection legacy in TryRead<List<InstagramConnection>>(_keyValues.GetValue(InstagramStateKeys.Connections)) ?? [])
        {
            if (!rows.ContainsKey(InstagramStateKeys.Connection(legacy.ConnectionId)))
            {
                connections.Add(legacy);
            }
        }

        _cachedConnections = connections;
        _connectionsReadAt = now;
        return connections;
    }

    /// <summary>
    /// Moves the pre-0.105 list to one row per connection, once. A connection that already has a row, including
    /// an empty one left by a delete, keeps it. Safe to run on several servers: each copies the same rows.
    /// </summary>
    private void MigrateLegacyListUnlocked()
    {
        string? legacy = _keyValues.GetValue(InstagramStateKeys.Connections);
        if (string.IsNullOrWhiteSpace(legacy))
        {
            return;
        }

        if (TryRead<List<InstagramConnection>>(legacy) is { } connections)
        {
            foreach (InstagramConnection connection in connections)
            {
                string key = InstagramStateKeys.Connection(connection.ConnectionId);
                if (_keyValues.GetValue(key) is null)
                {
                    _keyValues.SetValue(key, JsonSerializer.Serialize(connection, JsonOptions));
                }
            }
        }

        // An unreadable list is cleared too: nothing could be recovered from it, and it would be re-read forever.
        _keyValues.SetValue(InstagramStateKeys.Connections, string.Empty);
    }

    private static T? TryRead<T>(string? stored)
        where T : class
    {
        if (string.IsNullOrWhiteSpace(stored))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<T>(stored, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private InstagramFeedSnapshot? ReadSnapshotCore(Guid connectionId, bool force)
    {
        lock (_gate)
        {
            DateTimeOffset now = _time.GetUtcNow();
            if (!force
                && _cachedSnapshots.TryGetValue(connectionId, out var cached)
                && now - cached.ReadAt < RefreshInterval)
            {
                return cached.Snapshot;
            }

            string? stored = _keyValues.GetValue(InstagramStateKeys.Snapshot(connectionId));
            InstagramFeedSnapshot? snapshot;
            try
            {
                snapshot = string.IsNullOrWhiteSpace(stored)
                    ? null
                    : JsonSerializer.Deserialize<InstagramFeedSnapshot>(stored, JsonOptions);
            }
            catch (JsonException)
            {
                snapshot = null;
            }

            _cachedSnapshots[connectionId] = (snapshot, now);
            return snapshot;
        }
    }
}
