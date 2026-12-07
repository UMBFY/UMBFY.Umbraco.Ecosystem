using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.MetadataTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaMetadataIndexDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderMetadata")]
    public int Id { get; set; }

    [Column("mediaKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderMetadata_mediaKey", ForColumns = "mediaKey")]
    public Guid MediaKey { get; set; }

    [Column("parentKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_parentKey", ForColumns = "parentKey")]
    public Guid? ParentKey { get; set; }

    [Column("mediaName")]
    [Length(255)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_mediaName", ForColumns = "mediaName")]
    public string MediaName { get; set; } = string.Empty;

    [Column("mediaTypeAlias")]
    [Length(100)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_mediaTypeAlias", ForColumns = "mediaTypeAlias")]
    public string MediaTypeAlias { get; set; } = string.Empty;

    [Column("extension")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(32)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_extension", ForColumns = "extension")]
    public string? Extension { get; set; }

    [Column("mimeType")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? MimeType { get; set; }

    [Column("fileSizeBytes")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_fileSizeBytes", ForColumns = "fileSizeBytes")]
    public long? FileSizeBytes { get; set; }

    [Column("width")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? Width { get; set; }

    [Column("height")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? Height { get; set; }

    [Column("createDateUtc")]
    public DateTime CreateDateUtc { get; set; }

    [Column("updateDateUtc")]
    public DateTime UpdateDateUtc { get; set; }

    [Column("fileFingerprint")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? FileFingerprint { get; set; }

    [Column("hashAlgorithm")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(32)]
    public string? HashAlgorithm { get; set; }

    [Column("contentHash")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_contentHash", ForColumns = "contentHash")]
    public string? ContentHash { get; set; }

    [Column("indexStatus")]
    [Length(32)]
    public string IndexStatus { get; set; } = MediaIndexStatus.Pending;

    [Column("errorCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? ErrorCode { get; set; }

    [Column("lastIndexedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? LastIndexedUtc { get; set; }

    [Column("sortOrder")]
    public int SortOrder { get; set; }

    /// <summary>
    /// Umbraco node path (<c>-1,1050,1060</c>). Scopes queries to the user's media start nodes, finds descendants by
    /// prefix and recognises the recycle bin (<c>-1,-21,…</c>). Null on rows indexed before 2.0.0-final until the
    /// background rebuild has visited them.
    /// </summary>
    [Column("path")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(MediaOrderPersistenceConstants.PathLength)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyMediaOrderMetadata_path", ForColumns = "path")]
    public string? Path { get; set; }

    /// <summary>True for folders (media types without a file property); excluded from file counts and results.</summary>
    [Column("isFolder")]
    [Constraint(Default = "0")]
    public bool IsFolder { get; set; }

    /// <summary>Folder import that created the item, when it came from Smart Folder Import.</summary>
    [Column("importOperationKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ImportOperationKey { get; set; }
}

public static class MediaIndexStatus
{
    public const string Pending = "Pending";
    public const string Indexed = "Indexed";
    public const string HashPending = "HashPending";
    public const string Failed = "Failed";
    public const string Missing = "Missing";
}

public static class MediaIndexErrorCode
{
    /// <summary>The file could not be read or hashed (missing on storage, unreadable, or too large to hash).</summary>
    public const string HashUnavailable = "HashUnavailable";
}
