using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.MediaOrder.Services;

public sealed class MediaBulkOperationService : IMediaBulkOperationService
{
    private const string ErrorUnauthorized = "Unauthorized";
    private const string ErrorNotFound = "NotFound";
    private const string ErrorCancelled = "Cancelled";
    private const string ErrorException = "Exception";
    private const string ErrorInvalidTarget = "InvalidTarget";

    private readonly IMediaService _mediaService;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IMediaFavoriteStore _favoriteStore;
    private readonly IMediaMetadataStore _metadataStore;
    private readonly IMediaMetadataIndexService _indexService;
    private readonly IMediaOperationStore _operationStore;
    private readonly MediaOrderOptions _options;
    private readonly ILogger<MediaBulkOperationService> _logger;

    public MediaBulkOperationService(
        IMediaService mediaService,
        IMediaOrderAuthorizationService authorization,
        IMediaFavoriteStore favoriteStore,
        IMediaMetadataStore metadataStore,
        IMediaMetadataIndexService indexService,
        IMediaOperationStore operationStore,
        IOptions<MediaOrderOptions> options,
        ILogger<MediaBulkOperationService> logger)
    {
        _mediaService = mediaService;
        _authorization = authorization;
        _favoriteStore = favoriteStore;
        _metadataStore = metadataStore;
        _indexService = indexService;
        _operationStore = operationStore;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<IReadOnlyList<MediaRenamePreviewItem>> PreviewRenameAsync(
        IUser user,
        MediaRenameRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Guid[] keys = NormalizeKeys(request.MediaKeys);
        if (keys.Length == 0)
            return [];

        Dictionary<Guid, IMedia> lookup = LoadMedia(keys);
        DateTime campaignDate = (request.CampaignDate ?? DateTime.UtcNow).Date;
        int padding = Math.Clamp(request.NumberPadding, 1, 6);

        var preview = new List<MediaRenamePreviewItem>(keys.Length);
        int number = request.StartNumber;
        foreach (Guid key in keys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!lookup.TryGetValue(key, out IMedia? media))
                continue;

            bool authorized =
                await _authorization.CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false);

            preview.Add(new MediaRenamePreviewItem
            {
                MediaKey = key,
                OriginalName = media.Name ?? string.Empty,
                ProposedName = BuildName(request.Pattern, media.Name ?? string.Empty, number, padding, campaignDate),
                Authorized = authorized,
            });

            number++;
        }

