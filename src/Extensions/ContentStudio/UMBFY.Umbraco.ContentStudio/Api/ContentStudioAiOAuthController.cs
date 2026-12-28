using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.ContentStudio.Ai;
using UMBFY.Umbraco.ContentStudio.Ai.Connections;
using UMBFY.Umbraco.ContentStudio.Ai.OAuth;
using UMBFY.Umbraco.ContentStudio.Authorization;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentStudio.Api;

/// <summary>
/// OAuth foundation endpoints (M3.8B). Disabled unless <see cref="ContentStudioAiOptions.OAuthFoundationEnabled"/> is true.
/// Does not advertise OAuth in Settings provider DTOs.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-studio/ai/oauth")]
[ApiExplorerSettings(GroupName = ContentStudioConstants.ApiGroupName)]
[Authorize(Policy = ContentStudioAuthorizationPolicies.ManageConnections)]
public sealed class ContentStudioAiOAuthController : ManagementApiControllerBase
{
    private readonly IAiOAuthAuthorizationService _oauth;
    private readonly IOptionsMonitor<ContentStudioAiOptions> _options;
    private readonly IBackOfficeSecurityAccessor _security;

    public ContentStudioAiOAuthController(
        IAiOAuthAuthorizationService oauth,
        IOptionsMonitor<ContentStudioAiOptions> options,
        IBackOfficeSecurityAccessor security)
    {
        _oauth = oauth ?? throw new ArgumentNullException(nameof(oauth));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _security = security ?? throw new ArgumentNullException(nameof(security));
    }

    [HttpPost("begin")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiOAuthBeginResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> Begin([FromBody] AiOAuthBeginRequest request, CancellationToken cancellationToken = default)
    {
        if (!FoundationEnabled)
            return NotFound();
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _oauth.BeginAsync(request, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (AiOAuthAuthorizationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("complete")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Complete([FromBody] AiOAuthCompleteRequest request, CancellationToken cancellationToken = default)
    {
        if (!FoundationEnabled)
            return NotFound();
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _oauth.CompleteCallbackAsync(request, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (AiOAuthAccessDeniedException)
        {
            return Forbid();
        }
        catch (AiOAuthAuthorizationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("refresh")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Refresh([FromBody] AiOAuthRefreshRequest request, CancellationToken cancellationToken = default)
    {
        if (!FoundationEnabled)
            return NotFound();
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _oauth.RefreshAsync(request, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (AiOAuthAccessDeniedException)
        {
            return Forbid();
        }
        catch (AiConnectionConcurrencyException ex)
        {
            return Conflict(ex.Message);
        }
        catch (AiOAuthAuthorizationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost("{connectionId:guid}/disconnect")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(AiConnectionView), StatusCodes.Status200OK)]
    public async Task<IActionResult> Disconnect(Guid connectionId, CancellationToken cancellationToken = default)
    {
        if (!FoundationEnabled)
            return NotFound();
        IUser? user = CurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            return Ok(await _oauth.DisconnectAsync(connectionId, user.Key, cancellationToken).ConfigureAwait(false));
        }
        catch (AiOAuthAccessDeniedException)
        {
            return Forbid();
        }
        catch (AiOAuthAuthorizationException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    private bool FoundationEnabled => _options.CurrentValue.OAuthFoundationEnabled;

    private IUser? CurrentUser() => _security.BackOfficeSecurity?.CurrentUser;
}