namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public enum DeploymentEventKind
{
    DeploymentRequested = 0,
    DeploymentValidationStarted = 1,
    DeploymentValidationPassed = 2,
    DeploymentStarted = 3,
    StepStarted = 4,
    StepSucceeded = 5,
    StepFailed = 6,
    DeploymentSucceeded = 7,
    DeploymentFailed = 8,
    DeploymentPartiallyApplied = 9,
    DeploymentCancelled = 10,
    LockAcquired = 11,
    LockReleased = 12,
    RecoveryRequired = 13,
}
