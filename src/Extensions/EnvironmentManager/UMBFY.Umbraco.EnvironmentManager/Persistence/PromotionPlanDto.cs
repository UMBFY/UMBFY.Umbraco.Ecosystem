using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.PromotionPlansTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class PromotionPlanDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerPromotionPlans")]
    public Guid Id { get; set; }

    [Column("sourceEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerPromotionPlans_envs", ForColumns = "sourceEnvironmentId,targetEnvironmentId,createdUtc")]
    public Guid SourceEnvironmentId { get; set; }

    [Column("targetEnvironmentId")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("sourceSnapshotId")]
    public Guid SourceSnapshotId { get; set; }

    [Column("targetSnapshotId")]
    public Guid TargetSnapshotId { get; set; }

    [Column("comparisonId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerPromotionPlans_comparison", ForColumns = "comparisonId,createdUtc")]
    public Guid ComparisonId { get; set; }

    [Column("dependencyAnalysisId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? DependencyAnalysisId { get; set; }

    [Column("impactAnalysisId")]
    public Guid ImpactAnalysisId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? CreatedBy { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("status")]
    public int Status { get; set; }

    [Column("planningReadiness")]
    public int PlanningReadiness { get; set; }

    [Column("planFingerprint")]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerPromotionPlans_reuse", ForColumns = "comparisonId,planFingerprint,schemaVersion,policyVersion")]
    public string PlanFingerprint { get; set; } = string.Empty;

    [Column("sourceSnapshotFingerprint")]
    [Length(128)]
    public string SourceSnapshotFingerprint { get; set; } = string.Empty;

    [Column("targetSnapshotFingerprint")]
    [Length(128)]
    public string TargetSnapshotFingerprint { get; set; } = string.Empty;

    [Column("comparisonFingerprint")]
    [Length(128)]
    public string ComparisonFingerprint { get; set; } = string.Empty;

    [Column("dependencyGraphFingerprint")]
    [Length(128)]
    public string DependencyGraphFingerprint { get; set; } = string.Empty;

    [Column("impactFingerprint")]
    [Length(128)]
    public string ImpactFingerprint { get; set; } = string.Empty;

    [Column("totalSteps")]
    public int TotalSteps { get; set; }

    [Column("blockerCount")]
    public int BlockerCount { get; set; }

    [Column("warningCount")]
    public int WarningCount { get; set; }

    [Column("staleReason")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? StaleReason { get; set; }

    [Column("supersededByPlanId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? SupersededByPlanId { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = string.Empty;
}
