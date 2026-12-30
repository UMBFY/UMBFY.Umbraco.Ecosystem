using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Evidence of the consent text shown by the immutable publication and whether it was granted.</summary>
[TableName(InqivoPersistenceConstants.ConsentTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoConsentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoConsent")]
    public Guid Id { get; set; }

    [Column("submissionId")]
    [ForeignKey(typeof(InqivoSubmissionDto), Name = "FK_umbfyInqivoConsent_submission")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoConsent_submission_field", ForColumns = "submissionId,fieldId")]
    public Guid SubmissionId { get; set; }

    [Column("fieldId")]
    public Guid FieldId { get; set; }

    [Column("granted")]
    public bool Granted { get; set; }

    [Column("label")]
    [Length(200)]
    public string Label { get; set; } = string.Empty;

    [Column("helpText")]
    [Length(1000)]
    public string HelpText { get; set; } = string.Empty;
}
