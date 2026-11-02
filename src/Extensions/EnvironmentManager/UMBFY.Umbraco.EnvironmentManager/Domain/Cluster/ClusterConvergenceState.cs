namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Cache / runtime convergence across cluster nodes (distinct from schema verification).</summary>
public enum ClusterConvergenceState
{
    Unknown = 0,
    Converged = 1,
    ConvergedWithWarnings = 2,
    Incomplete = 3,
    Mismatch = 4,
    Failed = 5,
}
