using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.Inqivo.Api;

/// <summary>Read-only foundation metadata, available only to users with the Inqivo section.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/inqivo/status")]
[ApiExplorerSettings(GroupName = "UMBFY Inqivo")]
[Authorize(Policy = AuthorizationPolicies.BackOfficeAccess)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InqivoStatusController(IBackOfficeSecurityAccessor securityAccessor) : ManagementApiControllerBase
{
    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InqivoStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Get()
    {
        var user = securityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        // Hub navigation is not an authorization boundary. Enforce the same section access on the server.
        if (!user.AllowedSections.Contains(InqivoConstants.SectionAlias, StringComparer.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        return Ok(new InqivoStatusResponse(
            InqivoConstants.PackageId,
            InqivoConstants.PackageName,
            UmbfyPackageVersion.FromType(typeof(InqivoModule)),
            "foundation"));
    }
}

/// <summary>Non-sensitive metadata for the native backoffice Overview; not a public forms contract.</summary>
public sealed record InqivoStatusResponse(string PackageId, string Name, string Version, string State);
