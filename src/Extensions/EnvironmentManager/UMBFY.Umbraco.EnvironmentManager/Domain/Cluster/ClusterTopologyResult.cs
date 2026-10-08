using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>Provider-neutral cluster discovery result. Never fabricates complete membership.</summary>
public sealed class ClusterTopologyResult
{
    public ClusterTopologyResult(
        string logicalEnvironmentIdentity,
        ClusterMode clusterMode,
        TopologyConfidence confidence,
        HostingProvider hostingProvider,
        IReadOnlyList<EnvironmentNode> nodes,
        string? schedulingPublisherNodeIdentity,
        string? detail = null)
    {
        LogicalEnvironmentIdentity = logicalEnvironmentIdentity?.Trim() ?? string.Empty;
        ClusterMode = clusterMode;
        Confidence = confidence;
        HostingProvider = hostingProvider;
        Nodes = (nodes ?? Array.Empty<EnvironmentNode>()).ToArray();
        SchedulingPublisherNodeIdentity = string.IsNullOrWhiteSpace(schedulingPublisherNodeIdentity)
            ? null
            : schedulingPublisherNodeIdentity.Trim();
        Detail = detail;
    }

    public string LogicalEnvironmentIdentity { get; }
    public ClusterMode ClusterMode { get; }
    public TopologyConfidence Confidence { get; }
    public HostingProvider HostingProvider { get; }
    public IReadOnlyList<EnvironmentNode> Nodes { get; }
    public string? SchedulingPublisherNodeIdentity { get; }
    public string? Detail { get; }

    public int ConfirmedNodeCount => Nodes.Count(n => n.ObservationKind == NodeObservationKind.Confirmed);

    public int HealthyNodeCount => Nodes.Count(n => n.HealthStatus == NodeHealthStatus.Healthy);

    public int UnhealthyNodeCount => Nodes.Count(n =>
        n.HealthStatus is NodeHealthStatus.Unhealthy or NodeHealthStatus.Unreachable or NodeHealthStatus.Stale);

    public static ClusterTopologyResult Unknown(string logicalIdentity, string detail) =>
        new(
            logicalIdentity,
            ClusterMode.Unknown,
            TopologyConfidence.TopologyUnknown,
            HostingProvider.Unknown,
            Array.Empty<EnvironmentNode>(),
            schedulingPublisherNodeIdentity: null,
            detail);
}
