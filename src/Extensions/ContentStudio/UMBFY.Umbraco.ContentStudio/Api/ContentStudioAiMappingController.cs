using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Lets AI choose fields for roles that nobody decided. Sends names of types and fields, never content.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/mappings/ai")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageMappings)]
public sealed class ContentStudioAiMappingController : ManagementApiControllerBase
{
    private readonly IAiMappingService _service;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioAiMappingController(IAiMappingService service, IBackOfficeSecurityAccessor security)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiMappingStatus), StatusCodes.Status200OK)]
    public async Task<IActionResult> Status([FromQuery] Guid? contentTypeKey = null, CancellationToken cancellationToken = default) =>
        CurrentUser() is { } user
            ? Ok(await _service.GetStatusAsync(contentTypeKey, user, cancellationToken).ConfigureAwait(false))
            : Unauthorized();

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(AiMappingRun), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Start([FromBody] AiMappingRequest request, CancellationToken cancellationToken = default)
    {
        if (CurrentUser() is not { } user)
            return Unauthorized();
        try
        {
            return Accepted(await _service.StartAsync(request, user, cancellationToken).ConfigureAwait(false));
        }
        catch (PagePlanningForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (PagePlanningException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("{jobId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiMappingRun), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid jobId, CancellationToken cancellationToken = default) =>
        CurrentUser() is not { } user ? Unauthorized()
        : await _service.GetAsync(jobId, user, cancellationToken).ConfigureAwait(false) is { } run ? Ok(run)
        : NotFound();

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
