using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Read-only package status for the Content Studio dashboard. Reads no content and changes nothing.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/status")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioStatusController : ManagementApiControllerBase
{
    private readonly IContentStudioModule _module;

    public ContentStudioStatusController(IContentStudioModule module)
    {
        _module = module ?? throw new ArgumentNullException(nameof(module));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentStudioStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public IActionResult Get() => Ok(ContentStudioStatusResponse.From(_module));
}
