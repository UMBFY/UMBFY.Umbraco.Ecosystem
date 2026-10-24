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
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Web.Common.Authorization;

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
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<StarterKitInstagramController> _logger;

    public StarterKitInstagramController(
        IInstagramConnectionService connections,
        IWebsiteSettingsProvisioner websites,
        IContentService content,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<StarterKitInstagramController> logger)
    {
        _connections = connections;
        _websites = websites;
        _content = content;
        _options = options;
        _logger = logger;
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
    public IActionResult Resolve([FromQuery] Guid siteSettingsId)
    {
        if (siteSettingsId == Guid.Empty)
        {
            return BadRequest(new { message = "siteSettingsId is required." });
        }

        IContent? settings = _content.GetById(siteSettingsId);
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
    public IActionResult StartOAuth([FromBody] InstagramOAuthStartRequest request)
    {
        if (!_connections.IsOAuthConfigured)
        {
            return BadRequest(new { message = "Instagram OAuth is not configured (AppId, AppSecret, RedirectUri)." });
        }

        if (request.WebsiteId == Guid.Empty)
        {
            return BadRequest(new { message = "websiteId is required." });
        }

        try
        {
            string url = _connections.CreateOAuthAuthorizeUrl(request.WebsiteId, out string state);
            return Ok(new InstagramOAuthStartResponse(url, state));
        }
        catch (Exception ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }

    [HttpPost("connections/{connectionId:guid}/refresh")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(InstagramConnectionSummary), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh(Guid connectionId, [FromQuery] Guid websiteId, CancellationToken cancellationToken)
    {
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
public sealed record InstagramOAuthStartRequest(Guid WebsiteId);
public sealed record InstagramOAuthStartResponse(string AuthorizeUrl, string State);
