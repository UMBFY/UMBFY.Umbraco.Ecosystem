using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Durable ordered action checkpoint. No provider payload, response text, secrets or submitted values.</summary>
[TableName(InqivoPersistenceConstants.WorkflowStepTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoWorkflowStepDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoWorkflowStep")]
    public Guid Id { get; set; }

    [Column("executionId")]
    [ForeignKey(typeof(InqivoWorkflowExecutionDto), Name = "FK_umbfyInqivoWorkflowStep_execution")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowStep_action", ForColumns = "executionId,actionId")]
    public Guid ExecutionId { get; set; }

    [Column("actionId")]
    public Guid ActionId { get; set; }

    [Column("stepNumber")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowStep_order", ForColumns = "executionId,stepNumber")]
    public int StepNumber { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("attemptCount")]
    public int AttemptCount { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("failureCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public int? FailureCode { get; set; }
}
