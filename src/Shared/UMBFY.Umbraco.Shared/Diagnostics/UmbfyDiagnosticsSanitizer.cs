using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.Shared.Diagnostics;

/// <summary>Strips or rejects diagnostics values that look like secrets.</summary>
public static partial class UmbfyDiagnosticsSanitizer
{
    /// <summary>Credential-bearing field names (keys/labels).</summary>
    [GeneratedRegex(
        @"ConnectionString|Password|Secret|ApiKey|AccessToken|RefreshToken|Authorization|Cookie",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CredentialNamePattern();

    /// <summary>Values that look like secrets or connection material (includes Redis URIs).</summary>
    [GeneratedRegex(
        @"ConnectionString|Password|Secret|ApiKey|AccessToken|RefreshToken|Authorization|Cookie|Redis",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecretValuePattern();

    public static bool LooksSensitiveKey(string? keyOrLabel)
    {
        if (string.IsNullOrWhiteSpace(keyOrLabel))
        {
            return false;
        }

        return CredentialNamePattern().IsMatch(keyOrLabel);
    }

    public static bool LooksSensitiveValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        // Boolean / short flags (yes/no/true/false) are never treated as secrets.
        if (value.Equals("yes", StringComparison.OrdinalIgnoreCase)
            || value.Equals("no", StringComparison.OrdinalIgnoreCase)
            || value.Equals("true", StringComparison.OrdinalIgnoreCase)
            || value.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!SecretValuePattern().IsMatch(value))
        {
            return false;
        }

        // Require connection-string-like shape when the Redis/secret token appears in a value.
        return value.Contains('=', StringComparison.Ordinal)
            || value.Contains("://", StringComparison.Ordinal)
            || value.Length > 40;
    }

    public static bool LooksSensitive(string? keyOrValue) =>
        LooksSensitiveKey(keyOrValue) || LooksSensitiveValue(keyOrValue);

    public static UmbfyDiagnosticsSnapshot Sanitize(UmbfyDiagnosticsSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);

        var entries = new List<UmbfyDiagnosticsEntry>(snapshot.Entries.Count);
        foreach (UmbfyDiagnosticsEntry entry in snapshot.Entries)
        {
            if (entry.Sensitivity != UmbfyDiagnosticsSensitivity.Public)
            {
                continue;
            }

            if (LooksSensitiveKey(entry.Key)
                || LooksSensitiveKey(entry.Label)
                || LooksSensitiveValue(entry.Value))
            {
                continue;
            }

            entries.Add(entry);
        }

        return new UmbfyDiagnosticsSnapshot
        {
            PackageId = snapshot.PackageId,
            PackageName = snapshot.PackageName,
            GeneratedUtc = snapshot.GeneratedUtc,
            Entries = entries,
            Disclaimer = string.IsNullOrWhiteSpace(snapshot.Disclaimer)
                ? UmbfyDiagnosticsSnapshot.DefaultDisclaimer
                : snapshot.Disclaimer,
        };
    }
}
