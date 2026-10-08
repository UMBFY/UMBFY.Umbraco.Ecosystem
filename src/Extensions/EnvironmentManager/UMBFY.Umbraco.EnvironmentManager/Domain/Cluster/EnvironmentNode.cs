using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

/// <summary>
/// One application node within a logical environment.
/// Node identity is distinct from the logical environment identity.
/// </summary>
public sealed class EnvironmentNode
{
    public EnvironmentNode(
        string nodeIdentity,
        string? machineIdentity,
        string? instanceIdentity,
        NodeRole role,
        string? applicationVersion,
        string? umbracoVersion,
        string? packageVersion,
        DateTimeOffset lastHeartbeatUtc,
        NodeHealthStatus healthStatus,
        string? cacheStatus,
        HostingProvider hostingProvider,
        NodeObservationKind observationKind,
        string? endpointUrl = null)
    {
        NodeIdentity = Ensure.NotEmpty(nodeIdentity, nameof(nodeIdentity)).Trim();
        if (NodeIdentity.Length > 128)
        {
            throw new ArgumentException("Node identity must be ≤ 128 characters.", nameof(nodeIdentity));
        }

        MachineIdentity = NormalizeOptional(machineIdentity, 256);
        InstanceIdentity = NormalizeOptional(instanceIdentity, 256);
        Role = role;
        ApplicationVersion = NormalizeOptional(applicationVersion, 64);
        UmbracoVersion = NormalizeOptional(umbracoVersion, 64);
        PackageVersion = NormalizeOptional(packageVersion, 64);
        LastHeartbeatUtc = lastHeartbeatUtc;
        HealthStatus = healthStatus;
        CacheStatus = NormalizeOptional(cacheStatus, 128);
        HostingProvider = hostingProvider;
        ObservationKind = observationKind;
        EndpointUrl = NormalizeOptional(endpointUrl, 2000);
    }

    public string NodeIdentity { get; }
    public string? MachineIdentity { get; }
    public string? InstanceIdentity { get; }
    public NodeRole Role { get; }
    public string? ApplicationVersion { get; }
    public string? UmbracoVersion { get; }
    public string? PackageVersion { get; }
    public DateTimeOffset LastHeartbeatUtc { get; }
    public NodeHealthStatus HealthStatus { get; }
    public string? CacheStatus { get; }
    public HostingProvider HostingProvider { get; }
    public NodeObservationKind ObservationKind { get; }
    public string? EndpointUrl { get; }

    public EnvironmentNode With(
        NodeHealthStatus? healthStatus = null,
        DateTimeOffset? lastHeartbeatUtc = null,
        NodeRole? role = null,
        string? cacheStatus = null,
        NodeObservationKind? observationKind = null) =>
        new(
            NodeIdentity,
            MachineIdentity,
            InstanceIdentity,
            role ?? Role,
            ApplicationVersion,
            UmbracoVersion,
            PackageVersion,
            lastHeartbeatUtc ?? LastHeartbeatUtc,
            healthStatus ?? HealthStatus,
            cacheStatus ?? CacheStatus,
            HostingProvider,
            observationKind ?? ObservationKind,
            EndpointUrl);

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
