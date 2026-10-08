using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

/// <summary>Deterministic fingerprint excluding verification id, timestamps, and actor.</summary>
public static class VerificationFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        string deploymentFingerprint,
        string planFingerprint,
        string? expectedStateDescriptor,
        string observedSnapshotFingerprint,
        VerificationStatus status,
        VerificationSummary summary,
        IEnumerable<StepVerification> steps,
        IEnumerable<UnexpectedChange> unexpected,
        IEnumerable<VerificationFinding> findings)
    {
        var sb = new StringBuilder();
        sb.Append("vschema=").Append(schemaVersion).Append('\n');
        sb.Append("vpolicy=").Append(policyVersion).Append('\n');
        sb.Append("deploymentFp=").Append(deploymentFingerprint).Append('\n');
        sb.Append("planFp=").Append(planFingerprint).Append('\n');
        sb.Append("expected=").Append(expectedStateDescriptor ?? string.Empty).Append('\n');
        sb.Append("observedFp=").Append(observedSnapshotFingerprint).Append('\n');
        sb.Append("status=").Append(status).Append('\n');
        sb.Append("summary=")
            .Append(summary.TotalPlannedSteps).Append(',')
            .Append(summary.Matched).Append(',')
            .Append(summary.Mismatched).Append(',')
            .Append(summary.NotExecuted).Append(',')
            .Append(summary.Unverifiable).Append(',')
            .Append(summary.UnexpectedAdded).Append(',')
            .Append(summary.UnexpectedModified).Append(',')
            .Append(summary.UnexpectedRemoved).Append(',')
            .Append(summary.DependencyIssues).Append(',')
            .Append(summary.DriftFindings).Append(',')
            .Append(summary.Warnings).Append(',')
            .Append(summary.Errors).Append('\n');

        foreach (StepVerification step in steps.OrderBy(s => s.Sequence).ThenBy(s => s.PlanStepFingerprint, StringComparer.Ordinal))
        {
            sb.Append("step=")
                .Append(step.Sequence).Append('|')
                .Append(step.PlanStepFingerprint).Append('|')
                .Append(step.Status).Append('|')
                .Append(step.ExpectedState ?? string.Empty).Append('|')
                .Append(step.ObservedState ?? string.Empty).Append('\n');
        }

        foreach (UnexpectedChange change in unexpected
                     .OrderBy(c => c.Kind)
                     .ThenBy(c => c.Identity, StringComparer.Ordinal))
        {
            sb.Append("unexpected=")
                .Append(change.Kind).Append('|')
                .Append(change.Identity).Append('|')
                .Append(change.BaselineFingerprint ?? string.Empty).Append('|')
                .Append(change.ObservedFingerprint ?? string.Empty).Append('\n');
        }

        foreach (VerificationFinding finding in findings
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

        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }
}
