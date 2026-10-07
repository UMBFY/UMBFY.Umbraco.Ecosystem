namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

public enum DeploymentStatus
{
    Pending = 0,
    Validating = 1,
    Running = 2,
    Succeeded = 3,
    Failed = 4,
    Cancelled = 5,
    PartiallyApplied = 6,
    RecoveryRequired = 7,
}
