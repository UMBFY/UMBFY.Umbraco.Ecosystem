namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>How a node entered the topology view.</summary>
public enum NodeObservationKind
{
    /// <summary>Self-registered heartbeat into shared persistence.</summary>
    Confirmed = 0,

    /// <summary>Administrator-configured endpoint not yet probed.</summary>
    ConfiguredUnverified = 1,

    /// <summary>Seen recently via heartbeat but may have left the cluster.</summary>
    RecentlyObserved = 2,
}
