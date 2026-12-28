using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// Transmission consent per connection and site (OD-05). Recording consent never sends content; it only permits later
/// content-bound calls. Site-specific consent also requires native Browse permission on the site root.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/consent")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConsent)]
public sealed class ContentStudioAiConsentController : ManagementApiControllerBase
{
    private readonly IAiTransmissionConsentService _consent;
    private readonly IContentStudioAccessService _access;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioAiConsentController(
        IAiTransmissionConsentService consent,
        IContentStudioAccessService access,
        IBackOfficeSecurityAccessor security)
    {
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpGet("policy")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConsentPolicyView), StatusCodes.Status200OK)]
    public IActionResult Policy() => Ok(_consent.GetPolicy());

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<AiConsentView>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] Guid? connectionId = null,
        [FromQuery] Guid? siteRootKey = null,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        IReadOnlyList<AiConsentView> rows = await _consent.ListAsync(connectionId, siteRootKey, cancellationToken)
            .ConfigureAwait(false);
        var visible = new List<AiConsentView>(rows.Count);
        foreach (AiConsentView row in rows)
        {
            if (await CanAccessSiteAsync(user, row.SiteRootKey, cancellationToken).ConfigureAwait(false))
                visible.Add(row);
        }

        return Ok(visible);
    }

    [HttpPost]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConsentView), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Grant(
        [FromBody] AiConsentGrantRequest request,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();
        if (!await CanAccessSiteAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return Forbid();

        try
        {
            AiConsentView created = await _consent.GrantAsync(request, user.Key, cancellationToken).ConfigureAwait(false);
            return CreatedAtAction(nameof(List), new { connectionId = created.ConnectionId }, created);
        }
        catch (AiConnectionNotFoundException)
        {
            return NotFound();
        }
        catch (AiConnectionValidationException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (AiConnectionConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
    }

    [HttpPost("{id:guid}/revoke")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConsentView), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Revoke(
        Guid id,
        [FromQuery] int expectedRevision,
        CancellationToken cancellationToken = default)
    {
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        AiConsentView? existing = await _consent.GetAsync(id, cancellationToken).ConfigureAwait(false);
        if (existing is null || !await CanAccessSiteAsync(user, existing.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return NotFound();

        try
        {
            return Ok(await _consent.RevokeAsync(id, expectedRevision, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (AiConnectionNotFoundException)
        {
            return NotFound();
        }
        catch (AiConnectionConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
    }

    private async Task<bool> CanAccessSiteAsync(IUser user, Guid siteRootKey, CancellationToken cancellationToken) =>
        siteRootKey == Guid.Empty || await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false);

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}
