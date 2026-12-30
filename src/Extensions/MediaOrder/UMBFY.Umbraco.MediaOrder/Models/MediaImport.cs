namespace UMBFY.Umbraco.MediaOrder.Models;

/// <summary>Folder conflict policy: what happens when a folder with the same name already exists.</summary>
public static class MediaImportFolderConflict
{
    /// <summary>Use the existing folder and add the imported items to it.</summary>
    public const string Merge = "merge";

    /// <summary>Create a new folder with a unique name, e.g. "Photos (1)".</summary>
    public const string Rename = "rename";

    /// <summary>Skip the folder and everything inside it.</summary>
    public const string Skip = "skip";

    public static readonly string[] All = [Merge, Rename, Skip];
}

/// <summary>File conflict policy. Existing media is never overwritten by an import.</summary>
public static class MediaImportFileConflict
{
    /// <summary>Do not upload a file whose name already exists in the target folder.</summary>
    public const string Skip = "skip";

    /// <summary>Upload it under a unique name, e.g. "logo (1)".</summary>
    public const string Rename = "rename";

    /// <summary>Upload it with the same name next to the existing item.</summary>
    public const string KeepBoth = "keepBoth";

    public static readonly string[] All = [Skip, Rename, KeepBoth];
}

public static class MediaImportAction
{
    public const string Create = "create";
    public const string Reuse = "reuse";
    public const string Rename = "rename";
    public const string KeepBoth = "keepBoth";
    public const string Skip = "skip";
    public const string Reject = "reject";

    public static bool Uploads(string action) => action is Create or Rename or KeepBoth;
}

public static class MediaImportErrorCode
{
    public const string FeatureDisabled = "FeatureDisabled";
    public const string TooManyFiles = "TooManyFiles";
    public const string TooManyFolders = "TooManyFolders";
    public const string TooDeep = "TooDeep";
    public const string InvalidPath = "InvalidPath";
    public const string DuplicatePath = "DuplicatePath";
    public const string SystemFile = "SystemFile";
    public const string ExtensionNotAllowed = "ExtensionNotAllowed";
    public const string TypeNotAllowedHere = "TypeNotAllowedHere";
    public const string DestinationNotFound = "DestinationNotFound";
    public const string DestinationNotAllowed = "DestinationNotAllowed";
    public const string ParentNotCreated = "ParentNotCreated";
    public const string UploadMissing = "UploadMissing";
    public const string UploadFailed = "UploadFailed";
    public const string CreateFailed = "CreateFailed";
    public const string Cancelled = "Cancelled";
    public const string NotFound = "NotFound";
    public const string InvalidOptions = "InvalidOptions";
}

public sealed class MediaImportPlanRequest
{
    /// <summary>Client-generated id for this import; the same id makes start idempotent.</summary>
    public Guid OperationKey { get; init; }

    /// <summary>Folder to import into; null = Media root.</summary>
    public Guid? DestinationKey { get; init; }

    /// <summary>True: create the selected folder itself; false: import only its contents.</summary>
    public bool IncludeRoot { get; init; } = true;

    public string FolderConflict { get; init; } = MediaImportFolderConflict.Merge;

    public string FileConflict { get; init; } = MediaImportFileConflict.Rename;

    /// <summary>Files only, with paths relative to the selection, including the selected folder's name.</summary>
    public IReadOnlyList<MediaImportPlanFileRequest> Files { get; init; } = [];
}

public sealed class MediaImportPlanFileRequest
{
    public string ClientItemId { get; init; } = string.Empty;

    public string RelativePath { get; init; } = string.Empty;

    public long SizeBytes { get; init; }

    /// <summary>
    /// Optional SHA-256 (lower-case hex) computed in the browser. Used only to tell the editor that identical content
    /// already exists; it never blocks an upload and is not trusted for anything else.
    /// </summary>
    public string? ContentHash { get; init; }
}

public sealed class MediaImportPlan
{
    public required Guid OperationKey { get; init; }

    public string? DestinationName { get; init; }

    public string? RootName { get; init; }

    public IReadOnlyList<MediaImportPlanFolder> Folders { get; init; } = [];

    public IReadOnlyList<MediaImportPlanFile> Files { get; init; } = [];

    public required MediaImportPlanSummary Summary { get; init; }

    public IReadOnlyList<string> Warnings { get; set; } = [];
}

public sealed class MediaImportPlanFolder
{
    public required string ClientItemId { get; init; }

    public required string Path { get; init; }

