using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Provider-neutral cluster discovery using shared DB heartbeats + Umbraco server role when available.
/// Never fabricates complete load-balancer membership.
/// </summary>
public sealed class LocalUmbracoClusterProvider : IEnvironmentClusterProvider
{
    private readonly IClusterNodeStore _nodes;
    private readonly ILocalNodeIdentity _localNode;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly IRuntimeState _runtimeState;
    private readonly IEnvironmentManagerModule _module;
    private readonly LocalEnvironmentHealthService _localHealth;
    private readonly IDeploymentStore _deployments;
    private readonly object? _serverRoleAccessor;

    public LocalUmbracoClusterProvider(
        IClusterNodeStore nodes,
        ILocalNodeIdentity localNode,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IUmbracoVersion umbracoVersion,
        IRuntimeState runtimeState,
        IEnvironmentManagerModule module,
        LocalEnvironmentHealthService localHealth,
        IDeploymentStore deployments,
        object? serverRoleAccessor = null)
    {
        _nodes = Ensure.NotNull(nodes, nameof(nodes));
        _localNode = Ensure.NotNull(localNode, nameof(localNode));
        _options = Ensure.NotNull(options, nameof(options));
        _umbracoVersion = Ensure.NotNull(umbracoVersion, nameof(umbracoVersion));
        _runtimeState = Ensure.NotNull(runtimeState, nameof(runtimeState));
        _module = Ensure.NotNull(module, nameof(module));
        _localHealth = Ensure.NotNull(localHealth, nameof(localHealth));
        _deployments = Ensure.NotNull(deployments, nameof(deployments));
        _serverRoleAccessor = serverRoleAccessor;
    }

    public async Task<ClusterTopologyResult> DiscoverAsync(CancellationToken cancellationToken = default)
    {
        EnvironmentNode self = BuildSelfNode();
        await _nodes.UpsertHeartbeatAsync(self, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<EnvironmentNode> stored = await _nodes.ListAsync(cancellationToken).ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // A node that has not been heard from for an hour is gone, not restarting. Stale nodes used
        // to stay in the count for ever, so a single site that had been restarted a few times —
        // each start taking a new node identity from the hosting instance id — reported itself as a
        // multi-node cluster with Partial confidence, and readiness then blocked every promotion.
        var observed = stored
            .Where(n => !ClusterNodeObservation.HasExpired(n, now))
            .Select(n => ApplyStaleness(n, now))
            .ToList();
        if (observed.All(n => n.NodeIdentity != self.NodeIdentity))
        {
            observed.Add(self);
        }

        HostingProvider hosting = _options.CurrentValue.HostingProvider;
        TopologyConfidence confidence;
        ClusterMode mode;
        string detail;

        if (observed.Count == 0)
        {
            return ClusterTopologyResult.Unknown(
                _options.CurrentValue.LocalIdentity,
                "No cluster nodes observed — TopologyUnknown.");
        }

        if (observed.Count == 1)
        {
            confidence = TopologyConfidence.Confirmed;
            mode = ClusterMode.SingleNode;
            detail = "Single confirmed application node (shared DB heartbeat).";
        }
        else
        {
            // Shared DB heartbeats prove multi-node presence but not load-balancer completeness.
            confidence = TopologyConfidence.Partial;
            mode = ClusterMode.MultiNode;
            detail =
                "Multiple nodes observed via shared persistence. Load-balancer membership is not assumed complete.";
        }

        string? publisher = observed
            .FirstOrDefault(n => n.Role == NodeRole.SchedulingPublisher)
            ?.NodeIdentity;

        return new ClusterTopologyResult(
            _options.CurrentValue.LocalIdentity.Trim(),
            mode,
            confidence,
            hosting,
            observed,
            publisher,
            detail);
    }

    public async Task<ClusterHealthResult> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        ClusterTopologyResult topology = await DiscoverAsync(cancellationToken).ConfigureAwait(false);
        (bool compatible, IReadOnlyList<string> warnings) = VersionCompatibilityEvaluator.Evaluate(topology.Nodes);

        DeploymentLock? activeLock = null;
        // Use empty Guid sentinel — callers pass logical target env; local cluster health uses local env id option.
        Guid localEnvId = _options.CurrentValue.LiveValidation.LocalEnvironmentId;
        activeLock = await _deployments.GetLockAsync(localEnvId, cancellationToken).ConfigureAwait(false);

        ClusterConvergenceState convergence = EvaluateConvergence(topology);
        ClusterPromotionReadiness readiness = EvaluateReadiness(topology, compatible, activeLock, warnings);

        return new ClusterHealthResult(
            topology,
            compatible,
            warnings,
            convergence,
            readiness,
            activeLock?.CoordinatorNodeIdentity,
            activeLock?.FencingToken,
            topology.Detail);
    }

