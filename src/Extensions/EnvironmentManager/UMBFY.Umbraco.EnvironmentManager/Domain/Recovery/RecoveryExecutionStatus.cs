namespace UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

public enum RecoveryExecutionStatus
{
    Pending = 0,
    Validating = 1,
    Running = 2,
    Restored = 3,
    PartiallyRestored = 4,
    Failed = 5,
    Cancelled = 6,
    RecoveryRequired = 7,
}
