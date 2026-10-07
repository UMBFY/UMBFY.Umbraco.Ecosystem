using System.Security.Cryptography;
using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

/// <summary>
/// Deterministic finding identity. Same baseline lineage + logical change → same signature.
/// </summary>
public static class DriftFindingSignature
{
    public static string Compute(
        Guid environmentId,
        Guid baselineLineageId,
        SnapshotItemKind kind,
        string logicalOrStableIdentity,
        DifferenceState differenceState,
        IEnumerable<string>? fieldPaths = null)
    {
        var builder = new StringBuilder();
        builder.Append(environmentId.ToString("D"));
        builder.Append('|');
        builder.Append(baselineLineageId.ToString("D"));
        builder.Append('|');
        builder.Append((int)kind);
        builder.Append('|');
        builder.Append(logicalOrStableIdentity.Trim());
        builder.Append('|');
        builder.Append((int)differenceState);
        builder.Append('|');
        foreach (string path in (fieldPaths ?? Array.Empty<string>())
                     .Where(p => !string.IsNullOrWhiteSpace(p))
                     .Select(p => p.Trim())
                     .Distinct(StringComparer.Ordinal)
                     .OrderBy(p => p, StringComparer.Ordinal))
        {
            builder.Append(path);
            builder.Append(';');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
