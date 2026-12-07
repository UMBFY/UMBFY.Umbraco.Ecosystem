namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>
/// Decides which recorded nodes still describe the cluster as it is now.
/// </summary>
/// <remarks>
/// Heartbeats are rows in the shared database, so they outlive the process that wrote them. A node
/// was only ever marked <see cref="NodeHealthStatus.Stale"/> and still counted towards the
/// topology, for ever. A single site restarted a few times — each start taking a new node identity
/// from the hosting instance id — therefore reported itself as a multi-node cluster with Partial
/// confidence, and readiness blocked every promotion on a site that had no cluster at all.
/// </remarks>
public static class ClusterNodeObservation
{
    /// <summary>
    /// Whether a node has been silent long enough to be treated as gone rather than stale.
    /// </summary>
    /// <remarks>
    /// The window is deliberately far longer than the stale threshold. A node that is merely
    /// restarting, deploying or recycling must keep counting as a peer, because promotion safety
    /// depends on knowing peers exist; only one that has been silent for an hour is written off.
    /// </remarks>
    public static bool HasExpired(EnvironmentNode node, DateTimeOffset now) =>
        node is null
            ? throw new ArgumentNullException(nameof(node))
            : now - node.LastHeartbeatUtc > EnvironmentManagerConstants.DefaultNodeHeartbeatExpiry;
}
