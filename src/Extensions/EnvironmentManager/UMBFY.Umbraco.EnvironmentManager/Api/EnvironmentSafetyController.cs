using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.EnvironmentManager.Api.Models;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.EnvironmentManager.Api;

/// <summary>Exposes the ENV-00 deny-by-default remote mutation safety status.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute(EnvironmentManagerConstants.ApiRoutePrefix + "/safety")]
[ApiExplorerSettings(GroupName = "UMBFY Environment Manager")]
public sealed class EnvironmentSafetyController : ManagementApiControllerBase
{
    private readonly IRemoteMutationGateway _remoteMutationGateway;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public EnvironmentSafetyController(
        IRemoteMutationGateway remoteMutationGateway,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _remoteMutationGateway = remoteMutationGateway;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(EnvironmentSafetyStatusResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public IActionResult Get()
    {
        if (_backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser is null)
        {
            return Unauthorized();
        }

        return Ok(new EnvironmentSafetyStatusResponseModel
        {
            RemoteMutationEnabled = _remoteMutationGateway.IsRemoteMutationEnabled,
            DenialReason = _remoteMutationGateway.DenialReason,
            Pipeline = "Compare → Plan → Approve → Execute → Verify",
        });
    }
}
