using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Instagram;

/// <summary>
/// Moves Instagram state written by an older install from disk into the site database, once.
/// </summary>
/// <remarks>
/// Storage became Database by default, so a site upgrading from a file-backed install would otherwise come up with
/// its connections missing. This copies them; it never deletes the files, so reverting the option restores the old
/// state exactly. Tokens are copied as their protected payloads so nothing is decrypted here — a payload this host
/// cannot decrypt stays unreadable, which is a DataProtection key-ring problem, not an import problem.
/// </remarks>
public interface IInstagramStateImporter
{
    Task<int> ImportAsync(CancellationToken cancellationToken = default);
}

public sealed class InstagramStateImporter : IInstagramStateImporter
{
    private readonly IKeyValueService _keyValues;
    private readonly FileSystemInstagramStateReader _files;
    private readonly IOptionsMonitor<StarterKitInstagramOptions> _options;
    private readonly ILogger<InstagramStateImporter> _logger;

    public InstagramStateImporter(
        IKeyValueService keyValues,
        FileSystemInstagramStateReader files,
        IOptionsMonitor<StarterKitInstagramOptions> options,
        ILogger<InstagramStateImporter> logger)
    {
        _keyValues = keyValues;
        _files = files;
        _options = options;
        _logger = logger;
    }

    public Task<int> ImportAsync(CancellationToken cancellationToken = default)
    {
        if (_options.CurrentValue.Storage != InstagramStorageMode.Database)
        {
            return Task.FromResult(0);
        }

        if (!string.IsNullOrEmpty(_keyValues.GetValue(InstagramStateKeys.ImportedFromDisk)))
        {
            return Task.FromResult(0);
        }

        // An install that already has connections in the database is not an upgrade from disk: do not touch it.
        if (!string.IsNullOrWhiteSpace(_keyValues.GetValue(InstagramStateKeys.Connections))
            || (_keyValues.FindByKeyPrefix(InstagramStateKeys.ConnectionPrefix)?.Count ?? 0) > 0)
        {
            _keyValues.SetValue(InstagramStateKeys.ImportedFromDisk, Mark("database already had connections"));
            return Task.FromResult(0);
        }

        string? connections = _files.ReadConnectionsJson();
        if (string.IsNullOrWhiteSpace(connections))
        {
            _keyValues.SetValue(InstagramStateKeys.ImportedFromDisk, Mark("nothing on disk"));
            return Task.FromResult(0);
        }

        int moved = 0;
        _keyValues.SetValue(InstagramStateKeys.Connections, connections);

        foreach (Guid connectionId in _files.ConnectionIds())
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? token = _files.ReadProtectedToken(connectionId);
            if (!string.IsNullOrWhiteSpace(token))
            {
                _keyValues.SetValue(InstagramStateKeys.Token(connectionId), token);
            }

            string? snapshot = _files.ReadSnapshotJson(connectionId);
            if (!string.IsNullOrWhiteSpace(snapshot))
            {
                _keyValues.SetValue(InstagramStateKeys.Snapshot(connectionId), snapshot);
            }

            moved++;
        }

        _keyValues.SetValue(InstagramStateKeys.ImportedFromDisk, Mark($"{moved} connection(s)"));
        _logger.LogInformation(
            "Instagram state imported from disk into the site database for {Count} connection(s). The files are left in place.",
            moved);
        return Task.FromResult(moved);
    }

    private static string Mark(string detail) =>
        $"{DateTimeOffset.UtcNow:O} {detail}";
}
