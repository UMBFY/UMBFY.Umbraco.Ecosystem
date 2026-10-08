using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.DependencyAnalysesTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DependencyAnalysisDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDependencyAnalyses")]
    public Guid Id { get; set; }

    [Column("snapshotId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDependencyAnalyses_snapshot", ForColumns = "snapshotId,snapshotFingerprint,graphSchemaVersion")]
    public Guid SnapshotId { get; set; }

    [Column("comparisonId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDependencyAnalyses_comparison", ForColumns = "comparisonId")]
    public Guid? ComparisonId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("graphSchemaVersion")]
    [Length(32)]
    public string GraphSchemaVersion { get; set; } = string.Empty;

    [Column("snapshotFingerprint")]
    [Length(128)]
    public string SnapshotFingerprint { get; set; } = string.Empty;

    [Column("graphFingerprint")]
    [Length(128)]
    public string GraphFingerprint { get; set; } = string.Empty;

    [Column("nodes")]
    public int Nodes { get; set; }

    [Column("edges")]
    public int Edges { get; set; }

    [Column("resolved")]
    public int Resolved { get; set; }

    [Column("missing")]
    public int Missing { get; set; }

    [Column("ambiguous")]
    public int Ambiguous { get; set; }

    [Column("unsupported")]
    public int Unsupported { get; set; }

    [Column("invalid")]
    public int Invalid { get; set; }

    [Column("cycles")]
    public int Cycles { get; set; }

    [Column("truncated")]
    public bool Truncated { get; set; }

    [Column("truncationDetail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? TruncationDetail { get; set; }

    /// <summary>JSON payload for nodes/edges/missing/cycles/order (no full snapshot canonical).</summary>
    [Column("payloadJson")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string PayloadJson { get; set; } = string.Empty;
}
