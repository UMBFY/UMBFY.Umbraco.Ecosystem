using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Api.Models;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Dashboard;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.SiteTransfer.Api;

/// <summary>ENV-12 Management API for operator dashboard summary.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(SiteTransferConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Site Transfer")]
public sealed class DashboardController : ManagementApiControllerBase
{
    private readonly IEnvironmentDashboardService _dashboard;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly IOptionsMonitor<SiteTransferOptions> _options;
    private readonly ISiteTransferModule _module;
    private readonly IUmbracoVersion _umbracoVersion;

    public DashboardController(
        IEnvironmentDashboardService dashboard,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        IOptionsMonitor<SiteTransferOptions> options,
        ISiteTransferModule module,
        IUmbracoVersion umbracoVersion)
    {
        _dashboard = dashboard;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _options = options;
        _module = module;
        _umbracoVersion = umbracoVersion;
    }

    [HttpGet("dashboard")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(DashboardSummaryResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetSummary(CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is null)
        {
            return Unauthorized();
        }

        DashboardSummary summary = await _dashboard.GetSummaryAsync(cancellationToken).ConfigureAwait(false);
        DashboardSummaryResponseModel model = DashboardMapper.Map(summary);
        return Ok(new DashboardSummaryResponseModel
        {
            Environments = model.Environments,
            Deployments = model.Deployments,
            Approvals = model.Approvals,
            Drift = model.Drift,
            RecentActivity = model.RecentActivity,
            SetupIncomplete = model.SetupIncomplete,
            Cluster = model.Cluster,
            LocalIdentity = _options.CurrentValue.LocalIdentity,
            PackageVersion = _module.Version,
            UmbracoVersion = _umbracoVersion.Version.ToString(3),
            VerifiedDeploymentsLast7Days = model.VerifiedDeploymentsLast7Days,
        });
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
