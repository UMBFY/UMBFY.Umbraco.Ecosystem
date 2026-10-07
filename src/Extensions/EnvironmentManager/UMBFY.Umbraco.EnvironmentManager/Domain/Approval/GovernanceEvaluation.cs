namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

public sealed class GovernanceEvaluation
{
    public GovernanceEvaluation(
        bool canRequestApproval,
        bool canApprove,
        bool canReject,
        bool canCancel,
        bool approvalSatisfied,
        ExecutionEligibilityStatus executionEligibility,
        IEnumerable<string> reasons,
        ApprovalRequirement? requirement = null)
    {
        CanRequestApproval = canRequestApproval;
        CanApprove = canApprove;
        CanReject = canReject;
        CanCancel = canCancel;
        ApprovalSatisfied = approvalSatisfied;
        ExecutionEligibility = executionEligibility;
        Reasons = (reasons ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
        Requirement = requirement;
    }

    public bool CanRequestApproval { get; }
    public bool CanApprove { get; }
    public bool CanReject { get; }
    public bool CanCancel { get; }
    public bool ApprovalSatisfied { get; }
    public ExecutionEligibilityStatus ExecutionEligibility { get; }
    public IReadOnlyList<string> Reasons { get; }
    public ApprovalRequirement? Requirement { get; }
}
