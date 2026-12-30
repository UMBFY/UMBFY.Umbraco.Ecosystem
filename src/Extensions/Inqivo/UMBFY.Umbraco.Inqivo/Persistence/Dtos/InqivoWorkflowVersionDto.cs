using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Immutable configuration snapshot bound to the exact form publication. Append-only through the internal configuration store.</summary>
[TableName(InqivoPersistenceConstants.WorkflowVersionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoWorkflowVersionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoWorkflowVersion")]
    public Guid Id { get; set; }

    [Column("formId")]
    [ForeignKey(typeof(InqivoFormDto), Name = "FK_umbfyInqivoWorkflowVersion_form")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowVersion_form_number", ForColumns = "formId,versionNumber")]
    public Guid FormId { get; set; }

    [Column("formVersionId")]
    [ForeignKey(typeof(InqivoFormVersionDto), Name = "FK_umbfyInqivoWorkflowVersion_publication")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoWorkflowVersion_publication", ForColumns = "formVersionId")]
    public Guid FormVersionId { get; set; }

    [Column("versionNumber")]
    public int VersionNumber { get; set; }

    [Column("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [Column("definitionJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string DefinitionJson { get; set; } = "{}";

    [Column("publishedUtc")]
    public DateTime PublishedUtc { get; set; }

    [Column("publishedBy")]
    public Guid PublishedBy { get; set; }

    public override string ToString() => nameof(InqivoWorkflowVersionDto);
}
