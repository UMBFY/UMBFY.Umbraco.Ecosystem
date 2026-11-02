using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.ImpactAnalysesTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ImpactAnalysisDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerImpactAnalyses")]
    public Guid Id { get; set; }

    [Column("comparisonId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerImpactAnalyses_comparison", ForColumns = "comparisonId,createdUtc")]
    public Guid ComparisonId { get; set; }

    [Column("sourceSnapshotId")]
    public Guid SourceSnapshotId { get; set; }

    [Column("targetSnapshotId")]
    public Guid TargetSnapshotId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = string.Empty;

    [Column("policyVersion")]
    [Length(32)]
    public string PolicyVersion { get; set; } = string.Empty;

    [Column("comparisonFingerprint")]
    [Length(128)]
    public string ComparisonFingerprint { get; set; } = string.Empty;

    [Column("dependencyGraphFingerprint")]
    [Length(128)]
    public string DependencyGraphFingerprint { get; set; } = string.Empty;

    [Column("impactFingerprint")]
    [Length(128)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerImpactAnalyses_reuse", ForColumns = "comparisonId,comparisonFingerprint,dependencyGraphFingerprint,schemaVersion,policyVersion")]
    public string ImpactFingerprint { get; set; } = string.Empty;

    [Column("overallRisk")]
    public int OverallRisk { get; set; }

    [Column("planningReadiness")]
    public int PlanningReadiness { get; set; }

    [Column("blocking")]
    public int Blocking { get; set; }

    [Column("totalChanges")]
    public int TotalChanges { get; set; }

    [Column("truncated")]
    public bool Truncated { get; set; }

    [Column("truncationDetail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? TruncationDetail { get; set; }

    [Column("targetHasActiveDrift")]
    public bool TargetHasActiveDrift { get; set; }

    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = string.Empty;
}
