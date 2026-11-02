using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>Deterministic fingerprints for plans and steps (no plan id / timestamps / actor).</summary>
public static class PlanFingerprint
{
    public static string ComputePlan(
        string schemaVersion,
        string policyVersion,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        string impactFingerprint,
        PlanSelection selection,
        IEnumerable<PromotionStep> steps,
        IEnumerable<PlanBlocker> blockers,
        IEnumerable<PlanWarning> warnings)
    {
        var builder = new StringBuilder();
        builder.Append(schemaVersion).Append('\n');
        builder.Append(policyVersion).Append('\n');
        builder.Append(sourceSnapshotFingerprint).Append('\n');
        builder.Append(targetSnapshotFingerprint).Append('\n');
        builder.Append(comparisonFingerprint).Append('\n');
        builder.Append(dependencyGraphFingerprint).Append('\n');
        builder.Append(impactFingerprint).Append('\n');
        builder.Append(selection.FingerprintMaterial()).Append('\n');

        foreach (PromotionStep step in steps.OrderBy(s => s.Sequence).ThenBy(s => s.DifferenceStableKey, StringComparer.Ordinal))
        {
            builder.Append(step.Fingerprint).Append('\n');
        }

        foreach (PlanBlocker blocker in blockers
                     .OrderBy(b => b.Code, StringComparer.Ordinal)
                     .ThenBy(b => b.RelatedItem, StringComparer.Ordinal)
                     .ThenBy(b => b.Message, StringComparer.Ordinal))
        {
            builder.Append("B|").Append(blocker.Code).Append('|').Append(blocker.RelatedItem).Append('|').Append(blocker.Message).Append('\n');
        }

        foreach (PlanWarning warning in warnings
                     .OrderBy(w => w.Code, StringComparer.Ordinal)
                     .ThenBy(w => w.RelatedItem, StringComparer.Ordinal)
                     .ThenBy(w => w.Message, StringComparer.Ordinal))
        {
            builder.Append("W|").Append(warning.Code).Append('|').Append((int)warning.RiskLevel).Append('|')
                .Append(warning.RelatedItem).Append('|').Append(warning.Message).Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }

    public static string ComputeStep(
        PlanOperation operation,
        string differenceStableKey,
        string? sourceIdentity,
        string? targetIdentity,
        SelectionReason selectionReason,
        bool destructive,
        int riskScore,
        IEnumerable<StepCondition> preconditions,
        IEnumerable<StepCondition> postconditions,
        IEnumerable<string> dependencyStepStableKeys)
    {
        var builder = new StringBuilder();
        builder.Append((int)operation).Append('|');
        builder.Append(differenceStableKey).Append('|');
        builder.Append(sourceIdentity ?? string.Empty).Append('|');
        builder.Append(targetIdentity ?? string.Empty).Append('|');
        builder.Append((int)selectionReason).Append('|');
        builder.Append(destructive ? '1' : '0').Append('|');
        builder.Append(riskScore).Append('|');
        foreach (StepCondition c in preconditions.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal))
        {
            builder.Append("pre:").Append(c.Code).Append('=').Append(c.Message).Append(';');
        }

        builder.Append('|');
        foreach (StepCondition c in postconditions.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal))
        {
            builder.Append("post:").Append(c.Code).Append('=').Append(c.Message).Append(';');
        }

        builder.Append('|');
        builder.Append(string.Join(',', dependencyStepStableKeys.OrderBy(s => s, StringComparer.Ordinal)));
        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }
}