    private EnvironmentNode BuildSelfNode()
    {
        NodeRole role = ResolveRole();
        EnvironmentHealthReport health = _localHealth.GetHealth();
        NodeHealthStatus status = health.Overall switch
        {
            HealthState.Healthy => NodeHealthStatus.Healthy,
            HealthState.Degraded => NodeHealthStatus.Degraded,
            HealthState.Unhealthy => NodeHealthStatus.Unhealthy,
            _ => NodeHealthStatus.Unknown,
        };

        if (_runtimeState.Level != RuntimeLevel.Run)
        {
            status = NodeHealthStatus.Unhealthy;
        }

        return new EnvironmentNode(
            _localNode.NodeIdentity,
            _localNode.MachineIdentity,
            _localNode.InstanceIdentity,
            role,
            applicationVersion: null,
            umbracoVersion: _umbracoVersion.Version.ToString(3),
            packageVersion: _module.Version,
            lastHeartbeatUtc: DateTimeOffset.UtcNow,
            healthStatus: status,
            cacheStatus: "Unknown",
            hostingProvider: _options.CurrentValue.HostingProvider,
            observationKind: NodeObservationKind.Confirmed);
    }

    private NodeRole ResolveRole()
    {
        if (_serverRoleAccessor is null)
        {
            return NodeRole.Unknown;
        }

        try
        {
            // Optional Umbraco IServerRoleAccessor — resolve via reflection to stay major-tolerant.
            System.Reflection.PropertyInfo? prop = _serverRoleAccessor.GetType().GetProperty("CurrentServerRole");
            object? role = prop?.GetValue(_serverRoleAccessor);
            string roleName = role?.ToString() ?? string.Empty;
            if (roleName.Contains("Publisher", StringComparison.OrdinalIgnoreCase))
            {
                return NodeRole.SchedulingPublisher;
            }

            if (roleName.Contains("Subscriber", StringComparison.OrdinalIgnoreCase))
            {
                return NodeRole.Subscriber;
            }

            if (roleName.Contains("Single", StringComparison.OrdinalIgnoreCase))
            {
                return NodeRole.Single;
            }

            return NodeRole.Unknown;
        }
        catch
        {
            return NodeRole.Unknown;
        }
    }

    private static EnvironmentNode ApplyStaleness(EnvironmentNode node, DateTimeOffset now)
    {
        if (now - node.LastHeartbeatUtc > EnvironmentManagerConstants.DefaultNodeHeartbeatStale)
        {
            return node.With(healthStatus: NodeHealthStatus.Stale, observationKind: NodeObservationKind.RecentlyObserved);
        }

        return node;
    }

    private static ClusterConvergenceState EvaluateConvergence(ClusterTopologyResult topology)
    {
        if (topology.Confidence == TopologyConfidence.TopologyUnknown || topology.Nodes.Count == 0)
        {
            return ClusterConvergenceState.Unknown;
        }

        int staleOrUnknown = topology.Nodes.Count(n =>
            n.HealthStatus is NodeHealthStatus.Stale or NodeHealthStatus.Unknown or NodeHealthStatus.Unreachable);
        if (staleOrUnknown > 0 && topology.ClusterMode == ClusterMode.MultiNode)
        {
            return ClusterConvergenceState.Incomplete;
        }

        if (topology.UnhealthyNodeCount > 0)
        {
            return ClusterConvergenceState.ConvergedWithWarnings;
        }

        // Heartbeats alone do not prove distributed cache refresh after schema mutation.
        return topology.ClusterMode == ClusterMode.SingleNode
            ? ClusterConvergenceState.Converged
            : ClusterConvergenceState.Unknown;
    }

    private static ClusterPromotionReadiness EvaluateReadiness(
        ClusterTopologyResult topology,
        bool compatible,
        DeploymentLock? activeLock,
        IReadOnlyList<string> warnings)
    {
        if (topology.Confidence == TopologyConfidence.TopologyUnknown)
        {
            return ClusterPromotionReadiness.BlockedUnknownTopology;
        }

        if (!compatible || warnings.Count > 0)
        {
            return ClusterPromotionReadiness.BlockedVersionMismatch;
        }

        if (topology.UnhealthyNodeCount > 0)
        {
            return ClusterPromotionReadiness.BlockedUnhealthyNodes;
        }

        if (activeLock is not null && !activeLock.IsExpired(DateTimeOffset.UtcNow))
        {
            return ClusterPromotionReadiness.BlockedLockContention;
        }

        if (topology.Confidence == TopologyConfidence.Partial)
        {
            // Strict default: partial membership does not authorize mutation silently.
            return ClusterPromotionReadiness.NotReady;
        }

        return ClusterPromotionReadiness.Ready;
    }
}
