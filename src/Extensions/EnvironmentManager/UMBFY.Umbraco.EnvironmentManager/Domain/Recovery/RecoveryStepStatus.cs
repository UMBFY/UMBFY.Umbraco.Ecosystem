namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public enum RecoveryStepStatus
{
    Pending = 0,
    Validating = 1,
    Running = 2,
    Succeeded = 3,
    Failed = 4,
    Skipped = 5,
    Cancelled = 6,
    Blocked = 7,
}
