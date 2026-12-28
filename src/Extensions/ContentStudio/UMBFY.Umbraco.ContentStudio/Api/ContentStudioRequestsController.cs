using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Requests;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Asks for work on one page or on a page and everything below it, and shows how far it is. Results are proposals:
/// they are reviewed and applied through the proposal and translation endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/requests")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioRequestsController : ManagementApiControllerBase
{
    private readonly IContentRequestService _requests;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioRequestsController(IContentRequestService requests, IBackOfficeSecurityAccessor security)
    {
        _requests = requests ?? throw new ArgumentNullException(nameof(requests));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<ContentRequestView>), StatusCodes.Status200OK)]
    public Task<IActionResult> List([FromQuery] Guid? contentKey = null, CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _requests.ListAsync(contentKey, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("preview")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(ContentRequestPreview), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Preview([FromBody] ContentRequest request, CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _requests.PreviewAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(ContentRequestResult), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Start([FromBody] ContentRequestSubmit request, CancellationToken cancellationToken = default) =>
        Execute(async user => Accepted(await _requests.StartAsync(request, user, cancellationToken).ConfigureAwait(false)));

    private async Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (PagePlanningForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
        catch (PagePlanningNotFoundException)
        {
            return NotFound();
        }
        catch (GenerationJobDisabledException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (PagePlanningValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
