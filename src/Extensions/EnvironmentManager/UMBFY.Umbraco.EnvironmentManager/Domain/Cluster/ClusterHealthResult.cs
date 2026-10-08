namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Aggregate cluster health distinct from schema verification.</summary>
public sealed class ClusterHealthResult
{
    public ClusterHealthResult(
        ClusterTopologyResult topology,
        bool versionCompatible,
        IReadOnlyList<string> compatibilityWarnings,
        ClusterConvergenceState convergence,
        ClusterPromotionReadiness promotionReadiness,
        string? activeCoordinatorNodeIdentity,
        long? activeFenceToken,
        string? detail = null)
    {
        Topology = topology;
        VersionCompatible = versionCompatible;
        CompatibilityWarnings = (compatibilityWarnings ?? Array.Empty<string>()).ToArray();
        Convergence = convergence;
        PromotionReadiness = promotionReadiness;
        ActiveCoordinatorNodeIdentity = activeCoordinatorNodeIdentity;
        ActiveFenceToken = activeFenceToken;
        Detail = detail;
    }

    public ClusterTopologyResult Topology { get; }
    public bool VersionCompatible { get; }
    public IReadOnlyList<string> CompatibilityWarnings { get; }
    public ClusterConvergenceState Convergence { get; }
    public ClusterPromotionReadiness PromotionReadiness { get; }
    public string? ActiveCoordinatorNodeIdentity { get; }
    public long? ActiveFenceToken { get; }
    public string? Detail { get; }
}

/// <summary>Whether schema promotion may proceed against the logical environment.</summary>
public enum ClusterPromotionReadiness
{
    NotReady = 0,
    Ready = 1,
    ReadyDegraded = 2,
    BlockedUnknownTopology = 3,
    BlockedVersionMismatch = 4,
    BlockedUnhealthyNodes = 5,
    BlockedLockContention = 6,
}
