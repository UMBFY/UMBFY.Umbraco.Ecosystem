using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>Deterministic fingerprint excluding plan id, timestamps, actor, and approval ids.</summary>
public static class RecoveryPlanFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        string deploymentFingerprint,
        string planFingerprint,
        string assessmentFingerprint,
        RecoveryPlanStatus status,
        RecoveryMode mode,
        ImpactRiskLevel riskLevel,
        bool destructive,
        string? expectedStateDescriptor,
        IEnumerable<RecoveryPlanStep> steps,
        IEnumerable<RecoveryFinding> findings)
    {
        var sb = new StringBuilder();
        sb.Append("rschema=").Append(schemaVersion).Append('\n');
        sb.Append("rpolicy=").Append(policyVersion).Append('\n');
        sb.Append("deploymentFp=").Append(deploymentFingerprint).Append('\n');
        sb.Append("planFp=").Append(planFingerprint).Append('\n');
        sb.Append("assessmentFp=").Append(assessmentFingerprint).Append('\n');
        sb.Append("status=").Append(status).Append('\n');
        sb.Append("mode=").Append(mode).Append('\n');
        sb.Append("risk=").Append(riskLevel).Append('\n');
        sb.Append("destructive=").Append(destructive ? '1' : '0').Append('\n');
        sb.Append("expected=").Append(expectedStateDescriptor ?? string.Empty).Append('\n');

        foreach (RecoveryPlanStep step in steps
                     .OrderBy(s => s.Sequence)
                     .ThenBy(s => s.StableKey, StringComparer.Ordinal))
        {
            sb.Append("step=")
                .Append(step.Sequence).Append('|')
                .Append(step.Fingerprint).Append('|')
                .Append(step.Operation).Append('|')
                .Append(step.StableKey).Append('|')
                .Append(step.BlockedReason ?? string.Empty).Append('\n');
        }

        foreach (RecoveryFinding finding in findings
                     .OrderBy(f => f.Code, StringComparer.Ordinal)
                     .ThenBy(f => f.Identity ?? string.Empty, StringComparer.Ordinal)
                     .ThenBy(f => f.Message, StringComparer.Ordinal))
        {
            sb.Append("finding=")
                .Append(finding.Code).Append('|')
                .Append(finding.Severity).Append('|')
                .Append(finding.Identity ?? string.Empty).Append('|')
                .Append(finding.Message).Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }

    public static string ComputeStep(
        RecoveryOperation operation,
        SnapshotItemKind kind,
        string stableKey,
        string? expectedFingerprint,
        string? baselineFingerprint,
        string? observedFingerprint,
        string? canonicalData,
        IEnumerable<string> dependencyStableKeys,
        string? blockedReason)
    {
        var sb = new StringBuilder();
        sb.Append((int)operation).Append('|');
        sb.Append((int)kind).Append('|');
        sb.Append(stableKey).Append('|');
        sb.Append(expectedFingerprint ?? string.Empty).Append('|');
        sb.Append(baselineFingerprint ?? string.Empty).Append('|');
        sb.Append(observedFingerprint ?? string.Empty).Append('|');
        sb.Append(canonicalData ?? string.Empty).Append('|');
        sb.Append(blockedReason ?? string.Empty).Append('|');
        sb.Append(string.Join(',', dependencyStableKeys.OrderBy(k => k, StringComparer.Ordinal)));
        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }
}
