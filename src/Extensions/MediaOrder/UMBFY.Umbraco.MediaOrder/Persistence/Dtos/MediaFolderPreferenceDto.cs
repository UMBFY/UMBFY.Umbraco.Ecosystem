using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

[TableName(MediaOrderPersistenceConstants.FolderPreferenceTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class MediaFolderPreferenceDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyMediaOrderFolderPreference")]
    public int Id { get; set; }

    [Column("folderKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyMediaOrderFolderPreference_folder_user", ForColumns = "folderKey,userKey")]
    public Guid FolderKey { get; set; }

    [Column("userKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? UserKey { get; set; }

    [Column("sortField")]
    [Length(64)]
    public string SortField { get; set; } = MediaOrderSortField.CreateDate;

    [Column("sortDirection")]
    [Length(8)]
    public string SortDirection { get; set; } = MediaOrderSortDirection.Descending;

    [Column("viewMode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(32)]
    public string? ViewMode { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}
