namespace UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

public enum ApprovalEventKind
{
    ApprovalRequested = 0,
    ApprovalGranted = 1,
    ApprovalRejected = 2,
    ApprovalCancelled = 3,
    ApprovalInvalidated = 4,
    ApprovalExpired = 5,
    DestructiveRiskAcknowledged = 6,
    CriticalRiskAcknowledged = 7,
}
