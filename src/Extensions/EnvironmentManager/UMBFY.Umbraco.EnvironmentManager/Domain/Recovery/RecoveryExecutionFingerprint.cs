using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

/// <summary>
/// Deterministic recovery execution definition fingerprint.
/// Derived from plan fingerprint + ordered step fingerprints + policy/schema (no timestamps).
/// </summary>
public static class RecoveryExecutionFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        string recoveryPlanFingerprint,
        IEnumerable<string> orderedPlanStepFingerprints)
    {
        var sb = new StringBuilder();
        sb.Append("rschema=").Append(schemaVersion ?? string.Empty).Append('\n');
        sb.Append("rpolicy=").Append(policyVersion ?? string.Empty).Append('\n');
        sb.Append("planFp=").Append(recoveryPlanFingerprint ?? string.Empty).Append('\n');
        foreach (string stepFp in (orderedPlanStepFingerprints ?? Array.Empty<string>()))
        {
            sb.Append("stepFp=").Append(stepFp).Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(sb.ToString());
    }
}