        return preview;
    }

    public async Task<MediaBulkOperationResult> ExecuteRenameAsync(
        IUser user,
        MediaRenameRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Guid[] keys = NormalizeKeys(request.MediaKeys);

        if (TryRejectBatch(MediaBulkOperationType.Rename, keys, out MediaBulkOperationResult? rejected))
            return rejected!;

        MediaOperationDto operation = await BeginOperationAsync(
            user, MediaBulkOperationType.Rename, keys, cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, IMedia> lookup = LoadMedia(keys);
        DateTime campaignDate = (request.CampaignDate ?? DateTime.UtcNow).Date;
        int padding = Math.Clamp(request.NumberPadding, 1, 6);

        var results = new List<MediaBulkItemResult>(keys.Length);
        int number = request.StartNumber;

        foreach (Guid key in keys)
        {
            MediaBulkItemResult itemResult = await RenameItemAsync(
                user,
                operation.OperationKey,
                key,
                lookup,
                request.Pattern,
                number,
                padding,
                campaignDate,
                cancellationToken).ConfigureAwait(false);

            results.Add(itemResult);
            number++;
        }

        return await CompleteOperationAsync(operation, results, cancellationToken).ConfigureAwait(false);
    }

    public Task<MediaBulkOperationResult> AddFavoritesAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default) =>
        RunFavoriteAsync(user, mediaKeys, MediaBulkOperationType.FavoriteAdd, add: true, cancellationToken);

    public Task<MediaBulkOperationResult> RemoveFavoritesAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default) =>
        RunFavoriteAsync(user, mediaKeys, MediaBulkOperationType.FavoriteRemove, add: false, cancellationToken);

    public async Task<string> ExportMetadataCsvAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        Guid[] keys = NormalizeKeys(mediaKeys);
        if (keys.Length == 0)
            return MediaMetadataCsvWriter.Write([]);

        if (keys.Length > _options.MaxBatchSize)
        {
            throw new InvalidOperationException(
                $"Batch of {keys.Length} exceeds the maximum of {_options.MaxBatchSize}.");
        }

        IReadOnlyList<Guid> authorized = await _authorization
            .FilterAuthorizedMediaKeysAsync(user, keys, cancellationToken)
            .ConfigureAwait(false);

        // Re-check auth per key (FilterAuthorized already does; keep explicit loop for clarity/security).
        var authorizedSet = new HashSet<Guid>();
        foreach (Guid key in authorized)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await _authorization.CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
                authorizedSet.Add(key);
        }

        if (authorizedSet.Count == 0)
            return MediaMetadataCsvWriter.Write([]);

        IReadOnlyList<MediaMetadataIndexDto> rows = await _metadataStore
            .GetByMediaKeysAsync(authorizedSet, cancellationToken)
            .ConfigureAwait(false);

        // Preserve request order for authorized keys that have index rows.
        Dictionary<Guid, MediaMetadataIndexDto> byKey = rows
            .GroupBy(r => r.MediaKey)
            .ToDictionary(g => g.Key, g => g.First());

        var ordered = new List<MediaMetadataIndexDto>(byKey.Count);
        foreach (Guid key in keys)
        {
            if (authorizedSet.Contains(key) && byKey.TryGetValue(key, out MediaMetadataIndexDto? row))
                ordered.Add(row);
        }

        return MediaMetadataCsvWriter.Write(ordered);
    }

    public async Task<MediaBulkOperationResult> MoveAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        Guid? targetFolderKey,
        CancellationToken cancellationToken = default)
    {
        Guid[] keys = NormalizeKeys(mediaKeys);

        if (TryRejectBatch(MediaBulkOperationType.Move, keys, out MediaBulkOperationResult? rejected))
            return rejected!;

        int targetId = Constants.System.Root;
        if (targetFolderKey.HasValue && targetFolderKey.Value != Guid.Empty)
        {
            IMedia? target = _mediaService.GetByIds([targetFolderKey.Value]).FirstOrDefault();
            if (target is null
                || !await _authorization.CanAccessMediaAsync(user, targetFolderKey.Value, cancellationToken).ConfigureAwait(false))
            {
                return FailedResult(MediaBulkOperationType.Move, keys, ErrorInvalidTarget, "Target folder not found or not accessible.");
            }

            targetId = target.Id;
        }
        else if (!await _authorization.CanAccessRootAsync(user, cancellationToken).ConfigureAwait(false))
        {
            return FailedResult(MediaBulkOperationType.Move, keys, ErrorUnauthorized, "Media root is not accessible.");
        }

        MediaOperationDto operation = await BeginOperationAsync(
            user, MediaBulkOperationType.Move, keys, cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, IMedia> lookup = LoadMedia(keys);
        var results = new List<MediaBulkItemResult>(keys.Length);

        foreach (Guid key in keys)
        {
            results.Add(await MoveItemAsync(user, operation.OperationKey, key, lookup, targetId, cancellationToken).ConfigureAwait(false));
        }

        return await CompleteOperationAsync(operation, results, cancellationToken).ConfigureAwait(false);
    }

    private async Task<MediaBulkOperationResult> RunFavoriteAsync(
        IUser user,
        IReadOnlyList<Guid> mediaKeys,
        string operationType,
        bool add,
        CancellationToken cancellationToken)
    {
        Guid[] keys = NormalizeKeys(mediaKeys);

        if (TryRejectBatch(operationType, keys, out MediaBulkOperationResult? rejected))
            return rejected!;

        MediaOperationDto operation = await BeginOperationAsync(user, operationType, keys, cancellationToken).ConfigureAwait(false);
        var results = new List<MediaBulkItemResult>(keys.Length);

        foreach (Guid key in keys)
        {
            MediaBulkItemResult result;
            try
            {
                if (await _operationStore.IsCancelRequestedAsync(operation.OperationKey, cancellationToken).ConfigureAwait(false))
                {
                    result = Fail(key, ErrorCancelled, "Operation cancelled.");
                }
                else if (!await _authorization.CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
                {
                    result = Fail(key, ErrorUnauthorized, "Not authorized.");
                }
                else
                {
                    if (add)
                        await _favoriteStore.AddAsync(user.Key, key, cancellationToken).ConfigureAwait(false);
                    else
                        await _favoriteStore.RemoveAsync(user.Key, key, cancellationToken).ConfigureAwait(false);

                    result = Succeed(key);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Media Order bulk favorite failed for {MediaKey}", key);
                result = Fail(key, ErrorException, "Unexpected error.");
            }

            await RecordItemAsync(operation.OperationKey, result, cancellationToken).ConfigureAwait(false);
            results.Add(result);
        }

        return await CompleteOperationAsync(operation, results, cancellationToken).ConfigureAwait(false);
    }

    private async Task<MediaBulkItemResult> RenameItemAsync(
        IUser user,
        Guid operationKey,
        Guid key,
        IReadOnlyDictionary<Guid, IMedia> lookup,
        MediaRenamePattern pattern,
        int number,
        int padding,
        DateTime campaignDate,
        CancellationToken cancellationToken)
    {
        MediaBulkItemResult result;
        try
        {
            if (await _operationStore.IsCancelRequestedAsync(operationKey, cancellationToken).ConfigureAwait(false))
            {
                result = Fail(key, ErrorCancelled, "Operation cancelled.");
            }
            else if (!await _authorization.CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
            {
                result = Fail(key, ErrorUnauthorized, "Not authorized.");
            }
            else if (!lookup.TryGetValue(key, out IMedia? media))
            {
                result = Fail(key, ErrorNotFound, "Media not found.");
            }
            else
            {
                media.Name = BuildName(pattern, media.Name ?? string.Empty, number, padding, campaignDate);
                _mediaService.Save(media);
                await _indexService.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
                result = Succeed(key);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Media Order bulk rename failed for {MediaKey}", key);
            result = Fail(key, ErrorException, "Unexpected error.");
        }

        await RecordItemAsync(operationKey, result, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private async Task<MediaBulkItemResult> MoveItemAsync(
        IUser user,
        Guid operationKey,
        Guid key,
        IReadOnlyDictionary<Guid, IMedia> lookup,
        int targetId,
        CancellationToken cancellationToken)
    {
        MediaBulkItemResult result;
        try
        {
            if (await _operationStore.IsCancelRequestedAsync(operationKey, cancellationToken).ConfigureAwait(false))
            {
                result = Fail(key, ErrorCancelled, "Operation cancelled.");
            }
            else if (!await _authorization.CanAccessMediaAsync(user, key, cancellationToken).ConfigureAwait(false))
            {
                result = Fail(key, ErrorUnauthorized, "Not authorized.");
            }
            else if (!lookup.TryGetValue(key, out IMedia? media))
            {
                result = Fail(key, ErrorNotFound, "Media not found.");
            }
            else
            {
                _mediaService.Move(media, targetId);
                await _indexService.IndexMediaAsync(media, cancellationToken).ConfigureAwait(false);
                result = Succeed(key);
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Media Order bulk move failed for {MediaKey}", key);
            result = Fail(key, ErrorException, "Unexpected error.");
        }

        await RecordItemAsync(operationKey, result, cancellationToken).ConfigureAwait(false);
        return result;
    }

    private Task<MediaOperationDto> BeginOperationAsync(
        IUser user,
        string operationType,
        IReadOnlyList<Guid> keys,
        CancellationToken cancellationToken)
    {
        var operation = new MediaOperationDto
        {
            OperationKey = Guid.NewGuid(),
            OperationType = operationType,
            InitiatedBy = user.Key,
            Status = MediaOperationStatus.Running,
            TotalCount = keys.Count,
            StartedUtc = DateTime.UtcNow,
        };

        IEnumerable<MediaOperationItemDto> items = keys.Select(k => new MediaOperationItemDto
        {
            OperationKey = operation.OperationKey,
            MediaKey = k,
            Status = MediaOperationStatus.Pending,
        });

        return _operationStore.CreateAsync(operation, items, cancellationToken);
    }

    private Task RecordItemAsync(Guid operationKey, MediaBulkItemResult result, CancellationToken cancellationToken) =>
        _operationStore.UpdateItemAsync(
            operationKey,
            result.MediaKey,
            result.Success ? MediaOperationStatus.Completed : MediaOperationStatus.Failed,
            result.ErrorCode,
            result.Detail,
            cancellationToken);

    private async Task<MediaBulkOperationResult> CompleteOperationAsync(
        MediaOperationDto operation,
        IReadOnlyList<MediaBulkItemResult> results,
        CancellationToken cancellationToken)
    {
        int success = results.Count(r => r.Success);
        int failure = results.Count - success;
        bool cancelled = results.Any(r => r.ErrorCode == ErrorCancelled);

        string status = cancelled
            ? MediaOperationStatus.Cancelled
            : failure == 0
                ? MediaOperationStatus.Completed
                : success == 0
                    ? MediaOperationStatus.Failed
                    : MediaOperationStatus.CompletedWithErrors;

        string summary = $"{success} succeeded, {failure} failed of {results.Count}.";

        await _operationStore.UpdateStatusAsync(
            operation.OperationKey,
            status,
            success,
            failure,
            summary,
            completed: true,
            cancellationToken).ConfigureAwait(false);

        return new MediaBulkOperationResult
        {
            OperationKey = operation.OperationKey,
            OperationType = operation.OperationType,
            Status = status,
            TotalCount = results.Count,
            SuccessCount = success,
            FailureCount = failure,
            Summary = summary,
            Items = results,
        };
    }

    private bool TryRejectBatch(string operationType, Guid[] keys, out MediaBulkOperationResult? rejected)
    {
        if (keys.Length == 0)
        {
            rejected = EmptyResult(operationType);
            return true;
        }

        if (keys.Length > _options.MaxBatchSize)
        {
            rejected = FailedResult(
                operationType,
                keys,
                "BatchSizeExceeded",
                $"Batch of {keys.Length} exceeds the maximum of {_options.MaxBatchSize}.");
            return true;
        }

        rejected = null;
        return false;
    }

    private Dictionary<Guid, IMedia> LoadMedia(IReadOnlyList<Guid> keys) =>
        _mediaService.GetByIds(keys)
            .Where(m => m is not null)
            .GroupBy(m => m.Key)
            .ToDictionary(g => g.Key, g => g.First());

    private static Guid[] NormalizeKeys(IReadOnlyList<Guid>? keys) =>
        keys is null ? [] : keys.Where(k => k != Guid.Empty).Distinct().ToArray();

    internal static string BuildName(
        MediaRenamePattern pattern,
        string originalName,
        int number,
        int padding,
        DateTime campaignDate)
    {
        string num = Math.Max(0, number).ToString(CultureInfo.InvariantCulture).PadLeft(padding, '0');
        return pattern switch
        {
            MediaRenamePattern.Product => $"product-{num}",
            MediaRenamePattern.Campaign => $"campaign-{campaignDate:yyyyMMdd}-{num}",
            _ => $"{SanitizeOriginal(originalName)}-{num}",
        };
    }

    internal static string SanitizeOriginal(string originalName)
    {
        string trimmed = originalName.Trim();
        return string.IsNullOrEmpty(trimmed) ? "media" : trimmed;
    }

    private static MediaBulkItemResult Succeed(Guid key) => new() { MediaKey = key, Success = true };

    private static MediaBulkItemResult Fail(Guid key, string errorCode, string detail) =>
        new() { MediaKey = key, Success = false, ErrorCode = errorCode, Detail = detail };

    private static MediaBulkOperationResult EmptyResult(string operationType) => new()
    {
        OperationKey = Guid.Empty,
        OperationType = operationType,
        Status = MediaOperationStatus.Completed,
        TotalCount = 0,
        SuccessCount = 0,
        FailureCount = 0,
        Summary = "No media items supplied.",
        Items = [],
    };

    private static MediaBulkOperationResult FailedResult(string operationType, Guid[] keys, string errorCode, string detail) => new()
    {
        OperationKey = Guid.Empty,
        OperationType = operationType,
        Status = MediaOperationStatus.Failed,
        TotalCount = keys.Length,
        SuccessCount = 0,
        FailureCount = keys.Length,
        Summary = detail,
        Items = keys.Select(k => new MediaBulkItemResult
        {
            MediaKey = k,
            Success = false,
            ErrorCode = errorCode,
            Detail = detail,
        }).ToArray(),
    };
}
