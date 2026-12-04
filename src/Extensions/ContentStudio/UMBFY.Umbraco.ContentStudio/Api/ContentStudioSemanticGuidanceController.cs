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
/// Customer-authored semantic guidance CRUD. Package tables only; never content. Requests that name or touch a site
/// root also require native Browse permission on that root.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/guidance")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageMappings)]
public sealed class ContentStudioSemanticGuidanceController : ManagementApiControllerBase
{
    private readonly ISemanticMappingService _mappings;
    private readonly IBackOfficeSecurityAccessor _security;
    private readonly IContentStudioAccessService _access;

    public ContentStudioSemanticGuidanceController(
        ISemanticMappingService mappings,
        IBackOfficeSecurityAccessor security,
        IContentStudioAccessService access)
    {
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _security = security ?? throw new ArgumentNullException(nameof(security));
        _access = access ?? throw new ArgumentNullException(nameof(access));
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<SemanticGuidanceView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? siteRootKey = null,
        [FromQuery] Guid? contentTypeKey = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, siteRootKey ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        return Ok(await _mappings.ListGuidanceAsync(siteRootKey, contentTypeKey, cancellationToken)
            .ConfigureAwait(false));
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticGuidanceView), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(
        [FromBody] SemanticGuidanceWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSitesAsync(user, cancellationToken, request.SiteRootKey).ConfigureAwait(false))
            return Forbid();

        try
        {
            SemanticGuidanceView created = await _mappings
                .CreateGuidanceAsync(request, user.Key, cancellationToken)
                .ConfigureAwait(false);
            return CreatedAtAction(nameof(List), new { contentTypeKey = created.ContentTypeKey }, created);
        }
        catch (SemanticMappingValidationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPut("{id:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(SemanticGuidanceView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] SemanticGuidanceWriteRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        Guid? existingSite = await _mappings.GetGuidanceSiteRootKeyAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await CanAccessSitesAsync(user, cancellationToken, request.SiteRootKey, existingSite ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            return Ok(await _mappings.UpdateGuidanceAsync(id, request, user.Key, cancellationToken)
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
        Guid? existingSite = await _mappings.GetGuidanceSiteRootKeyAsync(id, cancellationToken).ConfigureAwait(false);
        if (!await CanAccessSitesAsync(user, cancellationToken, existingSite ?? Guid.Empty).ConfigureAwait(false))
            return Forbid();

        try
        {
            await _mappings.DeleteGuidanceAsync(id, expectedRevision, user.Key, cancellationToken)
                .ConfigureAwait(false);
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
}
