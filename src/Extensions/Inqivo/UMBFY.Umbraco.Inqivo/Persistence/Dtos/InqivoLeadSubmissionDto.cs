using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Identity-only association. One submission may belong to at most one lead.</summary>
[TableName(InqivoPersistenceConstants.LeadSubmissionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoLeadSubmissionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoLeadSubmission")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("leadId")]
    [ForeignKey(typeof(InqivoLeadDto), Name = "FK_umbfyInqivoLeadSubmission_lead")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoLeadSubmission_lead", ForColumns = "leadId")]
    public Guid LeadId { get; set; }

    [Column("submissionId")]
    [ForeignKey(typeof(InqivoSubmissionDto), Name = "FK_umbfyInqivoLeadSubmission_submission")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoLeadSubmission_submission", ForColumns = "submissionId")]
    public Guid SubmissionId { get; set; }
}
