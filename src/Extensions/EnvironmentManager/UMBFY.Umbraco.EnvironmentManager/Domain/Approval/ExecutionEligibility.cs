using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>Read-only ENV-09 gate. Eligible does not execute mutations.</summary>
public sealed class ExecutionEligibility
{
    public ExecutionEligibility(
        Guid planId,
        string planFingerprint,
        ExecutionEligibilityStatus status,
        Guid? approvalRequestId,
        IEnumerable<string> reasons,
        DateTimeOffset evaluatedUtc)
    {
        PlanId = planId;
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        Status = status;
        ApprovalRequestId = approvalRequestId;
        Reasons = (reasons ?? Array.Empty<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim())
            .Distinct(StringComparer.Ordinal)
            .OrderBy(r => r, StringComparer.Ordinal)
            .ToArray();
        EvaluatedUtc = evaluatedUtc;
    }

    public Guid PlanId { get; }
    public string PlanFingerprint { get; }
    public ExecutionEligibilityStatus Status { get; }
    public Guid? ApprovalRequestId { get; }
    public IReadOnlyList<string> Reasons { get; }
    public DateTimeOffset EvaluatedUtc { get; }

    public bool IsEligible => Status == ExecutionEligibilityStatus.Eligible;
}
