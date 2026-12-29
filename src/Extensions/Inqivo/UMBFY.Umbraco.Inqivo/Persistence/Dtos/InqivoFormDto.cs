using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Mutable draft and publication pointer. Only persistence code should use this mapping.</summary>
[TableName(InqivoPersistenceConstants.FormTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoFormDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoForm")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoForm_site_updated", ForColumns = "siteRootKey,updatedUtc")]
    public Guid SiteRootKey { get; set; }

    [Column("displayName")]
    [Length(200)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("draftDefinitionJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string DraftDefinitionJson { get; set; } = "{}";

    [Column("draftSchemaVersion")]
    public int DraftSchemaVersion { get; set; } = 1;

    [Column("revision")]
    public int Revision { get; set; } = 1;

    [Column("publishedVersionNumber")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? PublishedVersionNumber { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }

    [Column("archivedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ArchivedUtc { get; set; }

    [Column("archivedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ArchivedBy { get; set; }
}
