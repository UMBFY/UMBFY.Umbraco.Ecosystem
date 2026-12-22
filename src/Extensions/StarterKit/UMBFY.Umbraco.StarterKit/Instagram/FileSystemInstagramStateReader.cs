using System.Text.Json;
using Microsoft.Extensions.Hosting;

namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>
/// Reads whatever the file-backed store left on disk, as raw payloads. Used by the one-time import into the site
/// database, and by tests. It decrypts nothing and writes nothing.
/// </summary>
public class FileSystemInstagramStateReader
{
    private readonly string _root;

    public FileSystemInstagramStateReader(IHostEnvironment environment)
        : this(Path.Combine(environment.ContentRootPath, "umbraco", "Data", "UMBFY.StarterKit", "instagram"))
    {
    }

    internal FileSystemInstagramStateReader(string root) => _root = root;

    public virtual string? ReadConnectionsJson() => ReadText(Path.Combine(_root, "connections.json"));

    public virtual string? ReadProtectedToken(Guid connectionId) =>
        ReadText(Path.Combine(_root, "tokens", connectionId.ToString("N") + ".token"));

    public virtual string? ReadSnapshotJson(Guid connectionId) =>
        ReadText(Path.Combine(_root, "snapshots", connectionId.ToString("N") + ".json"));

    /// <summary>The connections the file store knows about, read from connections.json.</summary>
    public virtual IReadOnlyList<Guid> ConnectionIds()
    {
        string? json = ReadConnectionsJson();
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            List<InstagramConnection> connections =
                JsonSerializer.Deserialize<List<InstagramConnection>>(json) ?? [];
            return connections.Select(c => c.ConnectionId).Where(id => id != Guid.Empty).Distinct().ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private static string? ReadText(string path)
    {
        try
        {
            return File.Exists(path) ? File.ReadAllText(path) : null;
        }
        catch (IOException)
        {
            return null;
        }
    }
}
