using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Read-only Component Intelligence catalogue (M4.1). Distinguishes installation-wide schema
/// discovery from authorized scoped composition capabilities. No AI calls, no content mutation,
/// no document-type creation.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/component-intelligence")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.Read)]
public sealed class ContentStudioComponentIntelligenceController : ManagementApiControllerBase
{
    private readonly IComponentIntelligenceService _intelligence;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioComponentIntelligenceController(
        IComponentIntelligenceService intelligence,
        IBackOfficeSecurityAccessor security)
    {
        _intelligence = intelligence ?? throw new ArgumentNullException(nameof(intelligence));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    /// <summary>
    /// Installation-wide schema catalogue. Not website/culture permission scoped.
    /// </summary>
    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentIntelligenceCatalogue), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetCatalogue(CancellationToken cancellationToken)
    {
        ComponentIntelligenceCatalogue catalogue =
            await _intelligence.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        return Ok(catalogue);
    }

    /// <summary>
    /// Authorized scoped composition capabilities for M4.2. Validates Browse on the website root
    /// (and parent when provided) plus culture authorization. Never returns content values.
    /// </summary>
    [HttpGet("scoped")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ScopedComponentIntelligenceCatalogue), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetScopedCatalogue(
        [FromQuery] Guid siteRootKey,
        [FromQuery] string? culture = null,
        [FromQuery] Guid? parentDocumentKey = null,
        [FromQuery] Guid? targetDocumentTypeKey = null,
        [FromQuery] Guid? targetPropertyTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            ScopedComponentIntelligenceCatalogue catalogue = await _intelligence
                .GetScopedCatalogueAsync(
                    user,
                    new ScopedComponentIntelligenceRequest
                    {
                        SiteRootKey = siteRootKey,
                        Culture = culture ?? string.Empty,
                        ParentDocumentKey = parentDocumentKey,
                        TargetDocumentTypeKey = targetDocumentTypeKey,
                        TargetPropertyTypeKey = targetPropertyTypeKey,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            return Ok(catalogue);
        }
        catch (ComponentIntelligenceValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (ComponentIntelligenceForbiddenException ex)
        {
            return StatusCode(StatusCodes.Status403Forbidden, ex.Message);
        }
    }

    [HttpGet("{contentTypeKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ComponentIntelligenceEntry), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetEntry(Guid contentTypeKey, CancellationToken cancellationToken)
    {
        ComponentIntelligenceEntry? entry =
            await _intelligence.GetEntryAsync(contentTypeKey, cancellationToken).ConfigureAwait(false);
        return entry is null ? NotFound() : Ok(entry);
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
