using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.ApprovalRequestsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ApprovalRequestDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerApprovalRequests")]
    public Guid Id { get; set; }

    [Column("planId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerApprovalRequests_plan", ForColumns = "planId,requestedUtc")]
    public Guid PlanId { get; set; }

    [Column("planFingerprint")]
    [Length(128)]
    public string PlanFingerprint { get; set; } = string.Empty;

    [Column("sourceEnvironmentId")]
    public Guid SourceEnvironmentId { get; set; }

    [Column("targetEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerApprovalRequests_target", ForColumns = "targetEnvironmentId,status,requestedUtc")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("requestedBy")]
    [Length(256)]
    public string RequestedBy { get; set; } = string.Empty;

    [Column("requestedUtc")]
    public DateTime RequestedUtc { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("requestFingerprint")]
    [Length(128)]
    public string RequestFingerprint { get; set; } = string.Empty;

    [Column("requiredApprovals")]
    public int RequiredApprovals { get; set; }

    [Column("receivedApprovals")]
    public int ReceivedApprovals { get; set; }

    [Column("concurrencyToken")]
    public int ConcurrencyToken { get; set; }

    [Column("expiresUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ExpiresUtc { get; set; }

    [Column("invalidationReason")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? InvalidationReason { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = "{}";
}
