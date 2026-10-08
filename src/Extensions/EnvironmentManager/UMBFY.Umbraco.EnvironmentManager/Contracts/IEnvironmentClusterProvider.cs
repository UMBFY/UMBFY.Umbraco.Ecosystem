using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Provider-neutral local cluster discovery. No cloud SDK required.</summary>
public interface IEnvironmentClusterProvider
{
    Task<ClusterTopologyResult> DiscoverAsync(CancellationToken cancellationToken = default);

    Task<ClusterHealthResult> CheckHealthAsync(CancellationToken cancellationToken = default);
}
