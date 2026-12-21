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
    public const string Connections = "Umbfy.StarterKit.Instagram.Connections";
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
/// Connection metadata and feed snapshots in the site database. Render paths still read from memory (ADR-0015):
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
            List<InstagramConnection> all = ReadConnectionsUnlocked(force: true).ToList();
            int index = all.FindIndex(c => c.ConnectionId == connection.ConnectionId);
            if (index >= 0)
            {
                all[index] = connection;
            }
            else
            {
                all.Add(connection);
            }

            WriteConnectionsUnlocked(all);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            WriteConnectionsUnlocked(ReadConnectionsUnlocked(force: true)
                .Where(c => c.ConnectionId != connectionId)
                .ToList());
            _keyValues.SetValue(InstagramStateKeys.Snapshot(connectionId), string.Empty);
            _cachedSnapshots.Remove(connectionId);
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

        string? stored = _keyValues.GetValue(InstagramStateKeys.Connections);
        IReadOnlyList<InstagramConnection> connections;
        try
        {
            connections = string.IsNullOrWhiteSpace(stored)
                ? []
                : JsonSerializer.Deserialize<List<InstagramConnection>>(stored, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            // A render must not throw on a value it cannot read; the next write replaces it.
            connections = _cachedConnections ?? [];
        }

        _cachedConnections = connections;
        _connectionsReadAt = now;
        return connections;
    }

    private void WriteConnectionsUnlocked(IReadOnlyList<InstagramConnection> connections)
    {
        _keyValues.SetValue(InstagramStateKeys.Connections, JsonSerializer.Serialize(connections, JsonOptions));
        _cachedConnections = connections.ToArray();
        _connectionsReadAt = _time.GetUtcNow();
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
