using NPoco;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>Package-owned snapshot metadata. State fingerprints are preserved for integrity.</summary>
[TableName(EnvironmentManagerConstants.SnapshotsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SnapshotDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerSnapshots")]
    public Guid Id { get; set; }

    [Column("environmentId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerSnapshots_environmentId_capturedUtc", ForColumns = "environmentId,capturedUtc")]
    public Guid EnvironmentId { get; set; }

    [Column("capturedUtc")]
    public DateTime CapturedUtc { get; set; }

    [Column("schemaVersion")]
    [Length(32)]
    public string SchemaVersion { get; set; } = "1";

    [Column("status")]
    public int Status { get; set; }

    [Column("remoteEnvironmentIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(128)]
    public string? RemoteEnvironmentIdentity { get; set; }

    [Column("umbracoVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? UmbracoVersion { get; set; }

    [Column("packageVersion")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? PackageVersion { get; set; }

    [Column("stateFingerprint")]
    [Length(128)]
    public string StateFingerprint { get; set; } = string.Empty;

    [Column("itemCount")]
    public int ItemCount { get; set; }

    [Column("errorCode")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(64)]
    public string? ErrorCode { get; set; }

    [Column("errorMessage")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(1000)]
    public string? ErrorMessage { get; set; }

    [Column("collectorDurationsJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? CollectorDurationsJson { get; set; }

    /// <summary>The content scope as JSON; null for a snapshot of the schema.</summary>
    [Column("contentScope")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? ContentScope { get; set; }
}

/// <summary>Normalized snapshot items belonging to a snapshot.</summary>
[TableName(EnvironmentManagerConstants.SnapshotItemsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class SnapshotItemDto
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerSnapshotItems")]
    public Guid Id { get; set; }

    [Column("snapshotId")]
    [Index(IndexTypes.NonClustered, Name = "IX_umbfyEnvironmentManagerSnapshotItems_snapshotId", ForColumns = "snapshotId")]
    public Guid SnapshotId { get; set; }

    [Column("kind")]
    public int Kind { get; set; }

    [Column("stableKey")]
    [Length(256)]
    public string StableKey { get; set; } = string.Empty;

    [Column("displayName")]
    [Length(512)]
    public string DisplayName { get; set; } = string.Empty;

    [Column("fingerprint")]
    [Length(128)]
    public string Fingerprint { get; set; } = string.Empty;

    [Column("parentIdentity")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(256)]
    public string? ParentIdentity { get; set; }

    [Column("logicalAlias")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(512)]
    public string? LogicalAlias { get; set; }

    [Column("canonicalData")]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string CanonicalData { get; set; } = string.Empty;

    [Column("attributesJson")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [SpecialDbType(SpecialDbTypes.NVARCHARMAX)]
    public string? AttributesJson { get; set; }
}
