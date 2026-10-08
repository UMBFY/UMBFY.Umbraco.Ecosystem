namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

public sealed class ApprovalRequirement
{
    public ApprovalRequirement(
        bool required,
        int minimumApprovals,
        bool selfApprovalAllowed,
        bool destructiveAcknowledgementRequired,
        bool criticalAcknowledgementRequired,
        IEnumerable<string> reasons)
    {
        Required = required;
        MinimumApprovals = Math.Max(0, minimumApprovals);
        SelfApprovalAllowed = selfApprovalAllowed;
        DestructiveAcknowledgementRequired = destructiveAcknowledgementRequired;
        CriticalAcknowledgementRequired = criticalAcknowledgementRequired;
        Reasons = (reasons ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
    }

    public bool Required { get; }
    public int MinimumApprovals { get; }
    public bool SelfApprovalAllowed { get; }
    public bool DestructiveAcknowledgementRequired { get; }
    public bool CriticalAcknowledgementRequired { get; }
    public IReadOnlyList<string> Reasons { get; }
}
