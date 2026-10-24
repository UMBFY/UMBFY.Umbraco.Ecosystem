using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Instagram;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Security.Authorization;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Api;

/// <summary>Backoffice Instagram connection management. Never returns raw tokens or the app secret.</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/starter-kit/instagram")]
[ApiExplorerSettings(GroupName = "UMBFY Starter Kit")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessContent)]
public sealed class StarterKitInstagramController : ManagementApiControllerBase
{
    private readonly IInstagramConnectionService _connections;
    private readonly IWebsiteSettingsProvisioner _websites;
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IAuthorizationService _authorization;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<StarterKitInstagramController> _logger;

    public StarterKitInstagramController(
        IInstagramConnectionService connections,
        IWebsiteSettingsProvisioner websites,
        IContentService content,
        IIdKeyMap idKeys,
        IAuthorizationService authorization,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<StarterKitInstagramController> logger)
    {
        _connections = connections;
        _websites = websites;
        _content = content;
        _idKeys = idKeys;
        _authorization = authorization;
        _options = options;
        _logger = logger;
    }

    /// <summary>
    /// Connections belong to a website (its Home node). Reading needs browse access to it, changing needs update
    /// access, so editors whose start node is another site cannot see or change this site's Instagram.
    /// </summary>
    private async Task<bool> CanAsync(Guid websiteId, bool change)
    {
        AuthorizationResult result = await _authorization.AuthorizeResourceAsync(
                User,
                ContentPermissionResource.WithKeys(change ? ActionUpdate.ActionLetter : ActionBrowse.ActionLetter, websiteId),
                AuthorizationPolicies.ContentPermissionByResource)
            .ConfigureAwait(false);
        return result.Succeeded;
    }

    [HttpGet("status")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramIntegrationStatus), StatusCodes.Status200OK)]
    public IActionResult Status()
    {
        StarterKitInstagramOptions ig = _options.CurrentValue.Instagram;
        return Ok(new InstagramIntegrationStatus(
            ig.OAuthConfigured,
            string.IsNullOrWhiteSpace(ig.AppId) ? null : ig.AppId,
            string.IsNullOrWhiteSpace(ig.RedirectUri) ? null : ig.RedirectUri,
            Math.Clamp(ig.SyncIntervalMinutes, 15, 24 * 60),
            Math.Clamp(ig.CacheRetentionHours, 1, 168)));
    }

    /// <summary>
    /// Resolves the website (Home) key for a Site Settings node so the Instagram workspace can scope connections.
    /// </summary>
    [HttpGet("resolve")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramWebsiteResolve), StatusCodes.Status200OK)]
    public async Task<IActionResult> Resolve([FromQuery] Guid siteSettingsId)
    {
        if (siteSettingsId == Guid.Empty)
        {
            return BadRequest(new { message = "siteSettingsId is required." });
        }

        if (!await CanAsync(siteSettingsId, change: false).ConfigureAwait(false))
        {
            return Forbid();
        }

        // IContentService.GetById(Guid) moved to a base interface in Umbraco 18: map the key to the id (same on 17 and 18).
        Attempt<int> id = _idKeys.GetIdForKey(siteSettingsId, UmbracoObjectTypes.Document);
        IContent? settings = id.Success ? _content.GetById(id.Result) : null;
        if (settings is null || settings.Trashed)
        {
            return NotFound(new { message = "Site Settings were not found." });
        }

        IContent? home = _websites.SitesUsing(settings).FirstOrDefault();
        if (home is null)
        {
            return Ok(new InstagramWebsiteResolve(null, settings.Name, null));
        }

        return Ok(new InstagramWebsiteResolve(home.Key, home.Name, settings.Key));
    }

    [HttpGet("connections")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<InstagramConnectionSummary>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List([FromQuery] Guid websiteId, CancellationToken cancellationToken)
    {
        if (websiteId == Guid.Empty)
        {
            return BadRequest(new { message = "websiteId is required." });
        }

        if (!await CanAsync(websiteId, change: false).ConfigureAwait(false))
        {
            return Forbid();
        }

        return Ok(await _connections.ListAsync(websiteId, cancellationToken).ConfigureAwait(false));
    }

    [HttpPost("connections/manual")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramConnectionSummary), StatusCodes.Status200OK)]
    public async Task<IActionResult> ConnectManual([FromBody] InstagramManualTokenRequest request, CancellationToken cancellationToken)
    {
        if (request.WebsiteId == Guid.Empty || string.IsNullOrWhiteSpace(request.AccessToken))
        {
            return BadRequest(new { message = "websiteId and accessToken are required." });
        }

        if (!await CanAsync(request.WebsiteId, change: true).ConfigureAwait(false))
        {
            return Forbid();
        }

        try
        {
            InstagramConnectionSummary summary = await _connections
                .ConnectWithManualTokenAsync(request.WebsiteId, request.AccessToken, cancellationToken)
                .ConfigureAwait(false);
            return Ok(summary);
        }
        catch (InstagramApiException ex)
        {
            _logger.LogWarning("Manual Instagram token rejected: {Message}", ex.Message);
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("oauth/start")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramOAuthStartResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> StartOAuth([FromBody] InstagramOAuthStartRequest request)
    {
        if (!_connections.IsOAuthConfigured)
        {
            return BadRequest(new { message = "Instagram OAuth is not configured (AppId, AppSecret, RedirectUri)." });
        }

        if (request.WebsiteId == Guid.Empty)
        {
            return BadRequest(new { message = "websiteId is required." });
        }

        if (!await CanAsync(request.WebsiteId, change: true).ConfigureAwait(false))
        {
            return Forbid();
        }

        try
        {
            string url = _connections.CreateOAuthAuthorizeUrl(request.WebsiteId, request.SiteSettingsId, out string state);
            return Ok(new InstagramOAuthStartResponse(url, state));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("connections/{connectionId:guid}/refresh")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramConnectionSummary), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(Guid connectionId, [FromQuery] Guid websiteId, CancellationToken cancellationToken)
    {
        if (!await CanAsync(websiteId, change: true).ConfigureAwait(false))
        {
            return Forbid();
        }

        InstagramConnectionSummary? summary = await _connections
            .RefreshFeedAsync(connectionId, websiteId, cancellationToken)
            .ConfigureAwait(false);
        return summary is null ? NotFound() : Ok(summary);
    }

    [HttpDelete("connections/{connectionId:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Disconnect(Guid connectionId, [FromQuery] Guid websiteId, CancellationToken cancellationToken)
    {
        if (!await CanAsync(websiteId, change: true).ConfigureAwait(false))
        {
            return Forbid();
        }

        try
        {
            await _connections.DisconnectAsync(connectionId, websiteId, cancellationToken).ConfigureAwait(false);
            return NoContent();
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
    }
}

public sealed record InstagramIntegrationStatus(
    bool OAuthConfigured,
    string? AppId,
    string? RedirectUri,
    int SyncIntervalMinutes,
    int CacheRetentionHours);

public sealed record InstagramWebsiteResolve(Guid? WebsiteId, string? WebsiteName, Guid? SiteSettingsId);

public sealed record InstagramManualTokenRequest(Guid WebsiteId, string AccessToken);
public sealed record InstagramOAuthStartRequest(Guid WebsiteId, Guid? SiteSettingsId = null);
public sealed record InstagramOAuthStartResponse(string AuthorizeUrl, string State);
