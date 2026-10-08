namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>
/// Separates schema verification from cluster cache convergence and overall readiness.
/// Database schema match does not prove every node refreshed its runtime cache.
/// </summary>
public sealed class ClusterConvergenceResult
{
    public ClusterConvergenceResult(
        ClusterConvergenceState state,
        int observedNodeCount,
        int healthyNodeCount,
        int unverifiedNodeCount,
        string? detail = null)
    {
        State = state;
        ObservedNodeCount = observedNodeCount;
        HealthyNodeCount = healthyNodeCount;
        UnverifiedNodeCount = unverifiedNodeCount;
        Detail = detail;
    }

    public ClusterConvergenceState State { get; }
    public int ObservedNodeCount { get; }
    public int HealthyNodeCount { get; }
    public int UnverifiedNodeCount { get; }
    public string? Detail { get; }
}

/// <summary>Combined post-deployment readiness across schema + cluster signals.</summary>
public sealed class OverallDeploymentReadiness
{
    public OverallDeploymentReadiness(
        string schemaVerificationStatus,
        ClusterConvergenceState clusterConvergence,
        bool ready)
    {
        SchemaVerificationStatus = schemaVerificationStatus ?? string.Empty;
        ClusterConvergence = clusterConvergence;
        Ready = ready;
    }

    public string SchemaVerificationStatus { get; }
    public ClusterConvergenceState ClusterConvergence { get; }
    public bool Ready { get; }
}
