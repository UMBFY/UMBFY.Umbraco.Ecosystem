using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoClusterNodeStore : IClusterNodeStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoClusterNodeStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task UpsertHeartbeatAsync(EnvironmentNode node, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(node, nameof(node));
        using IScope scope = _scopeProvider.CreateWriteScope();
        string table = EnvironmentManagerConstants.ClusterNodesTableName;
        ClusterNodeDto? existing = scope.Database.SingleOrDefault<ClusterNodeDto>(
            $"SELECT * FROM {table} WHERE nodeIdentity = @0",
            node.NodeIdentity);
        var dto = ToDto(node);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<EnvironmentNode>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ClusterNodeDto> rows = scope.Database.Fetch<ClusterNodeDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ClusterNodesTableName} ORDER BY lastHeartbeatUtc DESC");
        return Task.FromResult<IReadOnlyList<EnvironmentNode>>(rows.Select(FromDto).ToArray());
    }

    public Task<EnvironmentNode?> GetAsync(string nodeIdentity, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ClusterNodeDto? dto = scope.Database.SingleOrDefault<ClusterNodeDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ClusterNodesTableName} WHERE nodeIdentity = @0",
            nodeIdentity);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    private static ClusterNodeDto ToDto(EnvironmentNode node) =>
        new()
        {
            NodeIdentity = node.NodeIdentity,
            MachineIdentity = node.MachineIdentity,
            InstanceIdentity = node.InstanceIdentity,
            Role = (int)node.Role,
            ApplicationVersion = node.ApplicationVersion,
            UmbracoVersion = node.UmbracoVersion,
            PackageVersion = node.PackageVersion,
            LastHeartbeatUtc = node.LastHeartbeatUtc.UtcDateTime,
            HealthStatus = (int)node.HealthStatus,
            CacheStatus = node.CacheStatus,
            HostingProvider = (int)node.HostingProvider,
            ObservationKind = (int)node.ObservationKind,
            EndpointUrl = node.EndpointUrl,
        };

    private static EnvironmentNode FromDto(ClusterNodeDto dto) =>
        new(
            dto.NodeIdentity,
            dto.MachineIdentity,
            dto.InstanceIdentity,
            (NodeRole)dto.Role,
            dto.ApplicationVersion,
            dto.UmbracoVersion,
            dto.PackageVersion,
            DateTime.SpecifyKind(dto.LastHeartbeatUtc, DateTimeKind.Utc),
            (NodeHealthStatus)dto.HealthStatus,
            dto.CacheStatus,
            (HostingProvider)dto.HostingProvider,
            (NodeObservationKind)dto.ObservationKind,
            dto.EndpointUrl);
}
