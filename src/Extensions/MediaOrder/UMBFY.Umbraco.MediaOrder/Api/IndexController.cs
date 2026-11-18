using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.MediaOrder.Api;

/// <summary>Index health and rebuild (Insights › Index health).</summary>
[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/index")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessMedia)]
public sealed class IndexController : ManagementApiControllerBase
{
    private readonly IMediaIndexMaintenanceService _maintenance;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public IndexController(
        IMediaIndexMaintenanceService maintenance,
        IMediaOrderAuthorizationService authorization,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _maintenance = maintenance;
        _authorization = authorization;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    /// <summary>
    /// Whole-index counters. These describe the index, not the media, so only users with media root access see them;
    /// others get the rebuild state without library-wide counts.
    /// </summary>
    [HttpGet("status")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaIndexHealth), StatusCodes.Status200OK)]
    public async Task<IActionResult> Status(CancellationToken cancellationToken = default)
    {
        IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        MediaIndexHealth status = await _maintenance.GetStatusAsync(cancellationToken).ConfigureAwait(false);
        if (_authorization.GetScope(user).Unrestricted)
            return Ok(status);

        return Ok(new MediaIndexHealth
        {
            Enabled = status.Enabled,
            RebuildState = status.RebuildState,
            StartedUtc = status.StartedUtc,
            CompletedUtc = status.CompletedUtc,
            LastIndexedUtc = status.LastIndexedUtc,
        });
    }

    /// <summary>Queues a full rebuild. Requires media root access (it re-reads the whole library).</summary>
    [HttpPost("rebuild")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Rebuild(CancellationToken cancellationToken = default)
    {
        IUser? user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        if (!_authorization.GetScope(user).Unrestricted)
            return Forbid();

        await _maintenance.RequestRebuildAsync(user.Key, cancellationToken).ConfigureAwait(false);
        return Accepted();
    }
}
