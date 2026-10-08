using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.ComparisonsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ComparisonDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerComparisons")]
    public Guid Id { get; set; }

    [Column("sourceEnvironmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerComparisons_pair_created", ForColumns = "sourceEnvironmentId,targetEnvironmentId,createdUtc")]
    public Guid SourceEnvironmentId { get; set; }

    [Column("targetEnvironmentId")]
    public Guid TargetEnvironmentId { get; set; }

    [Column("sourceSnapshotId")]
    public Guid SourceSnapshotId { get; set; }

    [Column("targetSnapshotId")]
    public Guid TargetSnapshotId { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("comparisonSchemaVersion")]
    [Length(32)]
    public string ComparisonSchemaVersion { get; set; } = "1";

    [Column("sourceSnapshotFingerprint")]
    [Length(128)]
    public string SourceSnapshotFingerprint { get; set; } = string.Empty;

    [Column("targetSnapshotFingerprint")]
    [Length(128)]
    public string TargetSnapshotFingerprint { get; set; } = string.Empty;

    [Column("sourceSnapshotCapturedUtc")]
    public DateTime SourceSnapshotCapturedUtc { get; set; }

    [Column("targetSnapshotCapturedUtc")]
    public DateTime TargetSnapshotCapturedUtc { get; set; }

    [Column("comparisonFingerprint")]
    [Length(128)]
    public string ComparisonFingerprint { get; set; } = string.Empty;

    [Column("totalCount")]
    public int TotalCount { get; set; }

    [Column("unchangedCount")]
    public int UnchangedCount { get; set; }

    [Column("addedCount")]
    public int AddedCount { get; set; }

    [Column("modifiedCount")]
    public int ModifiedCount { get; set; }

    [Column("removedCount")]
    public int RemovedCount { get; set; }

    [Column("conflictCount")]
    public int ConflictCount { get; set; }

    [Column("unknownCount")]
    public int UnknownCount { get; set; }

    [Column("summaryByKindJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? SummaryByKindJson { get; set; }
}

[TableName(EnvironmentManagerConstants.ComparisonDifferencesTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class ComparisonDifferenceDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerComparisonDifferences")]
    public Guid Id { get; set; }

    [Column("comparisonId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerComparisonDifferences_comparisonId", ForColumns = "comparisonId")]
    public Guid ComparisonId { get; set; }

    [Column("kind")]
    public int Kind { get; set; }

    [Column("state")]
    public int State { get; set; }

    [Column("matchConfidence")]
    public int MatchConfidence { get; set; }

    [Column("stableKey")]
    [Length(512)]
    public string StableKey { get; set; } = string.Empty;

    [Column("sourceIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? SourceIdentity { get; set; }

    [Column("targetIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? TargetIdentity { get; set; }

    [Column("logicalIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? LogicalIdentity { get; set; }

    [Column("displayName")]
    [Length(512)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("sourceFingerprint")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? SourceFingerprint { get; set; }

    [Column("targetFingerprint")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? TargetFingerprint { get; set; }

    [Column("summary")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? Summary { get; set; }

    [Column("sourceCanonicalData")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? SourceCanonicalData { get; set; }

    [Column("targetCanonicalData")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? TargetCanonicalData { get; set; }

    [Column("fieldDifferencesJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? FieldDifferencesJson { get; set; }

    [Column("conflictCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? ConflictCode { get; set; }

    [Column("conflictMessage")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? ConflictMessage { get; set; }

    [Column("conflictCandidatesJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? ConflictCandidatesJson { get; set; }

    [Column("unknownReasonCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? UnknownReasonCode { get; set; }
}
