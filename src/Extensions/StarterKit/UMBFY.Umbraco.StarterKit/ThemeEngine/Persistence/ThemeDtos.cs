using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;

[TableName(ThemeConstants.ThemesTableName)]
[PrimaryKey("themeId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ThemeDefinitionDto
{
    [Column("themeId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyStarterKitTheme")]
    [Length(128)]
    public string ThemeId { get; set; } = string.Empty;

    [Column("name")]
    [Length(256)]
    public string Name { get; set; } = string.Empty;

    [Column("description")]
    [Length(2000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Description { get; set; }

    [Column("productVersion")]
    [Length(64)]
    public string ProductVersion { get; set; } = "1.0.0";

    [Column("schemaVersion")]
    [Length(128)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("parentThemeId")]
    [Length(128)]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyStarterKitTheme_parent", ForColumns = "parentThemeId")]
    public string? ParentThemeId { get; set; }

    [Column("category")]
    [Length(64)]
    public string Category { get; set; } = ThemeConstants.ThemeCategoryCustomer;

    [Column("publisher")]
    [Length(256)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? Publisher { get; set; }

    [Column("metadataJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string MetadataJson { get; set; } = "{}";

    [Column("publishedRevisionId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? PublishedRevisionId { get; set; }

    [Column("draftRevisionId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? DraftRevisionId { get; set; }

    [Column("rowVersion")]
    public long RowVersion { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }
}

[TableName(ThemeConstants.RevisionsTableName)]
[PrimaryKey("revisionId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ThemeRevisionDto
{
    [Column("revisionId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyStarterKitThemeRevision")]
    public Guid RevisionId { get; set; }

    [Column("themeId")]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyStarterKitThemeRevision_theme", ForColumns = "themeId")]
    public string ThemeId { get; set; } = string.Empty;

    [Column("revisionNumber")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyStarterKitThemeRevision_theme_rev", ForColumns = "themeId,revisionNumber")]
    public int RevisionNumber { get; set; }

    [Column("state")]
    public int State { get; set; }

    [Column("configurationJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ConfigurationJson { get; set; } = string.Empty;

    [Column("configurationHash")]
    [Length(128)]
    public string ConfigurationHash { get; set; } = string.Empty;

    [Column("changeDescription")]
    [Length(1000)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? ChangeDescription { get; set; }

    [Column("createdBy")]
    [Length(256)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? CreatedBy { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }
}

[TableName(ThemeConstants.ActivationsTableName)]
[PrimaryKey("siteScopeId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ThemeActivationDto
{
    [Column("siteScopeId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyStarterKitThemeActivation")]
    [Length(128)]
    public string SiteScopeId { get; set; } = string.Empty;

    [Column("activeThemeId")]
    [Length(128)]
    public string ActiveThemeId { get; set; } = string.Empty;

    [Column("publishedRevisionId")]
    public Guid PublishedRevisionId { get; set; }

    [Column("rowVersion")]
    public long RowVersion { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    [Length(256)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? UpdatedBy { get; set; }
}
