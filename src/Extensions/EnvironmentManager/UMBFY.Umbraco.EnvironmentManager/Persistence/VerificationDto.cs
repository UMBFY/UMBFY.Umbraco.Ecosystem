using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.VerificationsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class VerificationDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerVerifications")]
    public Guid Id { get; set; }

    [Column("deploymentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerVerifications_deployment", ForColumns = "deploymentId,startedUtc")]
    public Guid DeploymentId { get; set; }

    [Column("planId")]
    public Guid PlanId { get; set; }

    [Column("planFingerprint")]
    [Length(128)]
    public string PlanFingerprint { get; set; } = string.Empty;

    [Column("targetEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerVerifications_target", ForColumns = "targetEnvironmentId,startedUtc")]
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

    [Column("verificationFingerprint")]
    [Length(128)]
    public string VerificationFingerprint { get; set; } = string.Empty;

    [Column("observedSnapshotId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ObservedSnapshotId { get; set; }

    [Column("failureCode")]
    public int FailureCode { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}
