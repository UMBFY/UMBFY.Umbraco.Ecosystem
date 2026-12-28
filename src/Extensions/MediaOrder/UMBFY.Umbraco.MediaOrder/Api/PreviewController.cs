using Asp.Versioning;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Api.Management.Controllers;
using Umbraco.Cms.Api.Management.Routing;
using Umbraco.Cms.Web.Common.Authorization;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

[ApiController]
[ApiVersion("1.0")]
[VersionedApiBackOfficeRoute("umbfy/media-order/media")]
[ApiExplorerSettings(GroupName = "UMBFY Media Order")]
[Authorize(Policy = AuthorizationPolicies.SectionAccessForMediaTree)]
public sealed class PreviewController : ManagementApiControllerBase
{
    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IMediaFavoritesService _favorites;
    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;
    private readonly ILogger<PreviewController> _logger;

    public PreviewController(
        IMediaMetadataStore metadataStore,
        IMediaOrderAuthorizationService authorization,
        IMediaFavoritesService favorites,
        IBackOfficeSecurityAccessor backOfficeSecurityAccessor,
        ILogger<PreviewController> logger)
    {
        _metadataStore = metadataStore;
        _authorization = authorization;
        _favorites = favorites;
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
        _logger = logger;
    }

    [HttpGet("{mediaKey:guid}/preview")]
    [MapToApiVersion("1.0")]
    [ProducesResponseType(typeof(MediaPreviewResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Get(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return NotFound();

        var user = _backOfficeSecurityAccessor.GetCurrentUser();
        if (user is null)
            return Unauthorized();

        try
        {
            // Collapse forbidden to NotFound so the response cannot be used to probe for media existence.
            if (!await _authorization.CanAccessMediaAsync(user, mediaKey, cancellationToken).ConfigureAwait(false))
                return NotFound();

            var dto = await _metadataStore.GetByMediaKeyAsync(mediaKey, cancellationToken).ConfigureAwait(false);
            if (dto is null)
                return NotFound();

            var isFavorite = await _favorites.IsFavoriteAsync(user, mediaKey, cancellationToken).ConfigureAwait(false);

            return Ok(MediaPreviewResponse.From(dto, isFavorite));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order preview failed for {MediaKey}", mediaKey);
            return Problem(statusCode: StatusCodes.Status500InternalServerError);
        }
    }
}

/// <summary>
/// A safe, back office-facing summary of a media item's indexed metadata. Deliberately excludes
/// any storage path to avoid disclosing unrestricted file-system locations.
/// </summary>
public sealed class MediaPreviewResponse
{
    public required Guid MediaKey { get; init; }

    public required string Name { get; init; }

    public required string MediaTypeAlias { get; init; }

    public string? Extension { get; init; }

    public string? MimeType { get; init; }

    public long? FileSizeBytes { get; init; }

    public int? Width { get; init; }

    public int? Height { get; init; }

    public required DateTime CreateDateUtc { get; init; }

    public required DateTime UpdateDateUtc { get; init; }

    public required string IndexStatus { get; init; }

    /// <summary>True when a content hash has been computed for the item.</summary>
    public required bool HasContentHash { get; init; }

    public required bool IsFavorite { get; init; }

    public static MediaPreviewResponse From(MediaMetadataIndexDto dto, bool isFavorite) =>
        new()
        {
            MediaKey = dto.MediaKey,
            Name = dto.MediaName,
            MediaTypeAlias = dto.MediaTypeAlias,
            Extension = dto.Extension,
            MimeType = dto.MimeType,
            FileSizeBytes = dto.FileSizeBytes,
            Width = dto.Width,
            Height = dto.Height,
            CreateDateUtc = dto.CreateDateUtc,
            UpdateDateUtc = dto.UpdateDateUtc,
            IndexStatus = dto.IndexStatus,
            HasContentHash = !string.IsNullOrWhiteSpace(dto.ContentHash),
            IsFavorite = isFavorite,
        };
}
