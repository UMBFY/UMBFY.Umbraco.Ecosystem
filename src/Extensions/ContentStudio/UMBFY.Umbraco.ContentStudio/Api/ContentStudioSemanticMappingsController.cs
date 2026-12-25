using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Persistent semantic mapping management. Mutates package tables only — never content.
/// Requires Settings section access (<see cref="ContentStudioAuthorizationPolicies.ManageMappings"/>) and, whenever a
/// request names or touches a site root, native Browse permission on that root.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/mappings")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageMappings)]
public sealed class ContentStudioSemanticMappingsController : ManagementApiControllerBase
{
    private readonly ISemanticMappingService _mappings;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IContentStudioAccessService _access;

    public ContentStudioSemanticMappingsController(
        ISemanticMappingService mappings,
        IBackOfficeSecurityAccessor security,
        IContentStudioAccessService access)
    {
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _security = security ?? throw new ArgumentNullException(nameof(security));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    [HttpGet("effective")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticEffectiveMappingsResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Effective(
        [FromQuery] Guid contentTypeKey,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        CancellationToken cancellationToken = default)
    {
        if (contentTypeKey == Guid.Empty)
            return BadRequest("contentTypeKey is required.");

        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, siteRootKey ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            SemanticEffectiveMappingsResponse response = await _mappings.GetEffectiveAsync(
                contentTypeKey, siteRootKey ?? Guid.Empty, culture, cancellationToken).ConfigureAwait(false);
            return Ok(response);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("suggestions")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<SemanticSuggestionView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Suggestions(
        [FromQuery] Guid contentTypeKey,
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] string? culture = null,
        [FromQuery] bool includeAlreadyDecided = false,
        CancellationToken cancellationToken = default)
    {
        if (contentTypeKey == Guid.Empty)
            return BadRequest("contentTypeKey is required.");

        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, siteRootKey ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.GetSuggestionsAsync(
                    contentTypeKey,
                    siteRootKey ?? Guid.Empty,
                    culture,
                    includeAlreadyDecided,
                    cancellationToken)
                .ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, request.SiteRootKey).ConfigureAwait(false))
            return Forbid();

        try
        {
            SemanticMappingView created = await _mappings.CreateAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(Effective), new { contentTypeKey = created.ContentTypeKey }, created);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        Guid? existingSite = await _mappings.GetMappingSiteRootKeyAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await CanAccessSitesAsync(user, cancellationToken, request.SiteRootKey, existingSite ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.UpdateAsync(id, request, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpDelete("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        Guid? existingSite = await _mappings.GetMappingSiteRootKeyAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await CanAccessSitesAsync(user, cancellationToken, existingSite ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            await _mappings.DeleteAsync(id, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("promote")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Promote(
        [FromBody] SemanticMappingWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, request.SiteRootKey).ConfigureAwait(false))
            return Forbid();

        try
        {
            SemanticMappingView created = await _mappings
                .PromoteSuggestionAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(Effective), new { contentTypeKey = created.ContentTypeKey }, created);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("promote/bulk")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticBulkPromoteResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> PromoteBulk(
        [FromBody] SemanticBulkPromoteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (request?.Items is null)
            return BadRequest("items are required.");

        Guid[] sites = request.Items.Select(i => i.SiteRootKey).Distinct().ToArray();
        if (!await CanAccessSitesAsync(user, cancellationToken, sites).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.PromoteSuggestionsBulkAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{id:guid}/reconfirm")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Reconfirm(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        Guid? existingSite = await _mappings.GetMappingSiteRootKeyAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await CanAccessSitesAsync(user, cancellationToken, existingSite ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.ReconfirmAsync(id, expectedRevision, user.Key, cancellationToken)
                .ConfigureAwait(false));
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpGet("export")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticMappingExportDocument), StatusCodes.Status200OK)]
    public async Task<IActionResult> Export(
        [FromQuery] Guid? siteRootKey = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, siteRootKey ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        SemanticMappingExportDocument document = await _mappings.ExportAsync(siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        return Ok(document);
    }

    [HttpPost("import/preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticImportPreviewResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportPreview(
        [FromBody] SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, DocumentSites(document)).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.PreviewImportAsync(document, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("import/apply")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticImportApplyResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> ImportApply(
        [FromBody] SemanticMappingExportDocument document,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, DocumentSites(document)).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.ApplyImportAsync(document, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (SemanticMappingConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;

    private async Task<bool> CanAccessSitesAsync(IUser user, CancellationToken cancellationToken, params Guid[] siteRootKeys)
    {
        foreach (Guid site in siteRootKeys.Where(k => k != Guid.Empty).Distinct())
        {
            if (!await _access.CanBrowseAsync(user, site, cancellationToken).ConfigureAwait(false))
                return false;
        }

        return true;
    }

    private static Guid[] DocumentSites(SemanticMappingExportDocument? document) =>
        document is null
            ? []
            : (document.Mappings ?? []).Select(m => m.SiteRootKey)
                .Concat((document.Guidance ?? []).Select(g => g.SiteRootKey))
                .ToArray();
}
