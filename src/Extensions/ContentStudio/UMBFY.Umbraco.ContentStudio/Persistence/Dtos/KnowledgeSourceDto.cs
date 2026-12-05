using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

/// <summary>
/// Knowledge-source provenance stub. M3.9.1 stores registration metadata only — no extraction payloads.
/// </summary>
[TableName(ContentStudioPersistenceConstants.KnowledgeSourceTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class KnowledgeSourceDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioKnowledgeSource")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [ForeignKey(typeof(BusinessProfileDto), Name = "FK_umbfyCSKnowledgeSource_profile")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyCSKnowledgeSource_profile", ForColumns = "profileId")]
    public Guid ProfileId { get; set; }

    [Column("sourceKind")]
    [Length(32)]
    public string SourceKind { get; set; } = string.Empty;

    /// <summary><see cref="Guid.Empty"/> when the source is manual text (sentinel; never NULL).</summary>
    [Column("contentKey")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSKnowledgeSource_scope", ForColumns = "profileId,sourceKind,contentKey,culture")]
    public Guid ContentKey { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    /// <summary>Empty string = all cultures (sentinel; never NULL).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = ContentStudioPersistenceConstants.AllCulturesSentinel;

    [Column("displayLabel")]
    [Length(255)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? DisplayLabel { get; set; }

    /// <summary>Manual notes only; never used as AI instructions. Extraction text is not stored here in M3.9.1.</summary>
    [Column("manualText")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? ManualText { get; set; }

    [Column("sourceRevision")]
    [Length(128)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? SourceRevision { get; set; }

    [Column("extractedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ExtractedUtc { get; set; }

    [Column("status")]
    [Length(32)]
    public string Status { get; set; } = string.Empty;

    [Column("revision")]
    public int Revision { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    public Guid CreatedBy { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("updatedBy")]
    public Guid UpdatedBy { get; set; }
}
