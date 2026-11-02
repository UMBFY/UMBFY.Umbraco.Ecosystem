using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>Orchestrates read-only snapshot capture for a registered environment.</summary>
public interface ISnapshotCaptureService
{
    Task<EnvironmentSnapshot> CaptureAsync(Guid environmentId, string? actor = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds a read-only snapshot of the current local Umbraco installation without persistence.
    /// Used by the remote protocol GET /snapshot endpoint.
    /// </summary>
    Task<EnvironmentSnapshot> BuildLocalInstallSnapshotAsync(CancellationToken cancellationToken = default);

    Task<EnvironmentSnapshot?> GetAsync(Guid environmentId, Guid snapshotId, CancellationToken cancellationToken = default);

    Task<EnvironmentSnapshot?> GetLatestAsync(Guid environmentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default);
}
