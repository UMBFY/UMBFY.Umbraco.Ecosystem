using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.PageContent;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Writes the text of an approved page plan, then creates the reviewed page as a draft. Never publishes. Job progress
/// and cancellation use the generation-jobs endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/page-content")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioPageContentController : ManagementApiControllerBase
{
    private readonly IPageContentService _content;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioPageContentController(IPageContentService content, IBackOfficeSecurityAccessor security)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpPost("estimate")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobEstimate), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Estimate([FromBody] PageContentRequest request, CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _content.EstimateAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Start([FromBody] PageContentStartRequest request, CancellationToken cancellationToken = default) =>
        Execute(async user => Accepted(await _content.StartAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{proposalId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
    [ProducesResponseType(typeof(PageContentView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid proposalId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            await _content.GetAsync(proposalId, user, cancellationToken).ConfigureAwait(false) is { } view ? Ok(view) : NotFound());

    [HttpGet("{proposalId:guid}/pictures")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
    [ProducesResponseType(typeof(IReadOnlyList<PagePictureSlot>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Pictures(Guid proposalId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            await _content.GetPicturesAsync(proposalId, user, cancellationToken).ConfigureAwait(false) is { } slots ? Ok(slots) : NotFound());

    [HttpPost("{proposalId:guid}/sections/{sectionId}/rewrite")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Rewrite(
        Guid proposalId,
        string sectionId,
        [FromBody] PageContentRewriteRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user => Accepted(
            await _content.RewriteSectionAsync(proposalId, sectionId, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{proposalId:guid}/create-draft")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ApplyProposals)]
    [ProducesResponseType(typeof(PageContentView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateDraft(
        Guid proposalId,
        [FromBody] PageContentCreateDraftRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _content.CreateDraftAsync(proposalId, request, user, cancellationToken).ConfigureAwait(false)));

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
        catch (PagePlanningConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (PagePlanningValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
