using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IDriftStore
{
    Task<EnvironmentBaseline?> GetBaselineAsync(Guid environmentId, CancellationToken cancellationToken = default);

    Task SaveBaselineAsync(
        EnvironmentBaseline baseline,
        BaselineHistoryEntry historyEntry,
        BaselineHistoryEntry? supersededPrevious,
        DriftEvent baselineEvent,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BaselineHistoryEntry>> ListBaselineHistoryAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DriftCheck> SaveCheckAsync(
        DriftCheck check,
        IReadOnlyList<DriftFinding> upsertFindings,
        IReadOnlyList<DriftFinding> resolveFindings,
        IReadOnlyList<DriftEvent> events,
        CancellationToken cancellationToken = default);

    Task<DriftCheck?> GetCheckAsync(Guid checkId, CancellationToken cancellationToken = default);

    Task<DriftCheck?> GetLatestCheckAsync(Guid environmentId, CancellationToken cancellationToken = default);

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
        string? kind = null,
        string? differenceState = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<int> CountFindingsAsync(
        Guid environmentId,
        DriftFindingStatus? status = null,
        DriftSeverity? severity = null,
        string? kind = null,
        string? differenceState = null,
        string? search = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriftFinding>> ListOpenFindingsAsync(
        Guid environmentId,
        Guid baselineLineageId,
        CancellationToken cancellationToken = default);

    Task<DriftFinding?> FindLatestBySignatureAsync(
        Guid environmentId,
        string signature,
        CancellationToken cancellationToken = default);

    Task<DriftFinding> AcknowledgeFindingAsync(
        DriftFinding finding,
        DriftEvent acknowledgeEvent,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DriftEvent>> ListEventsAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task ResolveFindingsForBaselineChangeAsync(
        Guid environmentId,
        IReadOnlyList<DriftFinding> findings,
        IReadOnlyList<DriftEvent> events,
        CancellationToken cancellationToken = default);

    Task<bool> IsSnapshotReferencedAsync(Guid snapshotId, CancellationToken cancellationToken = default);
}
