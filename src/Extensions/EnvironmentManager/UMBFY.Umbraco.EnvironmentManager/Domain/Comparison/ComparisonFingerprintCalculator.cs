using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Deterministic comparison fingerprint. Excludes comparison ID and CreatedUtc.
/// </summary>
public static class ComparisonFingerprintCalculator
{
    public static string Compute(
        string comparisonSchemaVersion,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        IEnumerable<EnvironmentDifference> differences)
    {
        var builder = new StringBuilder();
        builder.Append(comparisonSchemaVersion.Trim());
        builder.Append('\n');
        builder.Append(sourceSnapshotFingerprint.Trim());
        builder.Append('\n');
        builder.Append(targetSnapshotFingerprint.Trim());
        builder.Append('\n');

        foreach (EnvironmentDifference difference in EnvironmentComparison.OrderDifferences(differences))
        {
            builder.Append((int)difference.Kind);
            builder.Append('|');
            builder.Append((int)difference.State);
            builder.Append('|');
            builder.Append((int)difference.MatchConfidence);
            builder.Append('|');
            builder.Append(difference.StableKey);
            builder.Append('|');
            builder.Append(difference.SourceIdentity ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.TargetIdentity ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.LogicalIdentity ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.SourceFingerprint ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.TargetFingerprint ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.Conflict?.Code ?? string.Empty);
            builder.Append('|');
            builder.Append(difference.UnknownReasonCode ?? string.Empty);
            builder.Append('|');
            foreach (FieldDifference field in difference.FieldDifferences.OrderBy(f => f.Path, StringComparer.Ordinal))
            {
                builder.Append(field.Path);
                builder.Append('=');
                builder.Append((int)field.ChangeType);
                builder.Append(':');
                builder.Append(field.SourceValue ?? string.Empty);
                builder.Append('>');
                builder.Append(field.TargetValue ?? string.Empty);
                builder.Append(';');
            }

            builder.Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }
}
