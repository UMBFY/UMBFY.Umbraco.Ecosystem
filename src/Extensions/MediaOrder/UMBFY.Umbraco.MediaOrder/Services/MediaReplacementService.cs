using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <inheritdoc cref="IMediaReplacementService" />
public sealed class MediaReplacementService : IMediaReplacementService
{
    private readonly IMediaUploadPolicy _uploadPolicy;
    private readonly IMediaService _mediaService;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IMediaMetadataIndexService _indexService;
    private readonly MediaFileManager _mediaFileManager;
    private readonly MediaUrlGeneratorCollection _mediaUrlGenerators;
    private readonly IShortStringHelper _shortStringHelper;
    private readonly IContentTypeBaseServiceProvider _contentTypeBaseServiceProvider;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaReplacementService> _logger;

    public MediaReplacementService(
        IMediaUploadPolicy uploadPolicy,
        IMediaService mediaService,
        IMediaOrderAuthorizationService authorization,
        IMediaMetadataIndexService indexService,
        MediaFileManager mediaFileManager,
        MediaUrlGeneratorCollection mediaUrlGenerators,
        IShortStringHelper shortStringHelper,
        IContentTypeBaseServiceProvider contentTypeBaseServiceProvider,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaReplacementService> logger)
    {
        _uploadPolicy = uploadPolicy;
        _mediaService = mediaService;
        _authorization = authorization;
        _indexService = indexService;
        _mediaFileManager = mediaFileManager;
        _mediaUrlGenerators = mediaUrlGenerators;
        _shortStringHelper = shortStringHelper;
        _contentTypeBaseServiceProvider = contentTypeBaseServiceProvider;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<MediaReplacementResult> ReplaceAsync(
        IUser user,
        Guid mediaKey,
        Stream content,
        string fileName,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(content);
        cancellationToken.ThrowIfCancellationRequested();

        if (mediaKey == Guid.Empty)
            return Fail(mediaKey, MediaReplacementError.NotFound, "Media key missing.");

        // The site's own upload rules apply (Umbraco:CMS:Content allowed/disallowed extensions).
        string extension = _uploadPolicy.GetExtension(fileName);
        if (!_uploadPolicy.IsExtensionAllowed(extension))
            return Fail(mediaKey, MediaReplacementError.InvalidExtension, "This file type is not allowed by the site's upload settings.");

        if (!content.CanRead)
            return Fail(mediaKey, MediaReplacementError.EmptyFile, "Content stream is not readable.");

        if (content.CanSeek && content.Length == 0)
            return Fail(mediaKey, MediaReplacementError.EmptyFile, "Content stream is empty.");

        if (content.CanSeek
            && _options.MaxIndexedFileSizeBytes > 0
            && content.Length > _options.MaxIndexedFileSizeBytes)
        {
            return Fail(mediaKey, MediaReplacementError.FileTooLarge, "Replacement exceeds the configured maximum file size.");
        }

        if (!await _authorization.CanAccessMediaAsync(user, mediaKey, cancellationToken).ConfigureAwait(false))
            return Fail(mediaKey, MediaReplacementError.Unauthorized, "Not authorized.");

        IMedia? media = _mediaService.GetByIds([mediaKey]).FirstOrDefault();
        if (media is null)
            return Fail(mediaKey, MediaReplacementError.NotFound, "Media not found.");

        if (!media.HasProperty(Constants.Conventions.Media.File))
            return Fail(mediaKey, MediaReplacementError.TypeMismatch, "Media type has no file property to replace.");

        // The new file must be one the item's media type accepts (an Image stays an image).
        IReadOnlyList<IMediaType> accepting = await _uploadPolicy.GetMediaTypesForExtensionAsync(extension).ConfigureAwait(false);
        if (!accepting.Any(t => t.Key == media.ContentType.Key))
        {
            return Fail(
                mediaKey,
                MediaReplacementError.TypeMismatch,
                $"A .{extension} file cannot replace this {media.ContentType.Alias} item. Choose a file of the same kind.");
        }

        try
        {
            if (content.CanSeek)
                content.Seek(0, SeekOrigin.Begin);

            // Preserves the media identity (key/id) but regenerates the stored file path; see interface docs.
            media.SetValue(
                _mediaFileManager,
                _mediaUrlGenerators,
                _shortStringHelper,
                _contentTypeBaseServiceProvider,
                Constants.Conventions.Media.File,
                fileName,
                content);

            _mediaService.Save(media);

            await _indexService.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);

            return new MediaReplacementResult { MediaKey = mediaKey, Success = true };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Media Order failed to replace media {MediaKey}", mediaKey);
            return Fail(mediaKey, MediaReplacementError.Exception, "Unexpected error replacing media.");
        }
    }

    private static MediaReplacementResult Fail(Guid mediaKey, string errorCode, string detail) =>
        new() { MediaKey = mediaKey, Success = false, ErrorCode = errorCode, Detail = detail };
}
