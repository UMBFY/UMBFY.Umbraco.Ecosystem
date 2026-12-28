using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>
/// Deterministic SHA-256 hex fingerprints for knowledge items and source-level aggregates.
/// Never logs the text payload.
/// </summary>
public static class KnowledgeFingerprint
{
    public static string ComputeItem(
        Guid contentKey,
        string? culture,
        string? sourceRevision,
        string propertyAlias,
        Guid blockElementKey,
        string? text)
    {
        string payload = string.Join(
            '\n',
            contentKey.ToString("D"),
            culture?.Trim() ?? string.Empty,
            sourceRevision?.Trim() ?? string.Empty,
            propertyAlias?.Trim() ?? string.Empty,
            blockElementKey.ToString("D"),
            text ?? string.Empty);
        return Sha256Hex(payload);
    }

    /// <summary>
    /// Source-level fingerprint over ordered item fingerprints (stable sort by contentKey, propertyAlias,
    /// blockElementKey, culture, then item fingerprint).
    /// </summary>
    public static string ComputeSource(IEnumerable<string> orderedItemFingerprints)
    {
        ArgumentNullException.ThrowIfNull(orderedItemFingerprints);
        string payload = string.Join('\n', orderedItemFingerprints);
        return Sha256Hex(payload);
    }

    public static string Sha256Hex(string value)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value ?? string.Empty));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
