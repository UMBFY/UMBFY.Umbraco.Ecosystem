using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.Inqivo.Persistence.Dtos;

/// <summary>Durable queue entry with a replaceable claim token and expiry. No payload or recipient values are copied.</summary>
[TableName(InqivoPersistenceConstants.WorkflowOutboxTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class InqivoWorkflowOutboxDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyInqivoWorkflowOutbox")]
    public Guid Id { get; set; }

    [Column("executionId")]
    [ForeignKey(typeof(InqivoWorkflowExecutionDto), Name = "FK_umbfyInqivoWorkflowOutbox_execution")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyInqivoWorkflowOutbox_execution", ForColumns = "executionId")]
    public Guid ExecutionId { get; set; }

    [Column("availableUtc")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyInqivoWorkflowOutbox_due", ForColumns = "availableUtc,leaseExpiresUtc,id")]
    public DateTime AvailableUtc { get; set; }

    [Column("leaseToken")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? LeaseToken { get; set; }

    [Column("leaseExpiresUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? LeaseExpiresUtc { get; set; }
}
