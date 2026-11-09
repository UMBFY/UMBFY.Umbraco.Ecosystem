using System.Text;
using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/bulk")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessMedia)]
public sealed class BulkController : ManagementApiControllerBase
{
    private readonly IMediaBulkOperationService _bulk;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<BulkController> _logger;

    public BulkController(
        IMediaBulkOperationService bulk,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<BulkController> logger)
    {
        _bulk = bulk;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpPost("rename/preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(IReadOnlyList<MediaRenamePreviewItem>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> PreviewRename(
        [FromBody] MediaRenameRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _bulk.PreviewRenameAsync(user, request, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk rename preview failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("rename")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaBulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Rename(
        [FromBody] MediaRenameRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _bulk.ExecuteRenameAsync(user, request, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk rename failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("favorites/add")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaBulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> AddFavorites(
        [FromBody] MediaKeysRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _bulk.AddFavoritesAsync(user, request.MediaKeys, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk favorites add failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("favorites/remove")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaBulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RemoveFavorites(
        [FromBody] MediaKeysRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _bulk.RemoveFavoritesAsync(user, request.MediaKeys, cancellationToken).ConfigureAwait(false);
            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk favorites remove failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("move")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaBulkOperationResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Move(
        [FromBody] MediaMoveRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var result = await _bulk
                .MoveAsync(user, request.MediaKeys, request.TargetFolderKey, cancellationToken)
                .ConfigureAwait(false);

            return Ok(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk move failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("export-csv")]
    [MapToApiVersion("1.0")]
    [Produces("text/csv")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ExportCsv(
        [FromBody] MediaKeysRequest request,
        CancellationToken cancellationToken = default)
    {
        if (request is null || request.MediaKeys is null || request.MediaKeys.Count == 0)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            string csv = await _bulk
                .ExportMetadataCsvAsync(user, request.MediaKeys, cancellationToken)
                .ConfigureAwait(false);

            byte[] bytes = Encoding.UTF8.GetBytes(csv);
            return new FileContentResult(bytes, "text/csv")
            {
                FileDownloadName = "media-order-export.csv",
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Media Order bulk CSV export rejected");
            return BadRequest(new { detail = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order bulk CSV export failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

public sealed class MediaKeysRequest
{
    public required IReadOnlyList<Guid> MediaKeys { get; init; }
}

public sealed class MediaMoveRequest
{
    public required IReadOnlyList<Guid> MediaKeys { get; init; }

    public Guid? TargetFolderKey { get; init; }
}
