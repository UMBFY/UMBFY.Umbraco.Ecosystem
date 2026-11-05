using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Indexing;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaMetadataIndexService : IMediaMetadataIndexService
{
    private const string FolderMediaTypeAlias = "Folder";

    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaService _mediaService;
    private readonly MediaFileManager _mediaFileManager;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaMetadataIndexService> _logger;

    public MediaMetadataIndexService(
        IMediaMetadataStore metadataStore,
        IMediaService mediaService,
        MediaFileManager mediaFileManager,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaMetadataIndexService> logger)
    {
        _metadataStore = metadataStore;
        _mediaService = mediaService;
        _mediaFileManager = mediaFileManager;
        _options = options.Value;
        _logger = logger;
    }

    public async Task IndexMediaAsync(IMedia media, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(media);
        cancellationToken.ThrowIfCancellationRequested();

        if (!_options.MetadataIndexingEnabled)
            return;

        if (media.Key == Guid.Empty)
            return;

        MediaMetadataIndexDto dto = BuildDto(media);
        string? filePath = ResolveMediaFilePath(media);
        bool shouldHash = ShouldComputeHash(media, dto, filePath);

        // Persist core metadata immediately (HashPending) so queries/sorting work before hashing completes.
        dto.IndexStatus = shouldHash ? MediaIndexStatus.HashPending : MediaIndexStatus.Indexed;
        dto.LastIndexedUtc = DateTime.UtcNow;
        await _metadataStore.UpsertAsync(dto, cancellationToken).ConfigureAwait(false);

        if (!shouldHash)
            return;

        string? hash = await TryComputeHashAsync(filePath!, cancellationToken).ConfigureAwait(false);

        dto.ContentHash = hash;
        dto.HashAlgorithm = hash is null ? null : MediaContentHashCalculator.AlgorithmName;
        dto.FileFingerprint = hash is null ? null : BuildFingerprint(dto.FileSizeBytes, dto.Extension, hash);
        dto.IndexStatus = MediaIndexStatus.Indexed;
        dto.ErrorCode = hash is null ? "HashUnavailable" : null;
        dto.LastIndexedUtc = DateTime.UtcNow;
        await _metadataStore.UpsertAsync(dto, cancellationToken).ConfigureAwait(false);
    }

    public Task RemoveMediaAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        if (mediaKey == Guid.Empty)
            return Task.CompletedTask;

        return _metadataStore.DeleteByMediaKeyAsync(mediaKey, cancellationToken);
    }

    public async Task<bool> EnsureIndexedAsync(IMedia media, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(media);

        if (!_options.MetadataIndexingEnabled || media.Key == Guid.Empty)
            return false;

        MediaMetadataIndexDto? existing =
            await _metadataStore.GetByMediaKeyAsync(media.Key, cancellationToken).ConfigureAwait(false);

        if (existing is not null
            && existing.IndexStatus == MediaIndexStatus.Indexed
            && existing.UpdateDateUtc >= media.UpdateDate.ToUniversalTime())
        {
            return false;
        }

        await IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private MediaMetadataIndexDto BuildDto(IMedia media)
    {
        long? fileSizeBytes = MediaFileSizeSort.ParseBytes(TryGetValue(media, Constants.Conventions.Media.Bytes));
        int? width = ParseInt(TryGetValue(media, Constants.Conventions.Media.Width));
        int? height = ParseInt(TryGetValue(media, Constants.Conventions.Media.Height));
        string? extension = NormalizeExtension(TryGetValue(media, Constants.Conventions.Media.Extension) as string);

        return new MediaMetadataIndexDto
        {
            MediaKey = media.Key,
            ParentKey = ResolveParentKey(media),
            MediaName = media.Name ?? string.Empty,
            MediaTypeAlias = media.ContentType?.Alias ?? string.Empty,
            Extension = extension,
            MimeType = ResolveMimeType(extension),
            FileSizeBytes = fileSizeBytes,
            Width = width,
            Height = height,
            CreateDateUtc = media.CreateDate.ToUniversalTime(),
            UpdateDateUtc = media.UpdateDate.ToUniversalTime(),
            SortOrder = media.SortOrder,
        };
    }

    private Guid? ResolveParentKey(IMedia media)
    {
        // ParentId is -1 at the media root; root-level items store a null parent key.
        if (media.ParentId <= 0)
            return null;

        try
        {
            // GetById(int) remains on IMediaService across Umbraco 17/18 (only the Guid overload was removed).
            IMedia? parent = _mediaService.GetById(media.ParentId);
            return parent?.Key;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Media Order could not resolve parent key for media {MediaKey}", media.Key);
            return null;
        }
    }

    private bool ShouldComputeHash(IMedia media, MediaMetadataIndexDto dto, string? filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            return false;

        if (string.Equals(dto.MediaTypeAlias, FolderMediaTypeAlias, StringComparison.OrdinalIgnoreCase))
            return false;

        // 0 == no limit.
        if (_options.MaxIndexedFileSizeBytes > 0
            && dto.FileSizeBytes.HasValue
            && dto.FileSizeBytes.Value > _options.MaxIndexedFileSizeBytes)
        {
            _logger.LogDebug(
                "Media Order skipped hashing {MediaKey}; size {Size} exceeds limit {Limit}",
                media.Key,
                dto.FileSizeBytes,
                _options.MaxIndexedFileSizeBytes);
            return false;
        }

        return true;
    }

    private async Task<string?> TryComputeHashAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            if (!_mediaFileManager.FileSystem.FileExists(filePath))
                return null;

            await using Stream stream = _mediaFileManager.FileSystem.OpenFile(filePath);
            return await MediaContentHashCalculator.ComputeAsync(stream, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Media Order failed to hash media file at {Path}", filePath);
            return null;
        }
    }

    private string? ResolveMediaFilePath(IMedia media)
    {
        object? raw = TryGetValue(media, Constants.Conventions.Media.File);
        if (raw is null)
            return null;

        string value = (raw as string ?? raw.ToString() ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(value))
            return null;

        if (value.StartsWith('{'))
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(value);
                if (doc.RootElement.TryGetProperty("src", out JsonElement src) && src.ValueKind == JsonValueKind.String)
                    return src.GetString();
                return null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        return value;
    }

    private static object? TryGetValue(IMedia media, string alias)
    {
        try
        {
            return media.HasProperty(alias) ? media.GetValue(alias) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static int? ParseInt(object? value)
    {
        long? parsed = MediaFileSizeSort.ParseBytes(value);
        if (!parsed.HasValue)
            return null;

        return parsed.Value is >= int.MinValue and <= int.MaxValue ? (int)parsed.Value : null;
    }

    private static string? NormalizeExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return null;

        return extension.TrimStart('.').ToLowerInvariant();
    }

    private static string BuildFingerprint(long? fileSizeBytes, string? extension, string contentHash) =>
        $"{fileSizeBytes?.ToString() ?? "0"}:{extension ?? string.Empty}:{contentHash}";

    private static string? ResolveMimeType(string? extension) => extension switch
    {
        null or "" => null,
        "jpg" or "jpeg" => "image/jpeg",
        "png" => "image/png",
        "gif" => "image/gif",
        "webp" => "image/webp",
        "svg" => "image/svg+xml",
        "bmp" => "image/bmp",
        "tiff" or "tif" => "image/tiff",
        "ico" => "image/x-icon",
        "avif" => "image/avif",
        "pdf" => "application/pdf",
        "mp4" => "video/mp4",
        "webm" => "video/webm",
        "mov" => "video/quicktime",
        "mp3" => "audio/mpeg",
        "wav" => "audio/wav",
        "zip" => "application/zip",
        "doc" => "application/msword",
        "docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        "xls" => "application/vnd.ms-excel",
        "xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        _ => null,
    };
}
