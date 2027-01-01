using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Source ownership and replay fence, no personal values. The generated IDs survive manual CRM deletion
/// until source erasure, preventing re-creation. Only the source submission is a foreign key.</summary>
[TableName(InqivoPersistenceConstants.WorkflowLeadOriginTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoWorkflowLeadOriginDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoWorkflowLeadOrigin")]
    public Guid Id { get; set; }

    [Column("siteRootKey")]
    public Guid SiteRootKey { get; set; }

    [Column("submissionId")]
    [ForeignKey(typeof(InqivoSubmissionDto), Name = "FK_umbfyInqivoWorkflowLeadOrigin_submission")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowLeadOrigin_submission", ForColumns = "submissionId")]
    public Guid SubmissionId { get; set; }

    [Column("contactId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowLeadOrigin_contact", ForColumns = "contactId")]
    public Guid ContactId { get; set; }

    [Column("leadId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowLeadOrigin_lead", ForColumns = "leadId")]
    public Guid LeadId { get; set; }
}
