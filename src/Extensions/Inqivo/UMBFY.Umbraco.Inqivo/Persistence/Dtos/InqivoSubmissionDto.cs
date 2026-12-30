using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Accepted response, bound to its original immutable form publication.</summary>
[TableName(InqivoPersistenceConstants.SubmissionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoSubmissionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoSubmission")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoSubmission_site_accepted", ForColumns = "siteRootKey,acceptedUtc,id")]
    public Guid SiteRootKey { get; set; }

    [Column("formId")]
    [ForeignKey(typeof(InqivoFormDto), Name = "FK_umbfyInqivoSubmission_form")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoSubmission_form_request", ForColumns = "formId,idempotencyKey")]
    public Guid FormId { get; set; }

    [Column("formVersionId")]
    [ForeignKey(typeof(InqivoFormVersionDto), Name = "FK_umbfyInqivoSubmission_version")]
    public Guid FormVersionId { get; set; }

    [Column("idempotencyKey")]
    public Guid IdempotencyKey { get; set; }

    [Column("valuesSchemaVersion")]
    public int ValuesSchemaVersion { get; set; }

    [Column("valuesJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string ValuesJson { get; set; } = "[]";

    [Column("acceptedUtc")]
    public DateTime AcceptedUtc { get; set; }
}
