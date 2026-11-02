using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Deterministic fingerprint for an impact analysis (no timestamps/ids).</summary>
public static class ImpactFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        IEnumerable<ImpactFinding> findings)
    {
        IOrderedEnumerable<ImpactFinding> ordered = findings
            .OrderBy(f => f.DifferenceStableKey, StringComparer.Ordinal)
            .ThenBy(f => (int)f.DifferenceState)
            .ThenBy(f => (int)f.Kind);

        var builder = new StringBuilder();
        builder.Append(schemaVersion);
        builder.Append('\n');
        builder.Append(policyVersion);
        builder.Append('\n');
        builder.Append(comparisonFingerprint);
        builder.Append('\n');
        builder.Append(dependencyGraphFingerprint);
        builder.Append('\n');
        foreach (ImpactFinding finding in ordered)
        {
            builder.Append(finding.DifferenceStableKey);
            builder.Append('|');
            builder.Append((int)finding.Kind);
            builder.Append('|');
            builder.Append((int)finding.DifferenceState);
            builder.Append('|');
            builder.Append((int)finding.ChangeNature);
            builder.Append('|');
            builder.Append(finding.RiskScore);
            builder.Append('|');
            builder.Append((int)finding.RiskLevel);
            builder.Append('|');
            builder.Append((int)finding.Disposition);
            builder.Append('|');
            builder.Append(finding.BlocksAutomaticPlanning ? '1' : '0');
            builder.Append('|');
            foreach (RiskFactor factor in finding.RiskFactors.OrderBy(x => x.Code, StringComparer.Ordinal).ThenBy(x => x.Message, StringComparer.Ordinal))
            {
                builder.Append(factor.Code);
                builder.Append('=');
                builder.Append(factor.Contribution);
                builder.Append(';');
            }

            builder.Append('|');
            builder.Append(string.Join(',', finding.DirectDependents.OrderBy(s => s, StringComparer.Ordinal)));
            builder.Append('|');
            builder.Append(string.Join(',', finding.TransitiveDependents.OrderBy(s => s, StringComparer.Ordinal)));
            builder.Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }
}
