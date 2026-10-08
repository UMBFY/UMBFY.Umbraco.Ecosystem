namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Observed node health. Unknown is never treated as healthy.</summary>
public enum NodeHealthStatus
{
    Unknown = 0,
    Healthy = 1,
    Degraded = 2,
    Unhealthy = 3,
    Stale = 4,
    Unreachable = 5,
}
