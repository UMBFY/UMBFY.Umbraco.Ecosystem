using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentDriftService
{
    Task<EnvironmentBaseline?> GetBaselineAsync(Guid environmentId, CancellationToken cancellationToken = default);

    Task<EnvironmentBaseline> SetBaselineAsync(
        Guid environmentId,
        Guid snapshotId,
        string? reason = null,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BaselineHistoryEntry>> GetBaselineHistoryAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DriftCheck> CheckDriftAsync(
        Guid environmentId,
        Guid? currentSnapshotId = null,
        bool captureFreshSnapshot = true,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<DriftSummary> GetSummaryAsync(Guid environmentId, CancellationToken cancellationToken = default);

    Task<DriftCheck?> GetCheckAsync(Guid checkId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriftCheck>> ListChecksAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DriftFinding?> GetFindingAsync(Guid findingId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriftFinding>> ListFindingsAsync(
        Guid environmentId,
        DriftFindingStatus? status = null,
        DriftSeverity? severity = null,
        SnapshotItemKind? kind = null,
        string? differenceState = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DriftFinding> AcknowledgeFindingAsync(
        Guid findingId,
        string? note = null,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriftEvent>> ListEventsAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}
