using System.Security.Cryptography;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>Reads the files of an item, and stores received ones under the rules this site has for uploads.</summary>
public sealed class ContentFileStore(
    ContentSnapshotReader reader,
    MediaFileManager files,
    IFileStreamSecurityValidator security,
    IOptionsMonitor<ContentSettings> settings)
{
    /// <summary>In the media folder. Emptying it only means that older deployments can no longer put a replaced file back.</summary>
    public const string ReplacedFolder = "umbfy-replaced";

    /// <returns>Null unless the item has that file.</returns>
    public Task<Stream?> OpenAsync(SnapshotItemKind kind, Guid key, string path) => reader.OpenFileAsync(kind, key, path);

    /// <returns>Null when the file is stored, otherwise why not.</returns>
    public async Task<string?> SaveAsync(string path, string sha256, Stream content, CancellationToken cancellationToken = default)
    {
        if (!IsSafePath(path))
        {
            return "The file path is not valid.";
        }

        if (!settings.CurrentValue.IsFileAllowedForUpload(Path.GetExtension(path).TrimStart('.')))
        {
            return $"This site does not allow files like {Path.GetFileName(path)}.";
        }

        // To disk first: the media file system can be remote storage, and a wrong file must not replace a good one.
        string temporary = Path.GetTempFileName();
        try
        {
            await using var buffer = new FileStream(temporary, FileMode.Create, FileAccess.ReadWrite, FileShare.None, 81920, useAsync: true);
            await content.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            buffer.Position = 0;
            string actual = Convert.ToHexStringLower(await SHA256.HashDataAsync(buffer, cancellationToken).ConfigureAwait(false));
            if (!string.Equals(actual, sha256, StringComparison.OrdinalIgnoreCase))
            {
                return $"{Path.GetFileName(path)} did not arrive as it was sent.";
            }

            buffer.Position = 0;
            if (!security.IsConsideredSafe(buffer))
            {
                return $"This site refused {Path.GetFileName(path)} as unsafe.";
            }

            // Not in its place yet: the step that changes the item does that, so a refused step changes nothing.
            buffer.Position = 0;
            files.FileSystem.AddFile(IncomingPath(path, actual), buffer, overrideIfExists: true);
            return null;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    /// <summary>
    /// Puts the file in its place, from what was received or, when rolling back, from the copy that was kept when a
    /// deployment replaced it. False when this site does not have that content.
    /// </summary>
    public bool Ensure(ContentPayloadFile file)
    {
        if (HashOf(file.Path) == file.Sha256)
        {
            return true;
        }

        string incoming = IncomingPath(file.Path, file.Sha256);
        bool received = HashOf(incoming) == file.Sha256;
        string from = received ? incoming : KeptPath(file.Path, file.Sha256);
        if (!received && HashOf(from) != file.Sha256)
        {
            return false;
        }

        KeepForRollback(file.Path, file.Sha256);
        using (Stream copy = files.FileSystem.OpenFile(from))
        {
            files.FileSystem.AddFile(file.Path, copy, overrideIfExists: true);
        }

        if (received)
        {
            files.FileSystem.DeleteFile(incoming);
        }

        return true;
    }

    private void KeepForRollback(string path, string newHash)
    {
        if (HashOf(path) is not string old || old == newHash || files.FileSystem.FileExists(KeptPath(path, old)))
        {
            return;
        }

        using Stream current = files.FileSystem.OpenFile(path);
        files.FileSystem.AddFile(KeptPath(path, old), current, overrideIfExists: true);
    }

    private static string KeptPath(string path, string sha256) => $"{ReplacedFolder}/{sha256}{Path.GetExtension(path)}";

    /// <summary>By path too, because two items can have the same picture.</summary>
    private static string IncomingPath(string path, string sha256) =>
        $"{ReplacedFolder}/incoming-{SnapshotFingerprint.Sha256Hex(path + "|" + sha256)}{Path.GetExtension(path)}";

    private string? HashOf(string path)
    {
        if (!files.FileSystem.FileExists(path))
        {
            return null;
        }

        using Stream stream = files.FileSystem.OpenFile(path);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Relative, and without a way out of the media folder.</summary>
    public static bool IsSafePath(string? path) =>
        !string.IsNullOrWhiteSpace(path)
        && path.Length <= 1000
        && !path.Contains('\\')
        && !path.Contains(':')
        && !path.StartsWith('/')
        && !path.Any(char.IsControl)
        && path.Split('/').All(part => part.Length > 0 && part is not ("." or ".."));
}
