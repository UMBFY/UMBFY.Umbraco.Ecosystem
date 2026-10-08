using System.Security.Cryptography;
using System.Text;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Deterministic deployment definition fingerprint (excludes timestamps/statuses).</summary>
public static class DeploymentFingerprint
{
    public static string Compute(
        string schemaVersion,
        string policyVersion,
        Guid planId,
        string planFingerprint,
        string targetEnvironmentIdentity,
        IEnumerable<string> orderedPlanStepFingerprints)
    {
        var sb = new StringBuilder();
        sb.Append(schemaVersion).Append('|')
            .Append(policyVersion).Append('|')
            .Append(planId.ToString("D")).Append('|')
            .Append(planFingerprint).Append('|')
            .Append(targetEnvironmentIdentity ?? string.Empty).Append('|');
        foreach (string stepFp in orderedPlanStepFingerprints)
        {
            sb.Append(stepFp).Append(';');
        }

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
