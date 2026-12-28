using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

/// <summary>
/// One Smart Folder Import run. Stores counts and choices only — never file contents or server storage paths.
/// </summary>
[TableName(MediaOrderPersistenceConstants.ImportTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaImportDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderImport")]
    public int Id { get; set; }

    [Column("operationKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderImport_operationKey", ForColumns = "operationKey")]
    public Guid OperationKey { get; set; }

    [Column("initiatedBy")]
    public Guid InitiatedBy { get; set; }

    [Column("destinationKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderImport_destinationKey", ForColumns = "destinationKey")]
    public Guid? DestinationKey { get; set; }

    [Column("sourceRootName")]
    [Length(255)]
    public string SourceRootName { get; set; } = string.Empty;

    [Column("includeRoot")]
    public bool IncludeRoot { get; set; }

    [Column("folderConflict")]
    [Length(32)]
    public string FolderConflict { get; set; } = string.Empty;

    [Column("fileConflict")]
    [Length(32)]
    public string FileConflict { get; set; } = string.Empty;

    [Column("status")]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderImport_status", ForColumns = "status")]
    public string Status { get; set; } = MediaImportStatus.Planned;

    [Column("totalFiles")]
    public int TotalFiles { get; set; }

    [Column("totalFolders")]
    public int TotalFolders { get; set; }

    [Column("totalBytes")]
    public long TotalBytes { get; set; }

    [Column("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("cancelRequested")]
    public bool CancelRequested { get; set; }
}

/// <summary>
/// One folder or file of an import. <c>(operationKey, clientItemId)</c> is unique, so a retried or double-submitted
/// request finds the existing row instead of creating a second media item.
/// </summary>
[TableName(MediaOrderPersistenceConstants.ImportItemTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaImportItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderImportItem")]
    public int Id { get; set; }

    [Column("operationKey")]
    [Index(
        IndexTypes.UniqueNonClustered,
        Name = "IX_umbfyMediaOrderImportItem_operation_client",
        ForColumns = "operationKey,clientItemId")]
    public Guid OperationKey { get; set; }

    [Column("clientItemId")]
    [Length(64)]
    public string ClientItemId { get; set; } = string.Empty;

    [Column("kind")]
    [Length(16)]
    public string Kind { get; set; } = MediaImportItemKind.File;

    /// <summary>Path relative to the selected local folder (user-supplied names, never a server path).</summary>
    [Column("relativePath")]
    [Length(1000)]
    public string RelativePath { get; set; } = string.Empty;

    /// <summary>Planned action: create, reuse, rename, skip (folders) or create, rename, keepBoth, skip, reject (files).</summary>
    [Column("action")]
    [Length(32)]
    public string Action { get; set; } = string.Empty;

    /// <summary>Media name the item is created with (may differ from the source name after conflict handling).</summary>
    [Column("finalName")]
    [Length(255)]
    public string FinalName { get; set; } = string.Empty;

    [Column("mediaKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? MediaKey { get; set; }

    [Column("sizeBytes")]
    public long SizeBytes { get; set; }

    [Column("status")]
    [Length(32)]
    public string Status { get; set; } = MediaImportItemStatus.Pending;

    [Column("errorCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? ErrorCode { get; set; }

    [Column("detail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(500)]
    public string? Detail { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}

public static class MediaImportStatus
{
    public const string Planned = "Planned";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string CompletedWithErrors = "CompletedWithErrors";
    public const string Cancelled = "Cancelled";
}

public static class MediaImportItemKind
{
    public const string Folder = "Folder";
    public const string File = "File";
}

public static class MediaImportItemStatus
{
    public const string Pending = "Pending";
    public const string Created = "Created";
    public const string Reused = "Reused";
    public const string Skipped = "Skipped";
    public const string Failed = "Failed";
}
