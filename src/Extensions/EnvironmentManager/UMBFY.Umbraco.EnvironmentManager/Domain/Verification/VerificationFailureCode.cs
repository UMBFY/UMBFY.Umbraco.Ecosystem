namespace UMBFY.Umbraco.EnvironmentManager.Domain.Verification;

public enum VerificationFailureCode
{
    None = 0,
    DeploymentNotFound = 1,
    PlanNotFound = 2,
    PlanFingerprintMismatch = 3,
    TargetIdentityMismatch = 4,
    SnapshotCaptureFailed = 5,
    SnapshotIntegrityFailed = 6,
    SnapshotIncomplete = 7,
    BaselineSnapshotMissing = 8,
    UnexpectedFailure = 9,
}
