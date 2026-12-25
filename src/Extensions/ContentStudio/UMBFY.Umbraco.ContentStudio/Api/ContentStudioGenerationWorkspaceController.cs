using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Jobs;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// AI Studio workspace readiness and plan preview (M3.5). Class-level
/// <see cref="ContentStudioAuthorizationPolicies.ViewGenerationJobs"/>; plan preview requires
/// <see cref="ContentStudioAuthorizationPolicies.GenerateContent"/>. No content writes.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/workspace")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ViewGenerationJobs)]
public sealed class ContentStudioGenerationWorkspaceController : ManagementApiControllerBase
{
    private readonly IGenerationWorkspaceService _workspace;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioGenerationWorkspaceController(
        IGenerationWorkspaceService workspace,
        IBackOfficeSecurityAccessor security)
    {
        _workspace = workspace ?? throw new ArgumentNullException(nameof(workspace));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("readiness")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(GenerationReadinessView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Readiness(
        [FromQuery] Guid contentKey,
        [FromQuery] Guid siteRootKey,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        GenerationReadinessView view = await _workspace
            .GetReadinessAsync(contentKey, siteRootKey, culture, user, cancellationToken)
            .ConfigureAwait(false);
        return Ok(view);
    }

    [HttpGet("plan")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
    [ProducesResponseType(typeof(GenerationPlanPreviewView), StatusCodes.Status200OK)]
    public async Task<IActionResult> PlanGet(
        [FromQuery] Guid contentKey,
        [FromQuery] Guid siteRootKey,
        [FromQuery] string? culture = null,
        [FromQuery] string operation = GenerationWorkspaceOperations.Improve,
        [FromQuery] string[]? roles = null,
        CancellationToken cancellationToken = default) =>
        await Preview(new GenerationPlanPreviewRequest
        {
            ContentKey = contentKey,
            SiteRootKey = siteRootKey,
            Culture = culture,
            Operation = operation,
            RequestedRoles = roles,
        }, cancellationToken).ConfigureAwait(false);

    [HttpPost("plan")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
    [ProducesResponseType(typeof(GenerationPlanPreviewView), StatusCodes.Status200OK)]
    public async Task<IActionResult> PlanPost(
        [FromBody] GenerationPlanPreviewRequest request,
        CancellationToken cancellationToken = default) =>
        await Preview(request, cancellationToken).ConfigureAwait(false);

    [HttpPost("context-preflight")]
    [MapToApiVersion("1.0")]
    [Authorize(Policy = ContentStudioAuthorizationPolicies.GenerateContent)]
    [ProducesResponseType(typeof(ContextIntelligencePreflightView), StatusCodes.Status200OK)]
    public async Task<IActionResult> ContextPreflight(
        [FromBody] ContextIntelligencePreflightRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            ContextIntelligencePreflightView view = await _workspace
                .ContextPreflightAsync(request, user, cancellationToken)
                .ConfigureAwait(false);
            return Ok(view);
        }
        catch (GenerationJobValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private async Task<IActionResult> Preview(GenerationPlanPreviewRequest request, CancellationToken cancellationToken)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            GenerationPlanPreviewView preview = await _workspace
                .PreviewPlanAsync(request, user, cancellationToken)
                .ConfigureAwait(false);
            return Ok(preview);
        }
        catch (GenerationJobValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
