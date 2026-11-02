using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Deterministic fingerprint excluding assessment id, timestamps, and actor.</summary>
public static class RecoveryAssessmentFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        string deploymentFingerprint,
        string planFingerprint,
        string? baselineSnapshotFingerprint,
        string? observedSnapshotFingerprint,
        RecoveryAssessmentStatus status,
        RecoveryMode mode,
        RecoveryAssessmentSummary summary,
        IEnumerable<RecoveryChange> applied,
        IEnumerable<RecoveryChange> unapplied,
        IEnumerable<RecoveryChange> subsequent,
        IEnumerable<RecoveryChange> conflicts,
        IEnumerable<RecoveryFinding> findings,
        IEnumerable<RecoveryRecommendedOperation> recommended)
    {
        var sb = new StringBuilder();
        sb.Append("rschema=").Append(schemaVersion).Append('\n');
        sb.Append("rpolicy=").Append(policyVersion).Append('\n');
        sb.Append("deploymentFp=").Append(deploymentFingerprint).Append('\n');
        sb.Append("planFp=").Append(planFingerprint).Append('\n');
        sb.Append("baselineFp=").Append(baselineSnapshotFingerprint ?? string.Empty).Append('\n');
        sb.Append("observedFp=").Append(observedSnapshotFingerprint ?? string.Empty).Append('\n');
        sb.Append("status=").Append(status).Append('\n');
        sb.Append("mode=").Append(mode).Append('\n');
        sb.Append("summary=")
            .Append(summary.AppliedCount).Append(',')
            .Append(summary.UnappliedCount).Append(',')
            .Append(summary.SubsequentCount).Append(',')
            .Append(summary.ConflictCount).Append(',')
            .Append(summary.BlockingCount).Append(',')
            .Append(summary.WarningCount).Append(',')
            .Append(summary.RecommendedStepCount).Append('\n');

        AppendChanges(sb, "applied", applied);
        AppendChanges(sb, "unapplied", unapplied);
        AppendChanges(sb, "subsequent", subsequent);
        AppendChanges(sb, "conflict", conflicts);

        foreach (RecoveryFinding finding in findings
                     .OrderBy(f => f.Code, StringComparer.Ordinal)
                     .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
                     .ThenBy(f => f.FieldPath ?? string.Empty, StringComparer.Ordinal)
                     .ThenBy(f => f.Message, StringComparer.Ordinal))
        {
            sb.Append("finding=")
                .Append(finding.Code).Append('|')
                .Append(finding.Severity).Append('|')
                .Append(finding.Identity ?? string.Empty).Append('|')
                .Append(finding.FieldPath ?? string.Empty).Append('|')
                .Append(finding.Expected ?? string.Empty).Append('|')
                .Append(finding.Observed ?? string.Empty).Append('\n');
        }

        foreach (RecoveryRecommendedOperation op in recommended
                     .OrderBy(o => o.StableKey, StringComparer.Ordinal)
                     .ThenBy(o => o.Operation))
        {
            sb.Append("recommend=")
                .Append(op.Operation).Append('|')
                .Append(op.Kind).Append('|')
                .Append(op.StableKey).Append('|')
                .Append(op.BaselineFingerprint ?? string.Empty).Append('|')
                .Append(op.ExpectedFingerprint ?? string.Empty).Append('|')
                .Append(op.ObservedFingerprint ?? string.Empty).Append('|')
                .Append(op.BlockedReason ?? string.Empty).Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }

    private static void AppendChanges(StringBuilder sb, string label, IEnumerable<RecoveryChange> changes)
    {
        foreach (RecoveryChange change in changes
                     .OrderBy(c => c.StableKey, StringComparer.Ordinal)
                     .ThenBy(c => c.OriginalOperation)
                     .ThenBy(c => c.Classification))
        {
            sb.Append(label).Append('=')
                .Append(change.Classification).Append('|')
                .Append(change.OriginalOperation).Append('|')
                .Append(change.Kind).Append('|')
                .Append(change.StableKey).Append('|')
                .Append(change.BaselineFingerprint ?? string.Empty).Append('|')
                .Append(change.ExpectedFingerprint ?? string.Empty).Append('|')
                .Append(change.ObservedFingerprint ?? string.Empty).Append('\n');
        }
    }
}
