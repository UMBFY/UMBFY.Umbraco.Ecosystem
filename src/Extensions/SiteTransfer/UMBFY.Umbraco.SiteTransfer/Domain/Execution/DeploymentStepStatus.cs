namespace UMBFY.Umbraco.SiteTransfer.Domain.Execution;

public enum DeploymentStepStatus
{
    Pending = 0,
    Validating = 1,
    Running = 2,
    Succeeded = 3,
    Failed = 4,
    Skipped = 5,
    Cancelled = 6,
}
