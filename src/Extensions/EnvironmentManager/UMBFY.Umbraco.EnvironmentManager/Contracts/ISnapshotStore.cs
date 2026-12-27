using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Persists and retrieves environment snapshots.</summary>
public interface ISnapshotStore
{
    Task<EnvironmentSnapshot> SaveAsync(EnvironmentSnapshot snapshot, CancellationToken cancellationToken = default);

    Task<EnvironmentSnapshot?> GetByIdAsync(Guid environmentId, Guid snapshotId, CancellationToken cancellationToken = default);

    /// <summary>ENV-05: resolve a snapshot by id when the caller does not have environmentId.</summary>
    Task<EnvironmentSnapshot?> GetBySnapshotIdAsync(Guid snapshotId, CancellationToken cancellationToken = default);

    /// <summary>The latest one that holds schema only.</summary>
    Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(Guid environmentId, CancellationToken cancellationToken = default);

    /// <summary>The latest one with exactly this scope.</summary>
    Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(Guid environmentId, ContentScope? scope, CancellationToken cancellationToken);

    Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default);
}

public sealed record SnapshotListEntry(
    Guid SnapshotId,
    Guid EnvironmentId,
    DateTimeOffset CapturedUtc,
    SnapshotCaptureStatus Status,
    string SchemaVersion,
    string StateFingerprint,
    int ItemCount,
    string? UmbracoVersion,
    string? PackageVersion,
    string? RemoteEnvironmentIdentity,
    string? ErrorCode);
