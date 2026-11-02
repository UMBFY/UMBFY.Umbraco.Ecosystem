using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

[TableName(EnvironmentManagerConstants.BaselinesTableName)]
[PrimaryKey("environmentId", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BaselineDto
{
    [Column("environmentId")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerBaselines")]
    public Guid EnvironmentId { get; set; }

    [Column("snapshotId")]
    public Guid SnapshotId { get; set; }

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("establishedUtc")]
    public DateTime EstablishedUtc { get; set; }

    [Column("establishedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? EstablishedBy { get; set; }

    [Column("reason")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? Reason { get; set; }

    [Column("remoteIdentityAtEstablishment")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? RemoteIdentityAtEstablishment { get; set; }

    [Column("baselineLineageId")]
    public Guid BaselineLineageId { get; set; }
}

[TableName(EnvironmentManagerConstants.BaselineHistoryTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class BaselineHistoryDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerBaselineHistory")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerBaselineHistory_env", ForColumns = "environmentId,establishedUtc")]
    public Guid EnvironmentId { get; set; }

    [Column("snapshotId")]
    public Guid SnapshotId { get; set; }

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("establishedUtc")]
    public DateTime EstablishedUtc { get; set; }

    [Column("establishedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? EstablishedBy { get; set; }

    [Column("reason")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? Reason { get; set; }

    [Column("supersededUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? SupersededUtc { get; set; }

    [Column("baselineLineageId")]
    public Guid BaselineLineageId { get; set; }

    [Column("remoteIdentityAtEstablishment")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? RemoteIdentityAtEstablishment { get; set; }
}

[TableName(EnvironmentManagerConstants.DriftChecksTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DriftCheckDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDriftChecks")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDriftChecks_env", ForColumns = "environmentId,startedUtc")]
    public Guid EnvironmentId { get; set; }

    [Column("baselineSnapshotId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? BaselineSnapshotId { get; set; }

    [Column("currentSnapshotId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? CurrentSnapshotId { get; set; }

    [Column("comparisonId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? ComparisonId { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("startedUtc")]
    public DateTime StartedUtc { get; set; }

    [Column("completedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? CompletedUtc { get; set; }

    [Column("activeFindingCount")]
    public int ActiveFindingCount { get; set; }

    [Column("newFindingCount")]
    public int NewFindingCount { get; set; }

    [Column("resolvedFindingCount")]
    public int ResolvedFindingCount { get; set; }

    [Column("acknowledgedFindingCount")]
    public int AcknowledgedFindingCount { get; set; }

    [Column("errorCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? ErrorCode { get; set; }

    [Column("errorMessage")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? ErrorMessage { get; set; }

    [Column("actor")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? Actor { get; set; }
}

[TableName(EnvironmentManagerConstants.DriftFindingsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DriftFindingDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDriftFindings")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDriftFindings_env_sig", ForColumns = "environmentId,signature")]
    public Guid EnvironmentId { get; set; }

    [Column("baselineLineageId")]
    public Guid BaselineLineageId { get; set; }

    [Column("signature")]
    [Length(128)]
    public string Signature { get; set; } = string.Empty;

    [Column("kind")]
    public int Kind { get; set; }

    [Column("differenceState")]
    public int DifferenceState { get; set; }

    [Column("severity")]
    public int Severity { get; set; }

    [Column("status")]
    public int Status { get; set; }

    [Column("firstDetectedUtc")]
    public DateTime FirstDetectedUtc { get; set; }

    [Column("lastDetectedUtc")]
    public DateTime LastDetectedUtc { get; set; }

    [Column("resolvedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? ResolvedUtc { get; set; }

    [Column("baselineSnapshotId")]
    public Guid BaselineSnapshotId { get; set; }

    [Column("currentSnapshotId")]
    public Guid CurrentSnapshotId { get; set; }

    [Column("logicalIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? LogicalIdentity { get; set; }

    [Column("stableKey")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? StableKey { get; set; }

    [Column("displayName")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? DisplayName { get; set; }

    [Column("expectedFingerprint")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? ExpectedFingerprint { get; set; }

    [Column("currentFingerprint")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? CurrentFingerprint { get; set; }

    [Column("fieldDifferencesJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? FieldDifferencesJson { get; set; }

    [Column("reason")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? Reason { get; set; }

    [Column("acknowledgedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? AcknowledgedBy { get; set; }

    [Column("acknowledgedUtc")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public DateTime? AcknowledgedUtc { get; set; }

    [Column("acknowledgementNote")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? AcknowledgementNote { get; set; }

    [Column("previousFindingId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? PreviousFindingId { get; set; }

    [Column("occurrence")]
    public int Occurrence { get; set; }
}

[TableName(EnvironmentManagerConstants.DriftEventsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class DriftEventDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerDriftEvents")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerDriftEvents_env", ForColumns = "environmentId,occurredUtc")]
    public Guid EnvironmentId { get; set; }

    [Column("kind")]
    public int Kind { get; set; }

    [Column("occurredUtc")]
    public DateTime OccurredUtc { get; set; }

    [Column("findingId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? FindingId { get; set; }

    [Column("checkId")]
    [NullSetting(NullSetting = NullSettings.Null)]
    public Guid? CheckId { get; set; }

    [Column("actor")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? Actor { get; set; }

    [Column("detail")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? Detail { get; set; }
}
