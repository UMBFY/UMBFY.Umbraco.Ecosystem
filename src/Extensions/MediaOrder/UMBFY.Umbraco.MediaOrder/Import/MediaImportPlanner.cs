using UMBFY.Umbraco.MediaOrder.Models;
using UMBFY.Umbraco.MediaOrder.Services;

namespace UMBFY.Umbraco.MediaOrder.Import;

/// <summary>Limits applied to one import.</summary>
public sealed record MediaImportLimits(int MaxFiles, int MaxFolders, int MaxDepth, long LargeFileThresholdBytes);

/// <summary>
/// Turns the browser's list of files into a plan: the folders to create or reuse, each file's media type and final
/// name, and everything that will be skipped or rejected (with a reason). Conflicts are decided here, against the
/// media tree as it is at planning time; existing media is never overwritten.
/// </summary>
public sealed class MediaImportPlanner
{
    private readonly IMediaImportTreeReader _tree;
    private readonly IMediaUploadPolicy _uploadPolicy;

    public MediaImportPlanner(IMediaImportTreeReader tree, IMediaUploadPolicy uploadPolicy)
    {
        _tree = tree;
        _uploadPolicy = uploadPolicy;
    }

    private sealed class FolderState
    {
        public required string Id { get; init; }
        public required string Path { get; init; }
        public required string Name { get; init; }
        public required int Depth { get; init; }
        public FolderState? Parent { get; init; }
        public string FinalName { get; set; } = string.Empty;
        public string Action { get; set; } = MediaImportAction.Create;
        public string? Reason { get; set; }
        public Guid? ExistingKey { get; set; }
        public Guid? TypeKey { get; set; }
    }