    public string? ParentClientItemId { get; init; }

    public required string Name { get; init; }

    public required string FinalName { get; init; }

    public required string Action { get; init; }

    public int Depth { get; init; }

    public string? Reason { get; init; }
}

public sealed class MediaImportPlanFile
{
    public required string ClientItemId { get; init; }

    public required string Path { get; init; }

    public string? ParentClientItemId { get; init; }

    public required string Name { get; init; }

    public required string FinalName { get; init; }

    public required string Action { get; init; }

    public string? MediaTypeAlias { get; init; }

    public string? MediaTypeName { get; init; }

    /// <summary>Key of the media type the file becomes (lets a property check its accepted types before upload).</summary>
    public Guid? MediaTypeKey { get; init; }

    public long SizeBytes { get; init; }

    public string? ErrorCode { get; init; }

    public string? Reason { get; init; }

    /// <summary>Indexed media the user can access with identical content (0 when unknown).</summary>
    public int ExistingCopies { get; set; }
}

public sealed class MediaImportPlanSummary
{
    public int FoldersToCreate { get; init; }

    public int FoldersReused { get; init; }

    public int FoldersSkipped { get; init; }

    public int FilesToUpload { get; init; }

    public int FilesRenamed { get; init; }

    public int FilesSkipped { get; init; }

    public int FilesRejected { get; init; }

    public long BytesToUpload { get; init; }

    /// <summary>Files to upload whose identical content is already in the library.</summary>
    public int FilesAlreadyInLibrary { get; set; }

    /// <summary>Files to upload that are identical to another file in the same selection.</summary>
    public int DuplicatesInSelection { get; set; }
}

public sealed class MediaImportFileRequest
{
    /// <summary>Key of the temporary file the backoffice uploaded through Umbraco's temporary-file API.</summary>
    public Guid TemporaryFileId { get; init; }
}

public sealed class MediaImportCompleteRequest
{
    /// <summary>Files whose upload failed in the browser before reaching the server.</summary>
    public IReadOnlyList<MediaImportClientFailure> Failures { get; init; } = [];
}

public sealed class MediaImportClientFailure
{
    public string ClientItemId { get; init; } = string.Empty;

    public string? Reason { get; init; }
}

public sealed class MediaImportItemResult
{
    public required string ClientItemId { get; init; }

    public required string Status { get; init; }

    public Guid? MediaKey { get; init; }

    public string? ErrorCode { get; init; }

    public string? Detail { get; init; }
}

public sealed class MediaImportStatusResponse
{
    public required Guid OperationKey { get; init; }

    public required string Status { get; init; }

    public string? RootName { get; init; }

    public Guid? DestinationKey { get; init; }

    public DateTime StartedUtc { get; init; }

    public DateTime? CompletedUtc { get; init; }

    public int TotalFiles { get; init; }

    public int TotalFolders { get; init; }

    public long TotalBytes { get; init; }

    public int Created { get; init; }

    public int Reused { get; init; }

    public int Skipped { get; init; }

    public int Failed { get; init; }

    public int Pending { get; init; }

    public bool CancelRequested { get; init; }

    public IReadOnlyList<MediaImportItemResult> Items { get; init; } = [];
}

/// <summary>Thrown for a request the import cannot accept; mapped to 400/403/404/409 with a friendly message.</summary>
public sealed class MediaImportException(string code, string message, int statusCode = 400) : Exception(message)
{
    public string Code { get; } = code;

    public int StatusCode { get; } = statusCode;
}

/// <summary>Folder chain to resolve (or create) below a base folder, e.g. ["Products", "{content key}"].</summary>
public sealed class MediaImportDestinationRequest
{
    /// <summary>Base folder; null = Media root.</summary>
    public Guid? BaseKey { get; init; }

    public IReadOnlyList<string> Segments { get; init; } = [];
}

public sealed record MediaImportDestinationResponse(Guid Key, string Name);

/// <summary>Where an upload goes for the current user when nothing else was chosen.</summary>
/// <param name="Key">The folder, or null for the Media root (only when <paramref name="CanUseRoot"/>).</param>
/// <param name="Name">The folder's name, or null for the Media root.</param>
/// <param name="IsFallback">True when the preferred folder is not open to this user and one of theirs is used instead.</param>
/// <param name="CanUseRoot">True when the user may upload to the Media root.</param>
public sealed record MediaImportDefaultDestinationResponse(Guid? Key, string? Name, bool IsFallback, bool CanUseRoot);
