using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>ENV-13 cluster topology and health for the local logical environment.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class ClusterController : ManagementApiControllerBase
{
    private readonly IEnvironmentClusterProvider _cluster;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ClusterController(
        IEnvironmentClusterProvider cluster,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _cluster = cluster;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet("cluster")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DashboardClusterResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetCluster(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        ClusterHealthResult health = await _cluster.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
        return Ok(Map(health));
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    private static DashboardClusterResponseModel Map(ClusterHealthResult health) =>
        new()
        {
            LogicalEnvironmentIdentity = health.Topology.LogicalEnvironmentIdentity,
            ClusterMode = health.Topology.ClusterMode.ToString(),
            TopologyConfidence = health.Topology.Confidence.ToString(),
            HostingProvider = health.Topology.HostingProvider.ToString(),
            NodeCount = health.Topology.Nodes.Count,
            HealthyNodes = health.Topology.HealthyNodeCount,
            UnhealthyNodes = health.Topology.UnhealthyNodeCount,
            PromotionReadiness = health.PromotionReadiness.ToString(),
            Convergence = health.Convergence.ToString(),
            SchedulingPublisherNodeIdentity = health.Topology.SchedulingPublisherNodeIdentity,
            ActiveCoordinatorNodeIdentity = health.ActiveCoordinatorNodeIdentity,
            ActiveFenceToken = health.ActiveFenceToken,
            Nodes = health.Topology.Nodes.Select(n => new DashboardClusterNodeResponseModel
            {
                NodeIdentity = n.NodeIdentity,
                Role = n.Role.ToString(),
                HealthStatus = n.HealthStatus.ToString(),
                UmbracoVersion = n.UmbracoVersion,
                PackageVersion = n.PackageVersion,
                LastHeartbeatUtc = n.LastHeartbeatUtc,
                ObservationKind = n.ObservationKind.ToString(),
            }).ToArray(),
            Warnings = health.CompatibilityWarnings.ToArray(),
        };
}
