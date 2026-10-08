using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>
/// Explicit V1 approval policy. Controllers must not hard-code governance rules.
/// Extensible for multi-approver / environment-specific policies later.
/// </summary>
public sealed class ApprovalPolicy
{
    public ApprovalPolicy(
        string policyVersion,
        int standardRequiredApprovals = 1,
        int highRiskRequiredApprovals = 1,
        int destructiveRequiredApprovals = 1,
        bool requesterCanApproveOwnPlan = false,
        bool rejectionReasonRequired = true,
        bool anyRejectionRejectsRequest = true,
        TimeSpan? approvalValidity = null)
    {
        PolicyVersion = string.IsNullOrWhiteSpace(policyVersion) ? ApprovalPolicyVersion.CurrentLabel : policyVersion.Trim();
        StandardRequiredApprovals = Math.Max(1, standardRequiredApprovals);
        HighRiskRequiredApprovals = Math.Max(1, highRiskRequiredApprovals);
        DestructiveRequiredApprovals = Math.Max(1, destructiveRequiredApprovals);
        RequesterCanApproveOwnPlan = requesterCanApproveOwnPlan;
        RejectionReasonRequired = rejectionReasonRequired;
        AnyRejectionRejectsRequest = anyRejectionRejectsRequest;
        ApprovalValidity = approvalValidity;
    }

    public static ApprovalPolicy Default { get; } = new(ApprovalPolicyVersion.CurrentLabel);

    public string PolicyVersion { get; }
    public int StandardRequiredApprovals { get; }
    public int HighRiskRequiredApprovals { get; }
    public int DestructiveRequiredApprovals { get; }
    public bool RequesterCanApproveOwnPlan { get; }
    public bool RejectionReasonRequired { get; }
    public bool AnyRejectionRejectsRequest { get; }
    public TimeSpan? ApprovalValidity { get; }

    public int RequiredApprovalsFor(ImpactRiskLevel overallRisk, bool destructive) =>
        destructive
            ? DestructiveRequiredApprovals
            : overallRisk is ImpactRiskLevel.High or ImpactRiskLevel.Critical
                ? HighRiskRequiredApprovals
                : StandardRequiredApprovals;
}
