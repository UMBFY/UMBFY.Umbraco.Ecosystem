using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>Deterministic approval request fingerprint (excludes request id / timestamps).</summary>
public static class ApprovalFingerprint
{
    public static string ComputeRequest(
        string schemaVersion,
        string policyVersion,
        Guid planId,
        string planFingerprint,
        int minimumApprovals,
        bool selfApprovalAllowed,
        bool destructiveAcknowledgementRequired,
        bool criticalAcknowledgementRequired)
    {
        var builder = new StringBuilder();
        builder.Append(schemaVersion).Append('\n');
        builder.Append(policyVersion).Append('\n');
        builder.Append(planId.ToString("D")).Append('\n');
        builder.Append(planFingerprint).Append('\n');
        builder.Append(minimumApprovals).Append('\n');
        builder.Append(selfApprovalAllowed ? '1' : '0').Append('\n');
        builder.Append(destructiveAcknowledgementRequired ? '1' : '0').Append('\n');
        builder.Append(criticalAcknowledgementRequired ? '1' : '0').Append('\n');
        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }
}
