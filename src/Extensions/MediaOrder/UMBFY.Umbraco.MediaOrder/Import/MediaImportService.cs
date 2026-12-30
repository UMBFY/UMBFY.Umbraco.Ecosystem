using System.Text;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.MediaOrder.Authorization;
using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Persistence;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using UMBFY.Umbraco.MediaOrder.Services;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.MediaOrder.Import;

public interface IMediaImportService
{
    /// <summary>Validates the selection and returns what would happen. Changes nothing.</summary>
    Task<MediaImportPlan> PlanAsync(IUser user, MediaImportPlanRequest request, CancellationToken cancellationToken = default);

    /// <summary>Re-plans and records the import. Calling it again with the same operation key returns the stored plan.</summary>
    Task<MediaImportPlan> StartAsync(IUser user, MediaImportPlanRequest request, CancellationToken cancellationToken = default);

    /// <summary>Creates (or reuses) every planned folder, parents first. Safe to call again.</summary>
    Task<IReadOnlyList<MediaImportItemResult>> CreateFoldersAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default);

    /// <summary>Creates one media item from an uploaded temporary file. Safe to call again for the same item.</summary>
    Task<MediaImportItemResult> ImportFileAsync(
        IUser user,
        Guid operationKey,
        string clientItemId,
        Guid temporaryFileId,
        CancellationToken cancellationToken = default);

    Task<MediaImportStatusResponse> CompleteAsync(
        IUser user,
        Guid operationKey,
        MediaImportCompleteRequest request,
        CancellationToken cancellationToken = default);

    Task<MediaImportStatusResponse> CancelAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default);

    Task<MediaImportStatusResponse> GetStatusAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default);

    Task<string> GetReportCsvAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaImportStatusResponse>> GetHistoryAsync(IUser user, int take, CancellationToken cancellationToken = default);

    /// <summary>
    /// The folder uploads should go to: <paramref name="preferredKey"/> (null = Media root) when the user may use it,
    /// otherwise the first of their media start folders. Changes nothing.
    /// </summary>
    Task<MediaImportDefaultDestinationResponse> GetDefaultDestinationAsync(
        IUser user,
        Guid? preferredKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Finds or creates a chain of folders below <paramref name="baseKey"/> (null = Media root) and returns the last one.
    /// Used by the Smart Media Picker for per-content upload folders. Same permission rules as an import destination.
    /// </summary>
    Task<MediaImportDestinationResponse> ResolveFolderPathAsync(
        IUser user,
        Guid? baseKey,
        IReadOnlyList<string> segments,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Smart Folder Import. Files reach the server through Umbraco's temporary-file API (which enforces the site's upload
/// rules and size limits); this service then creates folders and media through <see cref="IMediaEditingService"/>, so
/// media type rules, validation and notifications all apply. Every item is keyed by (operation, client item id), so a
/// retry or a double submit returns the item created the first time instead of creating a second one.
/// </summary>
public sealed class MediaImportService : IMediaImportService
{
    // Serialises media creation on this server: folders (so two imports cannot both create "Photos" under the same
    // parent) and files (as Umbraco's own dropzone does). Uploads to temporary files still run in parallel; only the
    // short create step is one at a time, which keeps SQLite from contending on the media tree lock.
    private static readonly SemaphoreSlim CreateLock = new(1, 1);

    private readonly IMediaImportStore _store;
    private readonly IMediaMetadataStore _metadata;
    private readonly IMediaImportTreeReader _tree;
    private readonly IMediaUploadPolicy _uploadPolicy;
    private readonly IMediaEditingService _mediaEditingService;
    private readonly IMediaOrderAuthorizationService _authorization;
    private readonly IMediaMetadataIndexService _index;
    private readonly IOptionsMonitor<MediaOrderOptions> _options;
    private readonly ILogger<MediaImportService> _logger;

    public MediaImportService(
        IMediaImportStore store,
        IMediaMetadataStore metadata,
        IMediaImportTreeReader tree,
        IMediaUploadPolicy uploadPolicy,
        IMediaEditingService mediaEditingService,
        IMediaOrderAuthorizationService authorization,
        IMediaMetadataIndexService index,
        IOptionsMonitor<MediaOrderOptions> options,
        ILogger<MediaImportService> logger)
    {
        _store = store;
        _metadata = metadata;
        _tree = tree;
        _uploadPolicy = uploadPolicy;
        _mediaEditingService = mediaEditingService;
        _authorization = authorization;
        _index = index;
        _options = options;
        _logger = logger;
    }

    public async Task<MediaImportPlan> PlanAsync(IUser user, MediaImportPlanRequest request, CancellationToken cancellationToken = default)
    {
        MediaOrderOptions options = EnsureEnabled();
        ImportNode? destination = await ResolveDestinationAsync(user, request.DestinationKey, cancellationToken).ConfigureAwait(false);
        var planner = new MediaImportPlanner(_tree, _uploadPolicy);
        MediaImportPlan plan = await planner
            .PlanAsync(
                request,
                destination,
                new MediaImportLimits(options.MaxImportFiles, options.MaxImportFolders, options.MaxImportDepth, options.LargeFileThresholdBytes),
                cancellationToken)
            .ConfigureAwait(false);

        if (options.DuplicateDetectionEnabled)
            await AnnotateDuplicatesAsync(user, request, plan, cancellationToken).ConfigureAwait(false);

        return plan;
    }

    /// <summary>
    /// Marks files whose identical content already exists (scoped to what the user can access) or appears twice in the
    /// selection. Informational only: identical files are still uploaded unless the editor deselects them.
    /// </summary>
    private async Task AnnotateDuplicatesAsync(IUser user, MediaImportPlanRequest request, MediaImportPlan plan, CancellationToken cancellationToken)
    {
        Dictionary<string, string> hashById = request.Files
            .Where(f => IsSha256(f.ContentHash))
            .ToDictionary(f => f.ClientItemId, f => f.ContentHash!.ToLowerInvariant(), StringComparer.Ordinal);
        if (hashById.Count == 0)
            return;

        List<MediaImportPlanFile> uploads = plan.Files
            .Where(f => MediaImportAction.Uploads(f.Action) && hashById.ContainsKey(f.ClientItemId))
            .ToList();
        IReadOnlyDictionary<string, int> existing = await _metadata
            .CountByContentHashAsync(uploads.Select(f => hashById[f.ClientItemId]).ToArray(), _authorization.GetScope(user), cancellationToken)
            .ConfigureAwait(false);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (MediaImportPlanFile file in uploads)
        {
            string hash = hashById[file.ClientItemId];
            file.ExistingCopies = existing.GetValueOrDefault(hash);
            if (file.ExistingCopies > 0)
                plan.Summary.FilesAlreadyInLibrary++;
            if (!seen.Add(hash))
                plan.Summary.DuplicatesInSelection++;
        }

        var warnings = plan.Warnings.ToList();
        if (plan.Summary.FilesAlreadyInLibrary > 0)
            warnings.Add($"{plan.Summary.FilesAlreadyInLibrary} file(s) already exist in the library with identical content. They will still be imported; review them later under Exact duplicates.");
        if (plan.Summary.DuplicatesInSelection > 0)
            warnings.Add($"{plan.Summary.DuplicatesInSelection} file(s) are identical to another file in this folder.");
        plan.Warnings = warnings;
    }

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(Uri.IsHexDigit);

    public async Task<MediaImportPlan> StartAsync(IUser user, MediaImportPlanRequest request, CancellationToken cancellationToken = default)
    {
        if (request.OperationKey == Guid.Empty)
            throw new MediaImportException(MediaImportErrorCode.InvalidOptions, "The import needs an operation id.");

        MediaImportDto? existing = await _store.GetAsync(request.OperationKey, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            EnsureOwner(user, existing);
            return await BuildStoredPlanAsync(existing, cancellationToken).ConfigureAwait(false);
        }

        MediaImportPlan plan = await PlanAsync(user, request, cancellationToken).ConfigureAwait(false);
        if (plan.Summary.FilesToUpload == 0 && plan.Summary.FoldersToCreate == 0)
            throw new MediaImportException(MediaImportErrorCode.InvalidPath, "Nothing to import: every file is skipped or not allowed.");

        DateTime now = DateTime.UtcNow;
        var operation = new MediaImportDto
        {
            OperationKey = request.OperationKey,
            InitiatedBy = user.Key,
            DestinationKey = request.DestinationKey,
            SourceRootName = Clip(plan.RootName ?? string.Empty, 255),
            IncludeRoot = request.IncludeRoot,
            FolderConflict = request.FolderConflict,
            FileConflict = request.FileConflict,
            Status = MediaImportStatus.Running,
            TotalFiles = plan.Summary.FilesToUpload,
            TotalFolders = plan.Summary.FoldersToCreate + plan.Summary.FoldersReused,
            TotalBytes = plan.Summary.BytesToUpload,
            StartedUtc = now,
        };

        var items = new List<MediaImportItemDto>(plan.Folders.Count + plan.Files.Count);
        items.AddRange(plan.Folders.Select(folder => new MediaImportItemDto
        {
            ClientItemId = folder.ClientItemId,
            Kind = MediaImportItemKind.Folder,
            RelativePath = Clip(folder.Path, 1000),
            Action = folder.Action,
            FinalName = Clip(folder.FinalName, 255),
            Status = folder.Action is MediaImportAction.Skip or MediaImportAction.Reject ? MediaImportItemStatus.Skipped : MediaImportItemStatus.Pending,
            Detail = Truncate(folder.Reason, 500),
            UpdatedUtc = now,
        }));
        items.AddRange(plan.Files.Select(file => new MediaImportItemDto
        {
            ClientItemId = file.ClientItemId,
            Kind = MediaImportItemKind.File,
            RelativePath = Clip(file.Path, 1000),
            Action = file.Action,
            FinalName = Clip(file.FinalName, 255),
            SizeBytes = file.SizeBytes,
            Status = MediaImportAction.Uploads(file.Action) ? MediaImportItemStatus.Pending : MediaImportItemStatus.Skipped,
            ErrorCode = file.ErrorCode,
            Detail = Truncate(file.Reason, 500),
            UpdatedUtc = now,
        }));

        (MediaImportDto stored, bool created) = await _store.CreateAsync(operation, items, cancellationToken).ConfigureAwait(false);
        if (!created)
        {
            EnsureOwner(user, stored);
            return await BuildStoredPlanAsync(stored, cancellationToken).ConfigureAwait(false);
        }

        _logger.LogInformation(
            "Media Order folder import {OperationKey} started by {UserKey}: {Files} files, {Folders} folders",
            stored.OperationKey,
            user.Key,
            stored.TotalFiles,
            stored.TotalFolders);
        return plan;
    }

    public async Task<IReadOnlyList<MediaImportItemResult>> CreateFoldersAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        EnsureRunning(operation);
        ImportNode? destination = await ResolveDestinationAsync(user, operation.DestinationKey, cancellationToken).ConfigureAwait(false);

        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operationKey, cancellationToken).ConfigureAwait(false);
        Dictionary<string, MediaImportItemDto> folders = rows
            .Where(r => r.Kind == MediaImportItemKind.Folder)
            .ToDictionary(r => r.RelativePath, StringComparer.OrdinalIgnoreCase);

        var results = new List<MediaImportItemResult>();
        await CreateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (MediaImportItemDto folder in folders.Values.OrderBy(f => f.RelativePath.Count(c => c == '/')).ThenBy(f => f.Id))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (folder.Status is MediaImportItemStatus.Created or MediaImportItemStatus.Reused or MediaImportItemStatus.Skipped)
                {
                    results.Add(ToResult(folder));
                    continue;
                }

                MediaImportItemDto? parentRow = ParentFolder(folders, folder.RelativePath);
                if (parentRow is not null && parentRow.MediaKey is null)
                {
                    await FailAsync(folder, MediaImportErrorCode.ParentNotCreated, "The parent folder was not created.", cancellationToken).ConfigureAwait(false);
                    results.Add(ToResult(folder));
                    continue;
                }

                Guid? parentKey = parentRow?.MediaKey ?? destination?.Key;
                Guid? parentTypeKey = parentRow is null
                    ? destination?.TypeKey
                    : (await _tree.GetNodeAsync(parentRow.MediaKey!.Value, cancellationToken).ConfigureAwait(false))?.TypeKey;

                // Merge: the folder existed at planning time (or was created since by someone else).
                ImportNode? existing = (await _tree.GetChildrenAsync(parentKey, cancellationToken).ConfigureAwait(false))
                    .FirstOrDefault(c => c.IsFolder && string.Equals(c.Name, folder.FinalName, StringComparison.OrdinalIgnoreCase));
                if (existing is not null && (folder.Action == MediaImportAction.Reuse || operation.FolderConflict == MediaImportFolderConflict.Merge))
                {
                    folder.MediaKey = existing.Key;
                    folder.Status = MediaImportItemStatus.Reused;
                    folder.ErrorCode = null;
                    await _store.UpdateItemAsync(folder, cancellationToken).ConfigureAwait(false);
                    results.Add(ToResult(folder));
                    continue;
                }

                ImportMediaType? folderType = await _tree.GetFolderTypeAsync(parentTypeKey, cancellationToken).ConfigureAwait(false);
                if (folderType is null)
                {
                    await FailAsync(folder, MediaImportErrorCode.TypeNotAllowedHere, "Folders are not allowed here.", cancellationToken).ConfigureAwait(false);
                    results.Add(ToResult(folder));
                    continue;
                }

                Guid key = DeterministicKey(operationKey, folder.ClientItemId);
                Attempt<MediaCreateResult, ContentEditingOperationStatus> attempt = await _mediaEditingService
                    .CreateAsync(
                        new MediaCreateModel
                        {
                            Key = key,
                            ContentTypeKey = folderType.Key,
                            ParentKey = parentKey,
                            Variants = [new VariantModel { Name = folder.FinalName }],
                        },
                        user.Key)
                    .ConfigureAwait(false);

                if (attempt.Success && attempt.Result.Content is not null)
                {
                    folder.MediaKey = attempt.Result.Content.Key;
                    folder.Status = MediaImportItemStatus.Created;
                    folder.ErrorCode = null;
                    folder.Detail = null;
                    await _store.UpdateItemAsync(folder, cancellationToken).ConfigureAwait(false);
                }
                else if (attempt.Status == ContentEditingOperationStatus.DuplicateKey)
                {
                    // A previous request created it but its response was lost.
                    folder.MediaKey = key;
                    folder.Status = MediaImportItemStatus.Created;
                    await _store.UpdateItemAsync(folder, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    await FailAsync(folder, MediaImportErrorCode.CreateFailed, FriendlyStatus(attempt.Status), cancellationToken).ConfigureAwait(false);
                }

                results.Add(ToResult(folder));
            }
        }
        finally
        {
            CreateLock.Release();
        }

        return results;
    }

    public async Task<MediaImportItemResult> ImportFileAsync(
        IUser user,
        Guid operationKey,
        string clientItemId,
        Guid temporaryFileId,
        CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        MediaImportItemDto item = await _store.GetItemAsync(operationKey, clientItemId, cancellationToken).ConfigureAwait(false)
            ?? throw new MediaImportException(MediaImportErrorCode.NotFound, "This file is not part of the import.", 404);

        if (item.Kind != MediaImportItemKind.File)
            throw new MediaImportException(MediaImportErrorCode.NotFound, "This item is not a file.", 404);

        // Idempotent: a retried request returns the media created the first time.
        if (item.Status is MediaImportItemStatus.Created or MediaImportItemStatus.Skipped)
            return ToResult(item);

        if (operation.CancelRequested)
            throw new MediaImportException(MediaImportErrorCode.Cancelled, "The import was cancelled.", 409);

        EnsureRunning(operation);
        if (temporaryFileId == Guid.Empty)
            throw new MediaImportException(MediaImportErrorCode.UploadMissing, "The uploaded file was not found.");

        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operationKey, cancellationToken).ConfigureAwait(false);
        Dictionary<string, MediaImportItemDto> folders = rows
            .Where(r => r.Kind == MediaImportItemKind.Folder)
            .ToDictionary(r => r.RelativePath, StringComparer.OrdinalIgnoreCase);

        string folderPath = FolderPathOfFile(item.RelativePath, operation.IncludeRoot);
        MediaImportItemDto? parentRow = folderPath.Length == 0 ? null : folders.GetValueOrDefault(folderPath);
        if (folderPath.Length > 0 && parentRow?.MediaKey is null)
        {
            await FailAsync(item, MediaImportErrorCode.ParentNotCreated, "Its folder was not created.", cancellationToken).ConfigureAwait(false);
            return ToResult(item);
        }

        ImportNode? destination = await ResolveDestinationAsync(user, operation.DestinationKey, cancellationToken).ConfigureAwait(false);
        Guid? parentKey = parentRow?.MediaKey ?? destination?.Key;
        Guid? parentTypeKey = parentRow is null
            ? destination?.TypeKey
            : (await _tree.GetNodeAsync(parentRow.MediaKey!.Value, cancellationToken).ConfigureAwait(false))?.TypeKey;

        string fileName = item.RelativePath[(item.RelativePath.LastIndexOf('/') + 1)..];
        string extension = _uploadPolicy.GetExtension(fileName);
        if (!_uploadPolicy.IsExtensionAllowed(extension))
        {
            await FailAsync(item, MediaImportErrorCode.ExtensionNotAllowed, "This file type is not allowed.", cancellationToken).ConfigureAwait(false);
            return ToResult(item);
        }

        ImportMediaType? type = await _tree.GetFileTypeAsync(parentTypeKey, extension, cancellationToken).ConfigureAwait(false);
        if (type is null)
        {
            await FailAsync(item, MediaImportErrorCode.TypeNotAllowedHere, "This file type is not allowed in its folder.", cancellationToken).ConfigureAwait(false);
            return ToResult(item);
        }

        Guid key = DeterministicKey(operationKey, item.ClientItemId);
        Attempt<MediaCreateResult, ContentEditingOperationStatus>? created = null;
        Exception? createError = null;
        await CreateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            created = await _mediaEditingService
                .CreateAsync(
                    new MediaCreateModel
                    {
                        Key = key,
                        ContentTypeKey = type.Key,
                        ParentKey = parentKey,
                        Variants = [new VariantModel { Name = item.FinalName }],
                        Properties =
                        [
                            new PropertyValueModel
                            {
                                Alias = Constants.Conventions.Media.File,
                                // Same value the Management API hands to the editor: a JsonObject { "temporaryFileId": "…" }
                                // (a JsonElement is rejected by the image cropper / file upload value editors).
                                Value = new JsonObject { ["temporaryFileId"] = temporaryFileId.ToString("D") },
                            },
                        ],
                    },
                    user.Key)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            createError = ex;
        }
        finally
        {
            CreateLock.Release();
        }

        if (createError is not null || created is null)
        {
            _logger.LogWarning(createError, "Media Order folder import {OperationKey}: creating {ClientItemId} failed", operationKey, item.ClientItemId);
            await FailAsync(item, MediaImportErrorCode.CreateFailed, "The media item could not be created.", cancellationToken).ConfigureAwait(false);
            return ToResult(item);
        }

        Attempt<MediaCreateResult, ContentEditingOperationStatus> attempt = created.Value;

        if (attempt.Status == ContentEditingOperationStatus.DuplicateKey)
        {
            item.MediaKey = key;
            item.Status = MediaImportItemStatus.Created;
            item.ErrorCode = null;
            item.Detail = null;
            await _store.UpdateItemAsync(item, cancellationToken).ConfigureAwait(false);
            return ToResult(item);
        }

        if (!attempt.Success || attempt.Result.Content is null)
        {
            bool uploadProblem = attempt.Result?.ValidationResult?.ValidationErrors.Any() == true;
            await FailAsync(
                    item,
                    uploadProblem ? MediaImportErrorCode.UploadMissing : MediaImportErrorCode.CreateFailed,
                    uploadProblem ? "The uploaded file was missing or rejected. Retry the file." : FriendlyStatus(attempt.Status),
                    cancellationToken)
                .ConfigureAwait(false);
            return ToResult(item);
        }

        IMedia media = attempt.Result.Content;
        item.MediaKey = media.Key;
        item.Status = MediaImportItemStatus.Created;
        item.ErrorCode = null;
        item.Detail = item.Action == MediaImportAction.Rename ? "Renamed to avoid a name conflict" : null;
        await _store.UpdateItemAsync(item, cancellationToken).ConfigureAwait(false);

        try
        {
            await _index.IndexMediaAsync(media, operationKey, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The media exists; the background index picks it up later.
            _logger.LogWarning(ex, "Media Order folder import {OperationKey}: indexing {MediaKey} failed", operationKey, media.Key);
        }

        return ToResult(item);
    }

    public async Task<MediaImportStatusResponse> CompleteAsync(
        IUser user,
        Guid operationKey,
        MediaImportCompleteRequest request,
        CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operationKey, cancellationToken).ConfigureAwait(false);
        Dictionary<string, MediaImportItemDto> byId = rows.ToDictionary(r => r.ClientItemId, StringComparer.Ordinal);

        foreach (MediaImportClientFailure failure in request.Failures ?? [])
        {
            if (byId.TryGetValue(failure.ClientItemId, out MediaImportItemDto? row) && row.Status == MediaImportItemStatus.Pending)
            {
                await FailAsync(row, MediaImportErrorCode.UploadFailed, Truncate(failure.Reason, 200) ?? "The upload failed.", cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        if (operation.CancelRequested)
        {
            foreach (MediaImportItemDto pending in rows.Where(r => r.Status == MediaImportItemStatus.Pending))
            {
                pending.Status = MediaImportItemStatus.Skipped;
                pending.ErrorCode = MediaImportErrorCode.Cancelled;
                pending.Detail = "Cancelled before upload";
                await _store.UpdateItemAsync(pending, cancellationToken).ConfigureAwait(false);
            }
        }

        bool anyFailed = rows.Any(r => r.Status == MediaImportItemStatus.Failed);
        bool anyPending = rows.Any(r => r.Status == MediaImportItemStatus.Pending);
        operation.Status = operation.CancelRequested
            ? MediaImportStatus.Cancelled
            : anyFailed || anyPending
                ? MediaImportStatus.CompletedWithErrors
                : MediaImportStatus.Completed;
        operation.CompletedUtc = DateTime.UtcNow;
        await _store.UpdateAsync(operation, cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Media Order folder import {OperationKey} finished: {Status}", operationKey, operation.Status);
        return ToStatus(operation, rows, includeItems: true);
    }

    public async Task<MediaImportStatusResponse> CancelAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        if (operation.Status is MediaImportStatus.Running or MediaImportStatus.Planned)
        {
            operation.CancelRequested = true;
            await _store.UpdateAsync(operation, cancellationToken).ConfigureAwait(false);
        }

        return await CompleteAsync(user, operationKey, new MediaImportCompleteRequest(), cancellationToken).ConfigureAwait(false);
    }

    public async Task<MediaImportStatusResponse> GetStatusAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operationKey, cancellationToken).ConfigureAwait(false);
        return ToStatus(operation, rows, includeItems: true);
    }

    public async Task<string> GetReportCsvAsync(IUser user, Guid operationKey, CancellationToken cancellationToken = default)
    {
        MediaImportDto operation = await GetOwnedAsync(user, operationKey, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operationKey, cancellationToken).ConfigureAwait(false);

        var sb = new StringBuilder();
        sb.AppendLine("Kind,Path,Media name,Action,Status,Error,Detail,Size (bytes),Media key");
        foreach (MediaImportItemDto row in rows)
        {
            sb.Append(MediaMetadataCsvWriter.Escape(row.Kind)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.RelativePath)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.FinalName)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.Action)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.Status)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.ErrorCode)).Append(',')
                .Append(MediaMetadataCsvWriter.Escape(row.Detail)).Append(',')
                .Append(row.Kind == MediaImportItemKind.File ? row.SizeBytes.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty).Append(',')
                .Append(row.MediaKey?.ToString("D") ?? string.Empty)
                .AppendLine();
        }

        sb.AppendLine();
        sb.Append("# Import ").Append(operation.OperationKey.ToString("D"))
            .Append(", status ").Append(operation.Status)
            .Append(", started ").Append(operation.StartedUtc.ToString("u", System.Globalization.CultureInfo.InvariantCulture))
            .AppendLine();
        return sb.ToString();
    }

    public async Task<IReadOnlyList<MediaImportStatusResponse>> GetHistoryAsync(IUser user, int take, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MediaImportDto> operations = await _store.ListRecentAsync(user.Key, take, cancellationToken).ConfigureAwait(false);
        return operations.Select(op => ToStatus(op, [], includeItems: false)).ToList();
    }

    public async Task<MediaImportDefaultDestinationResponse> GetDefaultDestinationAsync(
        IUser user,
        Guid? preferredKey,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        MediaAccessScope scope = _authorization.GetScope(user);
        ImportNode? preferred = preferredKey is { } key
            ? await _tree.GetNodeAsync(key, cancellationToken).ConfigureAwait(false)
            : null;

        // A missing or non-folder preference is reported when the import is planned, not hidden here.
        if (scope.Unrestricted)
            return new MediaImportDefaultDestinationResponse(preferredKey, preferred?.Name, IsFallback: false, CanUseRoot: true);

        if (preferred is { IsFolder: true } && scope.Contains(preferred.Path))
            return new MediaImportDefaultDestinationResponse(preferred.Key, preferred.Name, IsFallback: false, CanUseRoot: false);

        var startFolders = new List<ImportNode>();
        foreach (Guid startKey in _authorization.GetStartNodeKeys(user))
        {
            ImportNode? node = await _tree.GetNodeAsync(startKey, cancellationToken).ConfigureAwait(false);
            if (node is { IsFolder: true } && scope.Contains(node.Path))
                startFolders.Add(node);
        }

        // Ordered by name so the same user always gets the same folder.
        ImportNode folder = startFolders.OrderBy(n => n.Name, StringComparer.OrdinalIgnoreCase).ThenBy(n => n.Key).FirstOrDefault()
            ?? throw new MediaImportException(MediaImportErrorCode.DestinationNotAllowed, "You don't have a media folder to upload to.", 403);
        return new MediaImportDefaultDestinationResponse(folder.Key, folder.Name, IsFallback: true, CanUseRoot: false);
    }

    public const int MaxDestinationSegments = 5;

    public async Task<MediaImportDestinationResponse> ResolveFolderPathAsync(
        IUser user,
        Guid? baseKey,
        IReadOnlyList<string> segments,
        CancellationToken cancellationToken = default)
    {
        EnsureEnabled();
        if (segments.Count == 0 || segments.Count > MaxDestinationSegments)
            throw new MediaImportException(MediaImportErrorCode.InvalidPath, $"Use between 1 and {MaxDestinationSegments} folder names.");

        var names = new List<string>(segments.Count);
        foreach (string segment in segments)
        {
            string[]? parts = MediaImportPathRules.TrySplit(segment, out string? reason);
            if (parts is not { Length: 1 } || MediaImportPathRules.IsSystemOrHidden(parts[0]))
                throw new MediaImportException(MediaImportErrorCode.InvalidPath, reason ?? $"\"{segment}\" is not a valid folder name.");
            names.Add(parts[0]);
        }

        ImportNode? parent = await ResolveDestinationAsync(user, baseKey, cancellationToken).ConfigureAwait(false);

        await CreateLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            foreach (string name in names)
            {
                ImportNode? existing = (await _tree.GetChildrenAsync(parent?.Key, cancellationToken).ConfigureAwait(false))
                    .FirstOrDefault(c => c.IsFolder && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
                if (existing is not null)
                {
                    parent = existing;
                    continue;
                }

                ImportMediaType folderType = await _tree.GetFolderTypeAsync(parent?.TypeKey, cancellationToken).ConfigureAwait(false)
                    ?? throw new MediaImportException(MediaImportErrorCode.TypeNotAllowedHere, "Folders are not allowed in the upload folder.");
                Attempt<MediaCreateResult, ContentEditingOperationStatus> attempt = await _mediaEditingService
                    .CreateAsync(
                        new MediaCreateModel
                        {
                            ContentTypeKey = folderType.Key,
                            ParentKey = parent?.Key,
                            Variants = [new VariantModel { Name = name }],
                        },
                        user.Key)
                    .ConfigureAwait(false);
                if (!attempt.Success || attempt.Result.Content is null)
                    throw new MediaImportException(MediaImportErrorCode.CreateFailed, FriendlyStatus(attempt.Status));

                IMedia folder = attempt.Result.Content;
                parent = new ImportNode(folder.Key, folder.Name ?? name, folder.Path, folderType.Key, IsFolder: true);
            }
        }
        finally
        {
            CreateLock.Release();
        }

        return new MediaImportDestinationResponse(parent!.Key, parent.Name);
    }

    private async Task<MediaImportPlan> BuildStoredPlanAsync(MediaImportDto operation, CancellationToken cancellationToken)
    {
        IReadOnlyList<MediaImportItemDto> rows = await _store.ListItemsAsync(operation.OperationKey, cancellationToken).ConfigureAwait(false);
        List<MediaImportPlanFolder> folders = rows
            .Where(r => r.Kind == MediaImportItemKind.Folder)
            .Select(r => new MediaImportPlanFolder
            {
                ClientItemId = r.ClientItemId,
                Path = r.RelativePath,
                Name = r.RelativePath[(r.RelativePath.LastIndexOf('/') + 1)..],
                FinalName = r.FinalName,
                Action = r.Action,
                Depth = r.RelativePath.Count(c => c == '/'),
                Reason = r.Detail,
            })
            .ToList();
        List<MediaImportPlanFile> files = rows
            .Where(r => r.Kind == MediaImportItemKind.File)
            .Select(r => new MediaImportPlanFile
            {
                ClientItemId = r.ClientItemId,
                Path = r.RelativePath,
                Name = r.FinalName,
                FinalName = r.FinalName,
                Action = r.Action,
                SizeBytes = r.SizeBytes,
                ErrorCode = r.ErrorCode,
                Reason = r.Detail,
            })
            .ToList();

        return new MediaImportPlan
        {
            OperationKey = operation.OperationKey,
            RootName = operation.SourceRootName,
            Folders = folders,
            Files = files,
            Summary = MediaImportPlanner.Summarise(folders, files),
        };
    }

    private MediaOrderOptions EnsureEnabled()
    {
        MediaOrderOptions options = _options.CurrentValue;
        if (!options.FolderImportEnabled)
            throw new MediaImportException(MediaImportErrorCode.FeatureDisabled, "Folder import is turned off for this site.", 403);
        return options;
    }

    private async Task<ImportNode?> ResolveDestinationAsync(IUser user, Guid? destinationKey, CancellationToken cancellationToken)
    {
        MediaAccessScope scope = _authorization.GetScope(user);
        if (destinationKey is null)
        {
            if (!scope.Unrestricted)
            {
                throw new MediaImportException(
                    MediaImportErrorCode.DestinationNotAllowed,
                    "You can't add media to the Media root. Choose one of your folders.",
                    403);
            }

            return null;
        }

        ImportNode? destination = await _tree.GetNodeAsync(destinationKey.Value, cancellationToken).ConfigureAwait(false);
        if (destination is null)
            throw new MediaImportException(MediaImportErrorCode.DestinationNotFound, "The destination folder no longer exists.", 404);

        if (!scope.Contains(destination.Path))
            throw new MediaImportException(MediaImportErrorCode.DestinationNotAllowed, "You don't have access to that folder.", 403);

        if (!destination.IsFolder)
            throw new MediaImportException(MediaImportErrorCode.DestinationNotAllowed, "Choose a folder as the destination.");

        return destination;
    }

    private async Task<MediaImportDto> GetOwnedAsync(IUser user, Guid operationKey, CancellationToken cancellationToken)
    {
        MediaImportDto operation = await _store.GetAsync(operationKey, cancellationToken).ConfigureAwait(false)
            ?? throw new MediaImportException(MediaImportErrorCode.NotFound, "This import was not found.", 404);
        EnsureOwner(user, operation);
        return operation;
    }

    private static void EnsureOwner(IUser user, MediaImportDto operation)
    {
        if (operation.InitiatedBy != user.Key)
            throw new MediaImportException(MediaImportErrorCode.NotFound, "This import was not found.", 404);
    }

    private static void EnsureRunning(MediaImportDto operation)
    {
        if (operation.CancelRequested || operation.Status == MediaImportStatus.Cancelled)
            throw new MediaImportException(MediaImportErrorCode.Cancelled, "The import was cancelled.", 409);
    }

    private async Task FailAsync(MediaImportItemDto item, string code, string detail, CancellationToken cancellationToken)
    {
        item.Status = MediaImportItemStatus.Failed;
        item.ErrorCode = code;
        item.Detail = Truncate(detail, 500);
        await _store.UpdateItemAsync(item, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// The folder row a file or folder belongs to. Stored paths are relative to the import root as the planner saw them
    /// (root segment already removed when the root is not included).
    /// </summary>
    private static MediaImportItemDto? ParentFolder(Dictionary<string, MediaImportItemDto> folders, string path)
    {
        int slash = path.LastIndexOf('/');
        return slash <= 0 ? null : folders.GetValueOrDefault(path[..slash]);
    }

    /// <summary>Folder path (as stored for folder rows) that contains a file stored with its original relative path.</summary>
    internal static string FolderPathOfFile(string relativePath, bool includeRoot)
    {
        string[] segments = relativePath.Replace('\\', '/').Split('/').Select(s => s.Trim()).ToArray();
        string[] folderSegments = segments[..^1];
        if (!includeRoot && folderSegments.Length > 0)
            folderSegments = folderSegments[1..];
        return string.Join('/', folderSegments);
    }

    /// <summary>Same operation + item always maps to the same media key, so a lost response cannot cause a duplicate.</summary>
    internal static Guid DeterministicKey(Guid operationKey, string clientItemId)
    {
        byte[] hash = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes($"{operationKey:N}:{clientItemId}"));
        byte[] bytes = hash[..16];
        bytes[7] = (byte)((bytes[7] & 0x0F) | 0x50); // version 5-style
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80); // RFC 4122 variant
        return new Guid(bytes);
    }

    private static string FriendlyStatus(ContentEditingOperationStatus status) => status switch
    {
        ContentEditingOperationStatus.NotAllowed => "This media type is not allowed in that folder.",
        ContentEditingOperationStatus.ParentNotFound => "The folder no longer exists.",
        ContentEditingOperationStatus.ContentTypeNotFound => "The media type no longer exists.",
        ContentEditingOperationStatus.PropertyValidationError => "The file was rejected by validation.",
        ContentEditingOperationStatus.CancelledByNotification => "Another package cancelled the upload.",
        _ => "The media item could not be created.",
    };

    private static MediaImportItemResult ToResult(MediaImportItemDto row) => new()
    {
        ClientItemId = row.ClientItemId,
        Status = row.Status,
        MediaKey = row.MediaKey,
        ErrorCode = row.ErrorCode,
        Detail = row.Detail,
    };

    private static MediaImportStatusResponse ToStatus(MediaImportDto operation, IReadOnlyList<MediaImportItemDto> rows, bool includeItems) => new()
    {
        OperationKey = operation.OperationKey,
        Status = operation.Status,
        RootName = operation.SourceRootName,
        DestinationKey = operation.DestinationKey,
        StartedUtc = operation.StartedUtc,
        CompletedUtc = operation.CompletedUtc,
        TotalFiles = operation.TotalFiles,
        TotalFolders = operation.TotalFolders,
        TotalBytes = operation.TotalBytes,
        Created = rows.Count(r => r.Status == MediaImportItemStatus.Created),
        Reused = rows.Count(r => r.Status == MediaImportItemStatus.Reused),
        Skipped = rows.Count(r => r.Status == MediaImportItemStatus.Skipped),
        Failed = rows.Count(r => r.Status == MediaImportItemStatus.Failed),
        Pending = rows.Count(r => r.Status == MediaImportItemStatus.Pending),
        CancelRequested = operation.CancelRequested,
        Items = includeItems ? rows.Select(ToResult).ToList() : [],
    };

    private static string Clip(string value, int max) => value.Length <= max ? value : value[..max];

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..max];
}
