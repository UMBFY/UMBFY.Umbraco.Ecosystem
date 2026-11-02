namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public enum RecoveryFailureCode
{
    None = 0,
    RecoveryBaselineMissing = 1,
    PlanInvalid = 2,
    PlanStale = 3,
    ApprovalInvalid = 4,
    ApprovalFingerprintMismatch = 5,
    TargetLocked = 6,
    IdentityMismatch = 7,
    SnapshotIntegrityFailure = 8,
    CapabilityUnsupported = 9,
    StepPreconditionFailed = 10,
    MutationFailed = 11,
    ProductionConfirmationRequired = 12,
    Unauthorized = 13,
    UnexpectedFailure = 14,
    DestructiveAcknowledgementRequired = 15,
    CriticalAcknowledgementRequired = 16,
    AssessmentNotEligible = 17,
    PlanBlocked = 18,
}
