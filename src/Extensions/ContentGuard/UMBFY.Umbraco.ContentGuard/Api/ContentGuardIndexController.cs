using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentGuard.Api.Models;
using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.ContentGuard.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/content-guard/index")]
[ApiExplorerSettings(GroupName = "UMBFY Content Guard")]
public sealed class ContentGuardIndexController : ManagementApiControllerBase
{
    private readonly IContentGuardIndexRebuildCoordinator _rebuild;
    private readonly IContentGuardIndexAdminAccess _adminAccess;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<ContentGuardIndexController> _logger;

    public ContentGuardIndexController(
        IContentGuardIndexRebuildCoordinator rebuild,
        IContentGuardIndexAdminAccess adminAccess,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<ContentGuardIndexController> logger)
    {
        _rebuild = rebuild;
        _adminAccess = adminAccess;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentGuardIndexStatusResponseModel), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> GetStatus(CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        try
        {
            var status = await _rebuild.GetStatusAsync(cancellationToken).ConfigureAwait(false);
            return Ok(MapStatus(status, _adminAccess.CanRebuildIndex(user)));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard index status query failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("rebuild")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(ContentGuardIndexRebuildResponseModel), StatusCodes.Status202Accepted)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Rebuild(CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;
        if (user is null)
            return Unauthorized();

        if (!_adminAccess.CanRebuildIndex(user))
            return Forbid();

        try
        {
            var status = await _rebuild.RequestRebuildAsync(cancellationToken).ConfigureAwait(false);
            var payload = new ContentGuardIndexRebuildResponseModel
            {
                Acceptance = status.Acceptance == ContentGuardIndexRebuildAcceptance.Accepted
                    ? "accepted"
                    : "alreadyRunning",
                Index = MapStatus(status, canRebuild: true),
            };
            return Accepted(payload);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Content Guard index rebuild request failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    private static ContentGuardIndexStatusResponseModel MapStatus(
        ContentGuardIndexRebuildStatus status,
        bool canRebuild)
    {
        var rebuildRequired = !status.IsHealthy && !status.IsRebuilding;
        return new ContentGuardIndexStatusResponseModel
        {
            Status = FormatStatus(status),
            IsRebuilding = status.IsRebuilding,
            IsHealthy = status.IsHealthy,
            RebuildRequired = rebuildRequired,
            EdgeCount = status.EdgeCount,
            SourceCount = status.SourceCount,
            LastSuccessfulIndexUtc = status.LastSuccessfulIndexUtc,
            LastRebuildCompletedUtc = status.LastRebuildCompletedUtc,
            LastErrorSummary = status.LastErrorSummary,
            SchemaVersion = status.SchemaVersion,
            CanRebuild = canRebuild,
        };
    }

    private static string FormatStatus(ContentGuardIndexRebuildStatus status)
    {
        if (status.IsRebuilding)
            return "rebuilding";
        if (status.IsHealthy)
            return "healthy";
        if (!string.IsNullOrEmpty(status.LastErrorSummary))
            return "failed";
        return "rebuildRequired";
    }
}
