namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

/// <summary>ENV-09 gate input. Eligible means governance is satisfied — it does not execute.</summary>
public enum ExecutionEligibilityStatus
{
    Eligible = 0,
    NotApproved = 1,
    Rejected = 2,
    Invalidated = 3,
    Stale = 4,
    Blocked = 5,
    PreflightFailed = 6,
    IdentityMismatch = 7,
    ApprovalExpired = 8,
    Cancelled = 9,
    Pending = 10,
}
