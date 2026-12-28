using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>Encrypts Instagram access tokens with DataProtection and stores them as files (no second database).</summary>
public interface IInstagramTokenService
{
    Task SaveAsync(Guid connectionId, string accessToken, CancellationToken cancellationToken = default);
    Task<string?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default);
}

public sealed class InstagramTokenService : IInstagramTokenService
{
    internal const string DataProtectionPurpose = "UMBFY.Umbraco.StarterKit.Instagram.Token.v1";

    private readonly IDataProtector _protector;
    private readonly string _root;
    private readonly ILogger<InstagramTokenService> _logger;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public InstagramTokenService(
        IDataProtectionProvider dataProtection,
        IHostEnvironment environment,
        ILogger<InstagramTokenService> logger)
    {
        _protector = dataProtection.CreateProtector(DataProtectionPurpose);
        _root = Path.Combine(environment.ContentRootPath, "umbraco", "Data", "UMBFY.StarterKit", "instagram", "tokens");
        _logger = logger;
    }

    public async Task SaveAsync(Guid connectionId, string accessToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(accessToken);
        Directory.CreateDirectory(_root);
        string path = PathFor(connectionId);
        string payload = _protector.Protect(accessToken);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await File.WriteAllTextAsync(path, payload, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<string?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        string path = PathFor(connectionId);
        if (!File.Exists(path))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string protectedPayload = await File.ReadAllTextAsync(path, cancellationToken).ConfigureAwait(false);
            return _protector.Unprotect(protectedPayload);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Instagram token could not be decrypted for connection {ConnectionId}.", connectionId);
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        string path = PathFor(connectionId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        finally
        {
            _gate.Release();
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    private string PathFor(Guid connectionId) => Path.Combine(_root, connectionId.ToString("N") + ".token");
}

/// <summary>Persists connection metadata and feed snapshots as JSON beside the encrypted tokens.</summary>
public interface IInstagramConnectionStore
{
    Task<IReadOnlyList<InstagramConnection>> ListAsync(Guid websiteId, CancellationToken cancellationToken = default);
    Task<InstagramConnection?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task SaveAsync(InstagramConnection connection, CancellationToken cancellationToken = default);
    Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task SaveSnapshotAsync(InstagramFeedSnapshot snapshot, CancellationToken cancellationToken = default);
    Task<InstagramFeedSnapshot?> GetSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default);
    Task DeleteSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default);

    /// <summary>Render path: connections from memory (loaded once, refreshed on every write). No I/O after the first call.</summary>
    IReadOnlyList<InstagramConnection> ListCached(Guid websiteId);

    /// <summary>Render path: one connection from memory.</summary>
    InstagramConnection? FindCached(Guid connectionId);

    /// <summary>Render path: the last saved snapshot, read synchronously. Snapshots are replaced atomically, so no lock is needed.</summary>
    InstagramFeedSnapshot? ReadSnapshot(Guid connectionId);

    /// <summary>Every connection on this install, whatever website it belongs to. For the background sync only.</summary>
    Task<IReadOnlyList<InstagramConnection>> ListAllInternalAsync(CancellationToken cancellationToken = default);
}

public sealed class InstagramConnectionStore : IInstagramConnectionStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private readonly string _root;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private volatile IReadOnlyList<InstagramConnection>? _cached;

    public InstagramConnectionStore(IHostEnvironment environment)
    {
        _root = Path.Combine(environment.ContentRootPath, "umbraco", "Data", "UMBFY.StarterKit", "instagram");
    }

    public async Task<IReadOnlyList<InstagramConnection>> ListAsync(Guid websiteId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<InstagramConnection> all = await ReadAllAsync(cancellationToken).ConfigureAwait(false);
        return all.Where(c => c.WebsiteId == websiteId).OrderBy(c => c.Username, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    /// <summary>Every connection on this install (background sync).</summary>
    public Task<IReadOnlyList<InstagramConnection>> ListAllInternalAsync(CancellationToken cancellationToken = default) =>
        ReadAllAsync(cancellationToken);

    public async Task<InstagramConnection?> GetAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<InstagramConnection> all = await ReadAllAsync(cancellationToken).ConfigureAwait(false);
        return all.FirstOrDefault(c => c.ConnectionId == connectionId);
    }

    public async Task SaveAsync(InstagramConnection connection, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<InstagramConnection> all = (await ReadAllUnlockedAsync(cancellationToken).ConfigureAwait(false)).ToList();
            int index = all.FindIndex(c => c.ConnectionId == connection.ConnectionId);
            if (index >= 0)
            {
                all[index] = connection;
            }
            else
            {
                all.Add(connection);
            }

            await WriteAllUnlockedAsync(all, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            List<InstagramConnection> all = (await ReadAllUnlockedAsync(cancellationToken).ConfigureAwait(false))
                .Where(c => c.ConnectionId != connectionId)
                .ToList();
            await WriteAllUnlockedAsync(all, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        await DeleteSnapshotAsync(connectionId, cancellationToken).ConfigureAwait(false);
    }

    public async Task SaveSnapshotAsync(InstagramFeedSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        Directory.CreateDirectory(SnapshotsRoot());
        string path = SnapshotPath(snapshot.ConnectionId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // Write then rename, so a page reading the snapshot never sees a half-written file.
            string tmp = path + ".tmp";
            await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(snapshot, JsonOptions), cancellationToken)
                .ConfigureAwait(false);
            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<InstagramFeedSnapshot?> GetSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        string path = SnapshotPath(connectionId);
        if (!File.Exists(path))
        {
            return null;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await using FileStream stream = File.OpenRead(path);
            return await JsonSerializer.DeserializeAsync<InstagramFeedSnapshot>(stream, JsonOptions, cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task DeleteSnapshotAsync(Guid connectionId, CancellationToken cancellationToken = default)
    {
        string path = SnapshotPath(connectionId);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        finally
        {
            _gate.Release();
        }

        await Task.CompletedTask.ConfigureAwait(false);
    }

    public IReadOnlyList<InstagramConnection> ListCached(Guid websiteId) =>
        LoadCached().Where(c => c.WebsiteId == websiteId).ToArray();

    public InstagramConnection? FindCached(Guid connectionId) =>
        LoadCached().FirstOrDefault(c => c.ConnectionId == connectionId);

    public InstagramFeedSnapshot? ReadSnapshot(Guid connectionId)
    {
        string path = SnapshotPath(connectionId);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<InstagramFeedSnapshot>(File.ReadAllText(path), JsonOptions);
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return null;
        }
    }

    private IReadOnlyList<InstagramConnection> LoadCached()
    {
        IReadOnlyList<InstagramConnection>? cached = _cached;
        if (cached is not null)
        {
            return cached;
        }

        string path = ConnectionsPath();
        try
        {
            cached = File.Exists(path)
                ? JsonSerializer.Deserialize<List<InstagramConnection>>(File.ReadAllText(path), JsonOptions) ?? []
                : [];
        }
        catch (Exception ex) when (ex is IOException or JsonException)
        {
            return [];
        }

        _cached = cached;
        return cached;
    }

    private async Task<IReadOnlyList<InstagramConnection>> ReadAllAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReadAllUnlockedAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IReadOnlyList<InstagramConnection>> ReadAllUnlockedAsync(CancellationToken cancellationToken)
    {
        string path = ConnectionsPath();
        if (!File.Exists(path))
        {
            return [];
        }

        await using FileStream stream = File.OpenRead(path);
        return await JsonSerializer.DeserializeAsync<List<InstagramConnection>>(stream, JsonOptions, cancellationToken)
                   .ConfigureAwait(false)
               ?? [];
    }

    private async Task WriteAllUnlockedAsync(IReadOnlyList<InstagramConnection> connections, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(_root);
        string path = ConnectionsPath();
        string tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, JsonSerializer.Serialize(connections, JsonOptions), cancellationToken)
            .ConfigureAwait(false);
        File.Move(tmp, path, overwrite: true);
        _cached = connections.ToArray();
    }

    private string ConnectionsPath() => Path.Combine(_root, "connections.json");
    private string SnapshotsRoot() => Path.Combine(_root, "snapshots");
    private string SnapshotPath(Guid connectionId) => Path.Combine(SnapshotsRoot(), connectionId.ToString("N") + ".json");
}
