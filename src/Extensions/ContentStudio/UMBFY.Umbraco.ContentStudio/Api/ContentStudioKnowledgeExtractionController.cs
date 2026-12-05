using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Deterministic website knowledge extraction API (M3.9.3). Mutates package tables only — never content.
/// Same route prefix as business profiles. Managers only for inventory reads (matching knowledge list).
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/business-profiles")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageKnowledgeSources)]
public sealed class ContentStudioKnowledgeExtractionController : ManagementApiControllerBase
{
    private readonly IKnowledgeExtractionService _extraction;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioKnowledgeExtractionController(
        IKnowledgeExtractionService extraction,
        IBackOfficeSecurityAccessor security)
    {
        _extraction = extraction ?? throw new ArgumentNullException(nameof(extraction));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpPost("{id:guid}/knowledge-sources/discover")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeDiscoverResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> Discover(
        Guid id,
        [FromBody] KnowledgeDiscoverRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _extraction.DiscoverEligibleAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{id:guid}/knowledge-sources/extraction/preflight")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeExtractionPreflightResult), StatusCodes.Status200OK)]
    public Task<IActionResult> Preflight(
        Guid id,
        [FromBody] KnowledgeExtractionPreflightRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _extraction.PreflightAsync(id, request, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("{id:guid}/knowledge-sources/extraction/jobs")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeExtractionJobView), StatusCodes.Status201Created)]
    public Task<IActionResult> StartJob(
        Guid id,
        [FromBody] KnowledgeExtractionStartRequest request,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            KnowledgeExtractionJobView job = await _extraction
                .StartExtractionAsync(id, request, user, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(GetJob), new { id, jobId = job.Id }, job);
        });

    [HttpGet("{id:guid}/knowledge-sources/extraction/jobs/{jobId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeExtractionJobView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetJob(
        Guid id,
        Guid jobId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            KnowledgeExtractionJobView? job = await _extraction.GetJobAsync(id, jobId, user, cancellationToken)
                .ConfigureAwait(false);
            return job is null ? NotFound() : Ok(job);
        });

    [HttpPost("{id:guid}/knowledge-sources/extraction/jobs/{jobId:guid}/cancel")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeExtractionJobView), StatusCodes.Status200OK)]
    public Task<IActionResult> CancelJob(
        Guid id,
        Guid jobId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _extraction.CancelJobAsync(id, jobId, user, cancellationToken).ConfigureAwait(false)));

    [HttpGet("{id:guid}/knowledge-inventory")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeInventoryPage), StatusCodes.Status200OK)]
    public Task<IActionResult> ListInventory(
        Guid id,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 25,
        [FromQuery] Guid? sourceId = null,
        [FromQuery] string? status = null,
        [FromQuery] string? q = null,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] bool? cultureScoped = null,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _extraction.ListInventoryAsync(
                    id,
                    new KnowledgeInventoryQuery
                    {
                        Skip = skip,
                        Take = take,
                        SourceId = sourceId,
                        Status = status,
                        Search = q,
                        SiteRootKey = siteRootKey,
                        Culture = culture,
                        CultureScoped = cultureScoped,
                    },
                    user,
                    cancellationToken)
                .ConfigureAwait(false)));

    [HttpGet("knowledge-sources/{sourceId:guid}/detail")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeSourceDetailView), StatusCodes.Status200OK)]
    public Task<IActionResult> SourceDetail(
        Guid sourceId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
            Ok(await _extraction.GetSourceDetailAsync(sourceId, user, cancellationToken).ConfigureAwait(false)));

    [HttpPost("knowledge-sources/{sourceId:guid}/reextract")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(KnowledgeExtractionJobView), StatusCodes.Status201Created)]
    public Task<IActionResult> Reextract(
        Guid sourceId,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            KnowledgeExtractionJobView job = await _extraction
                .ReextractStaleAsync(sourceId, user, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(GetJob), new { id = job.ProfileId, jobId = job.Id }, job);
        });

    [HttpDelete("knowledge-sources/{sourceId:guid}/items")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteItems(
        Guid sourceId,
        [FromQuery] int? expectedSourceRevision = null,
        [FromQuery] bool deleteSource = false,
        CancellationToken cancellationToken = default) =>
        Execute(async user =>
        {
            await _extraction.DeleteExtractedKnowledgeAsync(
                    sourceId,
                    new KnowledgeDeleteItemsRequest
                    {
                        ExpectedSourceRevision = expectedSourceRevision,
                        DeleteSource = deleteSource,
                    },
                    user,
                    cancellationToken)
                .ConfigureAwait(false);
            return NoContent();
        });

    private async Task<IActionResult> Execute(Func<IUser, Task<IActionResult>> action)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            return await action(user).ConfigureAwait(false);
        }
        catch (KnowledgeExtractionNotFoundException)
        {
            return NotFound();
        }
        catch (KnowledgeExtractionValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (KnowledgeExtractionConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (KnowledgeExtractionForbiddenException)
        {
            return Forbid();
        }
    }
}
