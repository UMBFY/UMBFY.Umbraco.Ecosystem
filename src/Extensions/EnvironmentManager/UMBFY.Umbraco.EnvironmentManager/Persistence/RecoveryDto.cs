using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.RecoveryAssessmentsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class RecoveryAssessmentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerRecoveryAssessments")]
    public Guid Id { get; set; }

    [Column("deploymentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryAssessments_deployment", ForColumns = "deploymentId,startedUtc")]
    public Guid DeploymentId { get; set; }

    [Column("planId")]
    public Guid PlanId { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("mode")]
    public int Mode { get; set; }

    [Column("actor")]
    [Length(256)]
    public string Actor { get; set; } = string.Empty;

    [Column("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [Column("completedUtc")]
    public DateTime CompletedUtc { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}

[TableName(EnvironmentManagerConstants.RecoveryPlansTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class RecoveryPlanDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerRecoveryPlans")]
    public Guid Id { get; set; }

    [Column("assessmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryPlans_assessment", ForColumns = "assessmentId,createdUtc")]
    public Guid AssessmentId { get; set; }

    [Column("deploymentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryPlans_deployment", ForColumns = "deploymentId,createdUtc")]
    public Guid DeploymentId { get; set; }

    [Column("targetEnvironmentId")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("mode")]
    public int Mode { get; set; }

    [Column("createdBy")]
    [Length(256)]
    public string CreatedBy { get; set; } = string.Empty;

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("destructive")]
    public bool Destructive { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}

[TableName(EnvironmentManagerConstants.RecoveryExecutionsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class RecoveryExecutionDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerRecoveryExecutions")]
    public Guid Id { get; set; }

    [Column("recoveryPlanId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryExecutions_plan", ForColumns = "recoveryPlanId,startedUtc")]
    public Guid RecoveryPlanId { get; set; }

    [Column("recoveryPlanFingerprint")]
    [Length(128)]
    public string RecoveryPlanFingerprint { get; set; } = string.Empty;

    [Column("deploymentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryExecutions_deployment", ForColumns = "deploymentId,startedUtc")]
    public Guid DeploymentId { get; set; }

    [Column("assessmentId")]
    public Guid AssessmentId { get; set; }

    [Column("targetEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryExecutions_target", ForColumns = "targetEnvironmentId,status,startedUtc")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("startedBy")]
    [Length(256)]
    public string StartedBy { get; set; } = string.Empty;

    [Column("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("executionFingerprint")]
    [Length(128)]
    public string ExecutionFingerprint { get; set; } = string.Empty;

    [Column("failureCode")]
    public int FailureCode { get; set; }

    [Column("concurrencyToken")]
    public int ConcurrencyToken { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}

[TableName(EnvironmentManagerConstants.RecoveryApprovalsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class RecoveryApprovalDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerRecoveryApprovals")]
    public Guid Id { get; set; }

    [Column("recoveryPlanId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerRecoveryApprovals_plan", ForColumns = "recoveryPlanId,requestedUtc")]
    public Guid RecoveryPlanId { get; set; }

    [Column("recoveryPlanFingerprint")]
    [Length(128)]
    public string RecoveryPlanFingerprint { get; set; } = string.Empty;

    [Column("status")]
    public int Status { get; set; }

    [Column("requestedBy")]
    [Length(256)]
    public string RequestedBy { get; set; } = string.Empty;

    [Column("requestedUtc")]
    public DateTime RequestedUtc { get; set; }

    [Column("decidedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? DecidedBy { get; set; }

    [Column("decidedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? DecidedUtc { get; set; }

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}