    /// <summary>Names under one parent: what exists already plus what this plan adds.</summary>
    private sealed class Siblings
    {
        public HashSet<string> Taken { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> Existing { get; } = new(StringComparer.OrdinalIgnoreCase);
        public HashSet<string> FolderNames { get; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, ImportNode> ExistingFolders { get; } = new(StringComparer.OrdinalIgnoreCase);
    }

    public async Task<MediaImportPlan> PlanAsync(
        MediaImportPlanRequest request,
        ImportNode? destination,
        MediaImportLimits limits,
        CancellationToken cancellationToken)
    {
        if (!MediaImportFolderConflict.All.Contains(request.FolderConflict) ||
            !MediaImportFileConflict.All.Contains(request.FileConflict))
        {
            throw new MediaImportException(MediaImportErrorCode.InvalidOptions, "Choose a valid conflict option.");
        }

        if (request.Files.Count == 0)
            throw new MediaImportException(MediaImportErrorCode.InvalidPath, "The selected folder contains no files.");

        if (request.Files.Count > limits.MaxFiles)
        {
            throw new MediaImportException(
                MediaImportErrorCode.TooManyFiles,
                $"This folder has {request.Files.Count:N0} files. One import can contain up to {limits.MaxFiles:N0}; import sub-folders separately.");
        }

        var warnings = new List<string>();
        var files = new List<MediaImportPlanFile>();
        var folders = new Dictionary<string, FolderState>(StringComparer.OrdinalIgnoreCase);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenIds = new HashSet<string>(StringComparer.Ordinal);
        var parsed = new List<(MediaImportPlanFileRequest Request, string[] Folders, string FileName)>();
        int hidden = 0;
        string? rootName = null;

        foreach (MediaImportPlanFileRequest file in request.Files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string[]? segments = MediaImportPathRules.TrySplit(file.RelativePath, out string? reason);
            string displayPath = file.RelativePath ?? string.Empty;

            if (string.IsNullOrWhiteSpace(file.ClientItemId) || file.ClientItemId.Length > 64 || !seenIds.Add(file.ClientItemId))
                throw new MediaImportException(MediaImportErrorCode.InvalidPath, "Each file needs a unique id.");

            if (segments is null)
            {
                files.Add(Rejected(file, displayPath, MediaImportErrorCode.InvalidPath, reason!));
                continue;
            }

            rootName ??= segments.Length > 1 ? segments[0] : null;
            string fileName = segments[^1];
            string[] folderSegments = segments[..^1];
            if (!request.IncludeRoot && folderSegments.Length > 0)
                folderSegments = folderSegments[1..];

            if (MediaImportPathRules.IsSystemOrHidden(fileName) || folderSegments.Any(MediaImportPathRules.IsSystemOrHidden))
            {
                hidden++;
                files.Add(new MediaImportPlanFile
                {
                    ClientItemId = file.ClientItemId,
                    Path = displayPath,
                    Name = fileName,
                    FinalName = fileName,
                    Action = MediaImportAction.Skip,
                    SizeBytes = file.SizeBytes,
                    ErrorCode = MediaImportErrorCode.SystemFile,
                    Reason = "System or hidden file",
                });
                continue;
            }

            if (folderSegments.Length > limits.MaxDepth)
            {
                files.Add(Rejected(
                    file,
                    displayPath,
                    MediaImportErrorCode.TooDeep,
                    $"More than {limits.MaxDepth} folder levels deep."));
                continue;
            }

            if (!seenPaths.Add(string.Join('/', segments)))
            {
                files.Add(Rejected(file, displayPath, MediaImportErrorCode.DuplicatePath, "The same file was selected twice."));
                continue;
            }

            FolderState? parent = null;
            for (int i = 0; i < folderSegments.Length; i++)
            {
                string[] prefix = folderSegments[..(i + 1)];
                string path = string.Join('/', prefix);
                if (!folders.TryGetValue(path, out FolderState? folder))
                {
                    folder = new FolderState
                    {
                        Id = MediaImportPathRules.FolderId(prefix),
                        Path = path,
                        Name = prefix[^1],
                        Depth = i,
                        Parent = parent,
                    };
                    folders[path] = folder;
                }

                parent = folder;
            }

            parsed.Add((file, folderSegments, fileName));
        }

        if (folders.Count > limits.MaxFolders)
        {
            throw new MediaImportException(
                MediaImportErrorCode.TooManyFolders,
                $"This folder has {folders.Count:N0} sub-folders. One import can create up to {limits.MaxFolders:N0}.");
        }

        if (hidden > 0)
            warnings.Add($"{hidden} system or hidden file(s) (such as .DS_Store or Thumbs.db) will be skipped.");

        // Folders, parents first.
        var siblingCache = new Dictionary<string, Siblings>(StringComparer.Ordinal);
        foreach (FolderState folder in folders.Values.OrderBy(f => f.Depth).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            FolderState? parent = folder.Parent;
            if (parent is not null && parent.Action is MediaImportAction.Skip or MediaImportAction.Reject)
            {
                folder.Action = parent.Action;
                folder.FinalName = folder.Name;
                folder.Reason = parent.Action == MediaImportAction.Skip ? "Parent folder skipped" : "Parent folder cannot be created";
                continue;
            }

            Guid? parentTypeKey = parent is null ? destination?.TypeKey : parent.TypeKey;
            Siblings siblings = await GetSiblingsAsync(siblingCache, parent, destination, cancellationToken).ConfigureAwait(false);

            if (siblings.ExistingFolders.TryGetValue(folder.Name, out ImportNode? existing))
            {
                switch (request.FolderConflict)
                {
                    case MediaImportFolderConflict.Merge:
                        folder.Action = MediaImportAction.Reuse;
                        folder.FinalName = existing.Name;
                        folder.ExistingKey = existing.Key;
                        folder.TypeKey = existing.TypeKey;
                        continue;
                    case MediaImportFolderConflict.Skip:
                        folder.Action = MediaImportAction.Skip;
                        folder.FinalName = folder.Name;
                        folder.Reason = "A folder with this name already exists";
                        continue;
                }
            }

            ImportMediaType? folderType = await _tree.GetFolderTypeAsync(parentTypeKey, cancellationToken).ConfigureAwait(false);
            if (folderType is null)
            {
                folder.Action = MediaImportAction.Reject;
                folder.FinalName = folder.Name;
                folder.Reason = "Folders are not allowed here";
                continue;
            }

            folder.TypeKey = folderType.Key;
            folder.FinalName = MediaImportPathRules.UniqueName(folder.Name, siblings.FolderNames);
            folder.Action = folder.FinalName == folder.Name ? MediaImportAction.Create : MediaImportAction.Rename;
            if (folder.Action == MediaImportAction.Rename)
                folder.Reason = "Renamed: a folder with this name already exists";
            siblings.FolderNames.Add(folder.FinalName);
            siblings.Taken.Add(folder.FinalName);
        }

        // Files.
        foreach ((MediaImportPlanFileRequest file, string[] folderSegments, string fileName) in parsed)
        {
            cancellationToken.ThrowIfCancellationRequested();
            FolderState? parent = folderSegments.Length == 0 ? null : folders[string.Join('/', folderSegments)];
            string displayPath = file.RelativePath;
            string name = MediaImportPathRules.MediaNameForFile(fileName);

            if (parent is not null && parent.Action is MediaImportAction.Skip or MediaImportAction.Reject)
            {
                files.Add(new MediaImportPlanFile
                {
                    ClientItemId = file.ClientItemId,
                    Path = displayPath,
                    ParentClientItemId = parent.Id,
                    Name = name,
                    FinalName = name,
                    Action = parent.Action,
                    SizeBytes = file.SizeBytes,
                    Reason = parent.Action == MediaImportAction.Skip ? "Folder skipped" : "Folder cannot be created",
                });
                continue;
            }

            string extension = _uploadPolicy.GetExtension(fileName);
            if (!_uploadPolicy.IsExtensionAllowed(extension))
            {
                files.Add(Rejected(
                    file,
                    displayPath,
                    MediaImportErrorCode.ExtensionNotAllowed,
                    string.IsNullOrEmpty(extension)
                        ? "Files without an extension cannot be uploaded."
                        : $".{extension} files are not allowed by this site's upload settings.",
                    parent?.Id,
                    name));
                continue;
            }

            Guid? parentTypeKey = parent is null ? destination?.TypeKey : parent.TypeKey;
            ImportMediaType? type = await _tree.GetFileTypeAsync(parentTypeKey, extension, cancellationToken).ConfigureAwait(false);
            if (type is null)
            {
                files.Add(Rejected(
                    file,
                    displayPath,
                    MediaImportErrorCode.TypeNotAllowedHere,
                    $"No media type for .{extension} files is allowed in this folder.",
                    parent?.Id,
                    name));
                continue;
            }

            Siblings siblings = await GetSiblingsAsync(siblingCache, parent, destination, cancellationToken).ConfigureAwait(false);
            string finalName = name;
            string action = MediaImportAction.Create;
            string? reason = null;

            if (siblings.Taken.Contains(name))
            {
                bool clashesWithExisting = siblings.Existing.Contains(name);
                if (clashesWithExisting && request.FileConflict == MediaImportFileConflict.Skip)
                {
                    action = MediaImportAction.Skip;
                    reason = "An item with this name already exists";
                }
                else if (request.FileConflict == MediaImportFileConflict.KeepBoth)
                {
                    action = MediaImportAction.KeepBoth;
                    reason = clashesWithExisting ? "Kept next to the existing item" : "Another file has the same name";
                }
                else
                {
                    finalName = MediaImportPathRules.UniqueName(name, siblings.Taken);
                    action = MediaImportAction.Rename;
                    reason = clashesWithExisting ? "Renamed: the name already exists" : "Renamed: another file has the same name";
                }
            }

            if (MediaImportAction.Uploads(action))
                siblings.Taken.Add(finalName);

            files.Add(new MediaImportPlanFile
            {
                ClientItemId = file.ClientItemId,
                Path = displayPath,
                ParentClientItemId = parent?.Id,
                Name = name,
                FinalName = finalName,
                Action = action,
                MediaTypeAlias = type.Alias,
                MediaTypeName = type.Name,
                MediaTypeKey = type.Key,
                SizeBytes = file.SizeBytes,
                Reason = reason,
            });
        }

        int large = files.Count(f => MediaImportAction.Uploads(f.Action) && limits.LargeFileThresholdBytes > 0 && f.SizeBytes > limits.LargeFileThresholdBytes);
        if (large > 0)
            warnings.Add($"{large} file(s) are larger than the large-file threshold and may take a while to upload.");

        List<MediaImportPlanFolder> folderPlan = folders.Values
            .OrderBy(f => f.Depth)
            .ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase)
            .Select(f => new MediaImportPlanFolder
            {
                ClientItemId = f.Id,
                Path = f.Path,
                ParentClientItemId = f.Parent?.Id,
                Name = f.Name,
                FinalName = f.FinalName,
                Action = f.Action,
                Depth = f.Depth,
                Reason = f.Reason,
            })
            .ToList();

        return new MediaImportPlan
        {
            OperationKey = request.OperationKey,
            DestinationName = destination?.Name,
            RootName = rootName,
            Folders = folderPlan,
            Files = files,
            Warnings = warnings,
            Summary = Summarise(folderPlan, files),
        };
    }

