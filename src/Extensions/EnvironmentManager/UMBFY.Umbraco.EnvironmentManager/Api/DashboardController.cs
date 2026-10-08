using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dashboard;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>ENV-12 Management API for operator dashboard summary.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix)]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class DashboardController : ManagementApiControllerBase
{
    private readonly IEnvironmentDashboardService _dashboard;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public DashboardController(
        IEnvironmentDashboardService dashboard,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _dashboard = dashboard;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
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
        return Ok(DashboardMapper.Map(summary));
    }

    private global::Umbraco.Cms.Core.Models.Membership.IUser? CurrentUser() =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
}
