using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Published snapshot; the future application store must only append versions.</summary>
[TableName(InqivoPersistenceConstants.FormVersionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoFormVersionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoFormVersion")]
    public Guid Id { get; set; }

    [Column("formId")]
    [ForeignKey(typeof(InqivoFormDto), Name = "FK_umbfyInqivoFormVersion_form")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoFormVersion_form_number", ForColumns = "formId,versionNumber")]
    public Guid FormId { get; set; }

    [Column("versionNumber")]
    public int VersionNumber { get; set; }

    [Column("displayName")]
    [Length(200)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [Column("definitionJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string DefinitionJson { get; set; } = "{}";

    [Column("publishedUtc")]
    public DateTime PublishedUtc { get; set; }

    [Column("publishedBy")]
    public Guid PublishedBy { get; set; }
}
