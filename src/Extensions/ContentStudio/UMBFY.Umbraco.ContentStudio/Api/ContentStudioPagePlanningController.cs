using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// M4.2 Page Composer API. Plans only — never writes Block Grid content or creates pages.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/page-plans")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioPagePlanningController : ManagementApiControllerBase
{
    private readonly IPagePlanningService _plans;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioPagePlanningController(
        IPagePlanningService plans,
        IBackOfficeSecurityAccessor security)
    {
        _plans = plans ?? throw new ArgumentNullException(nameof(plans));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("capabilities")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(PagePlanCapabilitiesView), StatusCodes.Status200OK)]
    public IActionResult Capabilities() => Ok(_plans.GetCapabilities());

    [HttpPost("estimate")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobEstimate), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public Task<IActionResult> Estimate(
        [FromBody] PagePlanEstimateRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user => Ok(await _plans.EstimateAsync(request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Start(
        [FromBody] PagePlanSubmitRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            GenerationJobView job = await _plans.StartAsync(request, user, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(GetJob), new { jobId = job.Id }, job);
        });

    [HttpGet("jobs/{jobId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetJob(Guid jobId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            GenerationJobView? job = await _plans.GetJobAsync(jobId, user, cancellationToken).ConfigureAwait(false);
            return job is null ? NotFound() : Ok(job);
        });

    [HttpPost("jobs/{jobId:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CancelGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> CancelJob(Guid jobId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _plans.CancelJobAsync(jobId, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{proposalId:guid}")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ViewProposals)]
    [ProducesResponseType(typeof(PagePlanView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetPlan(Guid proposalId, CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            PagePlanView? plan = await _plans.GetPlanAsync(proposalId, user, cancellationToken).ConfigureAwait(false);
            return plan is null ? NotFound() : Ok(plan);
        });

    [HttpPost("{proposalId:guid}/validate-edit")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(PagePlanView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> ValidateEdit(
        Guid proposalId,
        [FromBody] PagePlanEditRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            request.ProposalId = proposalId;
            return Ok(await _plans.ValidateEditAsync(request, user, cancellationToken).ConfigureAwait(false));
        });

    [HttpPost("{proposalId:guid}/approve")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.ReviewProposals)]
    [ProducesResponseType(typeof(PagePlanView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public Task<IActionResult> Approve(
        Guid proposalId,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _plans.ApproveAsync(proposalId, expectedRevision, user, cancellationToken).ConfigureAwait(false)));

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
