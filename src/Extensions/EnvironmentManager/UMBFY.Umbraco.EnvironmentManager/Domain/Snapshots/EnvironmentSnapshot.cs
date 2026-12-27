using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Point-in-time normalized representation of an environment.
/// Capture timestamps and snapshot IDs must not contaminate <see cref="StateFingerprint"/>.
/// </summary>
public sealed class EnvironmentSnapshot
{
    public EnvironmentSnapshot(
        Guid snapshotId,
        Guid environmentId,
        DateTimeOffset capturedUtc,
        string schemaVersion,
        IEnumerable<SnapshotItem> items,
        SnapshotCaptureStatus status = SnapshotCaptureStatus.Completed,
        string? remoteEnvironmentIdentity = null,
        string? umbracoVersion = null,
        string? packageVersion = null,
        string? stateFingerprint = null,
        string? errorCode = null,
        string? errorMessage = null,
        IReadOnlyDictionary<string, long>? collectorDurationsMs = null,
        ContentScope? scope = null)
    {
        if (snapshotId == Guid.Empty)
        {
            throw new ArgumentException("Snapshot identity must be a non-empty GUID.", nameof(snapshotId));
        }

        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        SnapshotId = snapshotId;
        Scope = scope;
        EnvironmentId = environmentId;
        CapturedUtc = capturedUtc;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        Status = status;
        RemoteEnvironmentIdentity = string.IsNullOrWhiteSpace(remoteEnvironmentIdentity)
            ? null
            : remoteEnvironmentIdentity.Trim();
        UmbracoVersion = string.IsNullOrWhiteSpace(umbracoVersion) ? null : umbracoVersion.Trim();
        PackageVersion = string.IsNullOrWhiteSpace(packageVersion) ? null : packageVersion.Trim();
        ErrorCode = string.IsNullOrWhiteSpace(errorCode) ? null : errorCode.Trim();
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim();
        CollectorDurationsMs = collectorDurationsMs is null
            ? new Dictionary<string, long>(StringComparer.Ordinal)
            : new Dictionary<string, long>(collectorDurationsMs, StringComparer.Ordinal);

        Items = (items ?? throw new ArgumentNullException(nameof(items))).ToArray();

        var duplicates = Items
            .GroupBy(i => (i.Kind, i.StableKey), EqualityComparer<(SnapshotItemKind, string)>.Default)
            .Where(g => g.Count() > 1)
            .Select(g => $"{g.Key.Item1}:{g.Key.Item2}")
            .ToArray();

        if (duplicates.Length > 0)
        {
            throw new ArgumentException(
                "Snapshot items must be unique by kind + stable key. Duplicates: " + string.Join(", ", duplicates),
                nameof(items));
        }

        StateFingerprint = string.IsNullOrWhiteSpace(stateFingerprint)
            ? SnapshotFingerprint.ComputeSnapshotFingerprint(SchemaVersion, Items)
            : stateFingerprint.Trim();
    }

    public Guid SnapshotId { get; }

    public Guid EnvironmentId { get; }

    /// <summary>The content and media it holds besides the schema; null when it holds schema only.</summary>
    public ContentScope? Scope { get; }

    public DateTimeOffset CapturedUtc { get; }

    public string SchemaVersion { get; }

    public SnapshotCaptureStatus Status { get; }

    public string? RemoteEnvironmentIdentity { get; }

    public string? UmbracoVersion { get; }

    public string? PackageVersion { get; }

    public IReadOnlyList<SnapshotItem> Items { get; }

    public int ItemCount => Items.Count;

    /// <summary>
    /// Deterministic fingerprint of logical environment state.
    /// Independent of snapshot id and capture timestamps.
    /// </summary>
    public string StateFingerprint { get; }

    public string? ErrorCode { get; }

    public string? ErrorMessage { get; }

    public IReadOnlyDictionary<string, long> CollectorDurationsMs { get; }

    public bool IsSuccessful => Status == SnapshotCaptureStatus.Completed;
}
