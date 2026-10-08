namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public enum DeploymentFailureCode
{
    None = 0,
    PlanInvalid = 1,
    ApprovalInvalid = 2,
    PlanStale = 3,
    IdentityMismatch = 4,
    PreflightFailed = 5,
    TargetLocked = 6,
    CapabilityUnsupported = 7,
    StepPreconditionFailed = 8,
    DependencyMissing = 9,
    MutationFailed = 10,
    ReadBackFailed = 11,
    Cancelled = 12,
    UnexpectedFailure = 13,
    PlanFingerprintMismatch = 14,
    NotEligible = 15,
    ProductionConfirmationRequired = 16,
    CreatePreconditionFailed = 17,
    Unauthorized = 18,
    IdempotentReplay = 19,
    RecoveryRequired = 20,
    RecoveryBaselineMissing = 21,
}
