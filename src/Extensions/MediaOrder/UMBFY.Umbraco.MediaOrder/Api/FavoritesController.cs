using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/favorites")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class FavoritesController : ManagementApiControllerBase
{
    private readonly IMediaFavoritesService _favorites;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<FavoritesController> _logger;

    public FavoritesController(
        IMediaFavoritesService favorites,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<FavoritesController> logger)
    {
        _favorites = favorites;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FavoritesListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> List(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 100,
        CancellationToken cancellationToken = default)
    {
        if (skip < 0 || take < 1)
            return BadRequest();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var (mediaKeys, total) = await _favorites
                .ListAsync(user, skip, take, cancellationToken)
                .ConfigureAwait(false);

            return Ok(new FavoritesListResponse
            {
                MediaKeys = mediaKeys,
                Total = total,
                Skip = skip,
                Take = take,
            });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order favorites list failed");
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpPost("{mediaKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var added = await _favorites.AddAsync(user, mediaKey, cancellationToken).ConfigureAwait(false);

            // A false result means the favorite could not be recorded (feature disabled, media
            // missing, or forbidden). Collapse all of those to NotFound to avoid existence disclosure.
            return added ? Ok() : NotFound();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order favorite add failed for {MediaKey}", mediaKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpDelete("{mediaKey:guid}")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var removed = await _favorites.RemoveAsync(user, mediaKey, cancellationToken).ConfigureAwait(false);
            return removed ? Ok() : NotFound();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order favorite remove failed for {MediaKey}", mediaKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }

    [HttpGet("{mediaKey:guid}/status")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(FavoriteStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Status(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            var isFavorite = await _favorites.IsFavoriteAsync(user, mediaKey, cancellationToken).ConfigureAwait(false);
            return Ok(new FavoriteStatusResponse { MediaKey = mediaKey, IsFavorite = isFavorite });
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order favorite status failed for {MediaKey}", mediaKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

public sealed class FavoritesListResponse
{
    public required IReadOnlyList<Guid> MediaKeys { get; init; }

    public required long Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}

public sealed class FavoriteStatusResponse
{
    public required Guid MediaKey { get; init; }

    public required bool IsFavorite { get; init; }
}
