using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Deterministic SHA-256 fingerprint helpers for snapshot items and snapshots.
/// Does not use runtime hash codes.
/// </summary>
public static class SnapshotFingerprint
{
    public static string ComputeItemFingerprint(
        string schemaVersion,
        SnapshotItemKind kind,
        string identity,
        string canonicalData)
    {
        var payload = string.Join(
            '\n',
            schemaVersion,
            kind.ToString(),
            identity,
            canonicalData ?? string.Empty);
        return Sha256Hex(payload);
    }

    public static string ComputeSnapshotFingerprint(
        string schemaVersion,
        IEnumerable<SnapshotItem> items)
    {
        IOrderedEnumerable<SnapshotItem> ordered = items
            .OrderBy(i => i.Kind)
            .ThenBy(i => i.StableKey, StringComparer.Ordinal);

        var builder = new StringBuilder();
        builder.Append(schemaVersion);
        builder.Append('\n');
        foreach (SnapshotItem item in ordered)
        {
            builder.Append((int)item.Kind);
            builder.Append('|');
            builder.Append(item.StableKey);
            builder.Append('|');
            builder.Append(item.Fingerprint);
            builder.Append('\n');
        }

        return Sha256Hex(builder.ToString());
    }

    public static string Sha256Hex(string value)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(value);
        byte[] hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
