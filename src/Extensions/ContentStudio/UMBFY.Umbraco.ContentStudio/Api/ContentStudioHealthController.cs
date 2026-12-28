using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Health;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>Read-only content health and editorial SEO assessment. Never mutates content.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/health")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioHealthController : ManagementApiControllerBase
{
    private readonly IContentHealthAssessmentService _health;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioHealthController(
        IContentHealthAssessmentService health,
        IBackOfficeSecurityAccessor security)
    {
        _health = health ?? throw new ArgumentNullException(nameof(health));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("summary")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentHealthSummary), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Summary(
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] string assessmentScope = ContentAssessmentScope.Draft,
        [FromQuery] string? documentTypeAlias = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        ContentHealthSummary summary = await _health.SummarizeAsync(
            user,
            new ContentHealthQuery
            {
                SiteRootKey = siteRootKey,
                Culture = culture,
                AssessmentScope = assessmentScope,
                DocumentTypeAlias = documentTypeAlias,
                Take = ContentHealthQuery.MaxTake,
            },
            cancellationToken).ConfigureAwait(false);

        return Ok(summary);
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentHealthAssessmentPage), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> List(
        [FromQuery] int skip = 0,
        [FromQuery] int take = ContentHealthQuery.DefaultTake,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] string assessmentScope = ContentAssessmentScope.Draft,
        [FromQuery] string? category = null,
        [FromQuery] string? severity = null,
        [FromQuery] string? documentTypeAlias = null,
        [FromQuery] string? search = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        ContentHealthAssessmentPage page = await _health.AssessPageAsync(
            user,
            new ContentHealthQuery
            {
                Skip = skip,
                Take = take,
                SiteRootKey = siteRootKey,
                Culture = culture,
                AssessmentScope = assessmentScope,
                Category = category,
                Severity = severity,
                DocumentTypeAlias = documentTypeAlias,
                Search = search,
            },
            cancellationToken).ConfigureAwait(false);

        return Ok(page);
    }

    [HttpGet("{key:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentHealthAssessment), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(
        Guid key,
        [FromQuery] string? culture = null,
        [FromQuery] string assessmentScope = ContentAssessmentScope.Draft,
        CancellationToken cancellationToken = default)
    {
        IUser? user = _security.BackOfficeSecurity?.CurrentUser;
        if (user is null)
        {
            return Unauthorized();
        }

        ContentHealthAssessment? assessment = await _health.AssessAsync(
            user,
            key,
            assessmentScope,
            culture,
            cancellationToken).ConfigureAwait(false);

        return assessment is null ? NotFound() : Ok(assessment);
    }
}
