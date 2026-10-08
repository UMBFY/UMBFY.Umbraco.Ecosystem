using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.DeploymentsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DeploymentDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDeployments")]
    public Guid Id { get; set; }

    [Column("planId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDeployments_plan", ForColumns = "planId,startedUtc")]
    public Guid PlanId { get; set; }

    [Column("planFingerprint")]
    [Length(128)]
    public string PlanFingerprint { get; set; } = string.Empty;

    [Column("sourceEnvironmentId")]
    public Guid SourceEnvironmentId { get; set; }

    [Column("targetEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDeployments_target", ForColumns = "targetEnvironmentId,status,startedUtc")]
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

    [Column("deploymentFingerprint")]
    [Length(128)]
    public string DeploymentFingerprint { get; set; } = string.Empty;

    [Column("concurrencyToken")]
    public int ConcurrencyToken { get; set; }

    [Column("failureCode")]
    public int FailureCode { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}

[TableName(EnvironmentManagerConstants.DeploymentLocksTableName)]
[PrimaryKey("targetEnvironmentId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DeploymentLockDto
{
    [Column("targetEnvironmentId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDeploymentLocks")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("deploymentId")]
    public Guid DeploymentId { get; set; }

    [Column("owner")]
    [Length(256)]
    public string Owner { get; set; } = string.Empty;

    [Column("acquiredUtc")]
    public DateTime AcquiredUtc { get; set; }

    [Column("leaseExpiresUtc")]
    public DateTime LeaseExpiresUtc { get; set; }

    [Column("targetRemoteIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? TargetRemoteIdentity { get; set; }

    /// <summary>ENV-13 fencing generation. Incremented on ownership transfer.</summary>
    [Column("fencingToken")]
    public long FencingToken { get; set; } = 1;

    [Column("coordinatorNodeIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? CoordinatorNodeIdentity { get; set; }

    [Column("lastRenewedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? LastRenewedUtc { get; set; }
}

[TableName(EnvironmentManagerConstants.RemoteExecutionReceiptsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class RemoteExecutionReceiptDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerRemoteReceipts")]
    public Guid Id { get; set; }

    [Column("deploymentId")]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyEnvironmentManagerRemoteReceipts_idem", ForColumns = "deploymentId,stepFingerprint")]
    public Guid DeploymentId { get; set; }

    [Column("stepFingerprint")]
    [Length(128)]
    public string StepFingerprint { get; set; } = string.Empty;

    [Column("targetIdentity")]
    [Length(256)]
    public string TargetIdentity { get; set; } = string.Empty;

    [Column("status")]
    public int Status { get; set; }

    [Column("recordedUtc")]
    public DateTime RecordedUtc { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}
