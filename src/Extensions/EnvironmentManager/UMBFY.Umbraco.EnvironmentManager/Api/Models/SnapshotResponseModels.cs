namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class SnapshotListResponseModel
{
    public required Guid EnvironmentId { get; init; }

    public required IReadOnlyList<SnapshotSummaryResponseModel> Items { get; init; }

    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }
}

public sealed class SnapshotSummaryResponseModel
{
    public required Guid SnapshotId { get; init; }

    public required Guid EnvironmentId { get; init; }

    public required DateTimeOffset CapturedUtc { get; init; }

    public required string Status { get; init; }

    public required string SchemaVersion { get; init; }

    public required string StateFingerprint { get; init; }

    public required int ItemCount { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? PackageVersion { get; init; }

    public string? RemoteEnvironmentIdentity { get; init; }

    public string? ErrorCode { get; init; }
}

public sealed class SnapshotDetailResponseModel
{
    public required Guid SnapshotId { get; init; }

    public required Guid EnvironmentId { get; init; }

    public required DateTimeOffset CapturedUtc { get; init; }

    public required string Status { get; init; }

    public required string SchemaVersion { get; init; }

    public required string StateFingerprint { get; init; }

    public required int ItemCount { get; init; }

    public string? UmbracoVersion { get; init; }

    public string? PackageVersion { get; init; }

    public string? RemoteEnvironmentIdentity { get; init; }

    public string? ErrorCode { get; init; }

    public string? ErrorMessage { get; init; }

    public required IReadOnlyDictionary<string, long> CollectorDurationsMs { get; init; }

    public required IReadOnlyList<SnapshotItemResponseModel> Items { get; init; }
}

public sealed class SnapshotItemResponseModel
{
    public required string Kind { get; init; }

    public required string StableKey { get; init; }

    public required string DisplayName { get; init; }

    public required string Fingerprint { get; init; }

    public string? ParentIdentity { get; init; }

    public string? LogicalAlias { get; init; }

    /// <summary>Canonical JSON. Included for diagnostics; UI may hide by default.</summary>
    public string? CanonicalData { get; init; }
}
