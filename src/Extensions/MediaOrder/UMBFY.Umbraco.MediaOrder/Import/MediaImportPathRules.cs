using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.MediaOrder.Import;

/// <summary>
/// Validation and naming rules for paths sent by the browser during a folder import. Paths are user-supplied names
/// relative to the selected folder; they never touch the server file system, but they still must not contain
/// traversal segments, control characters or absurd lengths.
/// </summary>
public static class MediaImportPathRules
{
    public const int MaxSegmentLength = 255;
    public const int MaxPathLength = 1000;

    private static readonly HashSet<string> SystemFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ".DS_Store", "Thumbs.db", "desktop.ini", "Icon\r", "ehthumbs.db", ".localized",
    };

    /// <summary>Splits and validates a relative path. Returns null with a reason when the path is unsafe.</summary>
    public static string[]? TrySplit(string? relativePath, out string? reason)
    {
        reason = null;
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            reason = "The path is empty.";
            return null;
        }

        string normalised = relativePath.Replace('\\', '/');
        if (normalised.Length > MaxPathLength)
        {
            reason = "The path is too long.";
            return null;
        }

        if (normalised.StartsWith('/') || (normalised.Length > 1 && normalised[1] == ':'))
        {
            reason = "Absolute paths are not allowed.";
            return null;
        }

        string[] segments = normalised.Split('/');
        foreach (string segment in segments)
        {
            string trimmed = segment.Trim();
            if (trimmed.Length == 0)
            {
                reason = "The path contains an empty folder name.";
                return null;
            }

            if (trimmed is "." or "..")
            {
                reason = "Relative folder references (\".\" or \"..\") are not allowed.";
                return null;
            }

            if (trimmed.Length > MaxSegmentLength)
            {
                reason = "A file or folder name is longer than 255 characters.";
                return null;
            }

            if (trimmed.Any(char.IsControl))
            {
                reason = "A file or folder name contains control characters.";
                return null;
            }
        }

        return segments.Select(s => s.Trim()).ToArray();
    }

    /// <summary>OS metadata files and hidden dot-files that should never become media.</summary>
    public static bool IsSystemOrHidden(string name) =>
        SystemFileNames.Contains(name) || name.StartsWith('.') || name.StartsWith("~$", StringComparison.Ordinal);

    /// <summary>Stable id for a folder of an import (the browser only sends files).</summary>
    public static string FolderId(IEnumerable<string> segments)
    {
        string key = string.Join('/', segments).ToUpperInvariant();
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return "d-" + Convert.ToHexString(hash, 0, 16).ToLowerInvariant();
    }

    /// <summary>Media name for a file: the file name without its extension (as Umbraco's own upload does).</summary>
    public static string MediaNameForFile(string fileName)
    {
        int dot = fileName.LastIndexOf('.');
        string name = dot > 0 ? fileName[..dot] : fileName;
        return string.IsNullOrWhiteSpace(name) ? fileName : name;
    }

    /// <summary>"Name", "Name (1)", "Name (2)" … — first that is not taken (case-insensitive).</summary>
    public static string UniqueName(string name, ISet<string> taken)
    {
        if (!taken.Contains(name))
            return name;

        for (int i = 1; i < 10000; i++)
        {
            string candidate = $"{name} ({i})";
            if (!taken.Contains(candidate))
                return candidate;
        }

        return $"{name} ({Guid.NewGuid():N})";
    }
}
