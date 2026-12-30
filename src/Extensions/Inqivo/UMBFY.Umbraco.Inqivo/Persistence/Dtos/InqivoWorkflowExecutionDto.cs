using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>One durable execution per submission. Identity, status and counters only; scope is inherited from the submission.</summary>
[TableName(InqivoPersistenceConstants.WorkflowExecutionTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoWorkflowExecutionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoWorkflowExecution")]
    public Guid Id { get; set; }

    [Column("submissionId")]
    [ForeignKey(typeof(InqivoSubmissionDto), Name = "FK_umbfyInqivoWorkflowExecution_submission")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowExecution_submission", ForColumns = "submissionId")]
    public Guid SubmissionId { get; set; }

    [Column("workflowVersionId")]
    [ForeignKey(typeof(InqivoWorkflowVersionDto), Name = "FK_umbfyInqivoWorkflowExecution_version")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoWorkflowExecution_version", ForColumns = "workflowVersionId")]
    public Guid WorkflowVersionId { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("attemptCount")]
    public int AttemptCount { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("failureCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? FailureCode { get; set; }
}
