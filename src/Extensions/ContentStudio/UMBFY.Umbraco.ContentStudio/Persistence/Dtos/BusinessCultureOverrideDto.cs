using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BusinessCultureOverrideTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessCultureOverrideDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioBusinessCultureOverride")]
    public Guid Id { get; set; }

    [Column("profileId")]
    [ForeignKey(typeof(BusinessProfileDto), Name = "FK_umbfyCSBusinessCultureOverride_profile")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSBusinessCultureOverride_scope", ForColumns = "profileId,culture")]
    public Guid ProfileId { get; set; }

    /// <summary>Specific culture only (never the all-cultures sentinel).</summary>
    [Column("culture")]
    [Length(32)]
    public string Culture { get; set; } = string.Empty;

    [Column("businessDocumentJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? BusinessDocumentJson { get; set; }

    [Column("brandDocumentJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    [NullSetting(NullSetting = NullSettings.Null)]
    public string? BrandDocumentJson { get; set; }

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