    public static MediaImportPlanSummary Summarise(
        IReadOnlyCollection<MediaImportPlanFolder> folders,
        IReadOnlyCollection<MediaImportPlanFile> files) => new()
    {
        FoldersToCreate = folders.Count(f => f.Action is MediaImportAction.Create or MediaImportAction.Rename),
        FoldersReused = folders.Count(f => f.Action == MediaImportAction.Reuse),
        FoldersSkipped = folders.Count(f => f.Action is MediaImportAction.Skip or MediaImportAction.Reject),
        FilesToUpload = files.Count(f => MediaImportAction.Uploads(f.Action)),
        FilesRenamed = files.Count(f => f.Action == MediaImportAction.Rename),
        FilesSkipped = files.Count(f => f.Action == MediaImportAction.Skip),
        FilesRejected = files.Count(f => f.Action == MediaImportAction.Reject),
        BytesToUpload = files.Where(f => MediaImportAction.Uploads(f.Action)).Sum(f => f.SizeBytes),
    };

    private async Task<Siblings> GetSiblingsAsync(
        Dictionary<string, Siblings> cache,
        FolderState? parent,
        ImportNode? destination,
        CancellationToken cancellationToken)
    {
        string cacheKey = parent?.Id ?? "<destination>";
        if (cache.TryGetValue(cacheKey, out Siblings? siblings))
            return siblings;

        siblings = new Siblings();
        Guid? existingParent = parent is null ? destination?.Key : parent.ExistingKey;
        bool parentExists = parent is null || parent.ExistingKey.HasValue;
        if (parentExists)
        {
            foreach (ImportNode child in await _tree.GetChildrenAsync(existingParent, cancellationToken).ConfigureAwait(false))
            {
                siblings.Taken.Add(child.Name);
                siblings.Existing.Add(child.Name);
                if (child.IsFolder)
                {
                    siblings.FolderNames.Add(child.Name);
                    siblings.ExistingFolders.TryAdd(child.Name, child);
                }
            }
        }

        cache[cacheKey] = siblings;
        return siblings;
    }

    private static MediaImportPlanFile Rejected(
        MediaImportPlanFileRequest file,
        string path,
        string code,
        string reason,
        string? parentId = null,
        string? name = null) => new()
    {
        ClientItemId = file.ClientItemId,
        Path = path,
        ParentClientItemId = parentId,
        Name = name ?? path,
        FinalName = name ?? path,
        Action = MediaImportAction.Reject,
        SizeBytes = file.SizeBytes,
        ErrorCode = code,
        Reason = reason,
    };
}
