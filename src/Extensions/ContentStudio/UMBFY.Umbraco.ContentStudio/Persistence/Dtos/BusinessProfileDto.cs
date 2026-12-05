using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

[TableName(ContentStudioPersistenceConstants.BusinessProfileTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BusinessProfileDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyContentStudioBusinessProfile")]
    public Guid Id { get; set; }

    [Column("displayName")]
    [Length(200)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyCSBusinessProfile_name", ForColumns = "displayName")]
    public string DisplayName { get; set; } = string.Empty;

    [Column("status")]
    [Length(32)]
    public string Status { get; set; } = string.Empty;

    [Column("businessDocumentJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string BusinessDocumentJson { get; set; } = "{}";

    [Column("brandDocumentJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string BrandDocumentJson { get; set; } = "{}";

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
