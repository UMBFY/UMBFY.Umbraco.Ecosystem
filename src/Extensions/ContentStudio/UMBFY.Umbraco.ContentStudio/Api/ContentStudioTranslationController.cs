using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Translation;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Translates a page into another language and saves accepted texts as a draft. Never publishes. Job progress and
/// cancellation use the generation-jobs endpoints.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/translations")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioTranslationController : ManagementApiControllerBase
{
    private readonly ITranslationService _translations;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioTranslationController(ITranslationService translations, IBackOfficeSecurityAccessor security)
    {
        _translations = translations ?? throw new ArgumentNullException(nameof(translations));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpPost("preview")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(TranslationPreview), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Preview([FromBody] TranslationRequest request, CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _translations.PreviewAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Start([FromBody] TranslationStartRequest request, CancellationToken cancellationToken = default) =>
        Execute(async user => Accepted(await _translations.StartAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{proposalId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
    [ProducesResponseType(typeof(TranslationView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Get(Guid proposalId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            await _translations.GetAsync(proposalId, user, cancellationToken).ConfigureAwait(false) is { } view ? Ok(view) : NotFound());

    [HttpPost("{proposalId:guid}/apply")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ApplyProposals)]
    [ProducesResponseType(typeof(TranslationView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Apply(
        Guid proposalId,
        [FromBody] TranslationApplyRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _translations.ApplyAsync(proposalId, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{proposalId:guid}/reject")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(TranslationView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Reject(
        Guid proposalId,
        [FromBody] ProposalDecisionRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _translations.RejectAsync(proposalId, request.ExpectedRevision, user, cancellationToken).ConfigureAwait(false)));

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
