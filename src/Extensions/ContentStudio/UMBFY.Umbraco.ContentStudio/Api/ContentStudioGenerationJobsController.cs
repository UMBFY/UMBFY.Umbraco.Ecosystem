using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Jobs;
using UMBFY.Umbraco.ContentStudio.Licensing;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Durable generation-job Management API. No endpoint applies generated values to authored content, returns credentials,
/// prompts or raw provider output. Class-level <see cref="ContentStudioAuthorizationPolicies.ViewGenerationJobs"/>;
/// create/estimate/cancel add their own verbs. Site and document Browse/Update are enforced in the service.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/jobs")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[ContentStudioPlanErrors]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioGenerationJobsController : ManagementApiControllerBase
{
    private readonly IGenerationJobService _jobs;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioGenerationJobsController(
        IGenerationJobService jobs,
        IBackOfficeSecurityAccessor security)
    {
        _jobs = jobs ?? throw new ArgumentNullException(nameof(jobs));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(GenerationJobListView), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] Guid? contentKey = null,
        [FromQuery] string? state = null,
        [FromQuery] string? culture = null,
        [FromQuery] bool? cultureScoped = null,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 20,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        return await Execute(async () =>
            Ok(await _jobs.ListAuthorizedAsync(
                    user, siteRootKey, contentKey, state, skip, take, cancellationToken, culture, cultureScoped)
                .ConfigureAwait(false))).ConfigureAwait(false);
    }

    [HttpGet("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid id, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        return await Execute(async () =>
        {
            GenerationJobView? job = await _jobs.GetAuthorizedAsync(id, user, cancellationToken).ConfigureAwait(false);
            return job is null ? NotFound() : Ok(job);
        }).ConfigureAwait(false);
    }

    [HttpPost("estimate")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
    [ProducesResponseType(typeof(GenerationJobEstimate), StatusCodes.Status200OK)]
    public async Task<IActionResult> Estimate(
        [FromBody] GenerationJobSubmitRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        return await Execute(async () =>
            Ok(await _jobs.EstimateAsync(request, user, cancellationToken).ConfigureAwait(false))).ConfigureAwait(false);
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CreateGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Submit(
        [FromBody] GenerationJobSubmitRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        return await Execute(async () =>
        {
            GenerationJobView created = await _jobs.SubmitAsync(request, user, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
        }).ConfigureAwait(false);
    }

    [HttpPost("{id:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.CancelGenerationJobs)]
    [ProducesResponseType(typeof(GenerationJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        return await Execute(async () =>
            Ok(await _jobs.CancelAsync(id, user, cancellationToken).ConfigureAwait(false))).ConfigureAwait(false);
    }

    private async Task<IActionResult> Execute(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action().ConfigureAwait(false);
        }
        catch (GenerationJobNotFoundException)
        {
            return NotFound();
        }
        catch (GenerationJobDisabledException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, ex.Message);
        }
        catch (GenerationJobCapException ex)
        {
            return Conflict(ex.Message);
        }
        catch (GenerationJobValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (GenerationJobServiceException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
