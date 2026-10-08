using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Persisted cluster node heartbeats for the local logical environment (shared DB).</summary>
public interface IClusterNodeStore
{
    Task UpsertHeartbeatAsync(EnvironmentNode node, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<EnvironmentNode>> ListAsync(CancellationToken cancellationToken = default);

    Task<EnvironmentNode?> GetAsync(string nodeIdentity, CancellationToken cancellationToken = default);
}
