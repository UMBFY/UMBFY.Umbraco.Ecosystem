using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

[TableName(ContentGuardIndexConstants.DependencyTableName)]
[PrimaryKey("id", AutoIncrement = true)]
[ExplicitColumns]
public sealed class DependencyEdgeDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = true, Name = "PK_umbfyContentGuardDependency")]
    public int Id { get; set; }

    [Column("edgeKey")]
    [Length(64)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyContentGuardDependency_edgeKey", ForColumns = "edgeKey")]
    public string EdgeKey { get; set; } = string.Empty;

    [Column("sourceKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyContentGuardDependency_sourceKey", ForColumns = "sourceKey")]
    public Guid SourceKey { get; set; }

    [Column("sourcePropertyAlias")]
    [Length(255)]
    public string SourcePropertyAlias { get; set; } = string.Empty;

    [Column("culture")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(50)]
    public string? Culture { get; set; }

    [Column("segment")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(50)]
    public string? Segment { get; set; }

    [Column("targetKey")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyContentGuardDependency_targetKey", ForColumns = "targetKey")]
    public Guid TargetKey { get; set; }

    [Column("targetKind")]
    public int TargetKind { get; set; }

    [Column("dependencyType")]
    public int DependencyType { get; set; }

    [Column("path")]
    [Length(2000)]
    public string Path { get; set; } = string.Empty;

    [Column("scannerAlias")]
    [Length(255)]
    public string ScannerAlias { get; set; } = string.Empty;

    [Column("indexedUtc")]
    public DateTime IndexedUtc { get; set; }
}
