using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IConflictDetectionService
{
    /// <summary>
    /// Server-captures current persisted revision as the session baseline for its current resource.
    /// </summary>
    Task<ConflictMutationResult> CaptureBaselineAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Re-resolves latest revision and updates conflict state for every session on the resource.
    /// Does not advance baselines. Includes the actor's other tabs.
    /// </summary>
    Task<IReadOnlyList<SessionConflictChange>> EvaluateRemoteChangeAsync(
        CollaborationResource resource,
        ResourceRevision? knownRevision = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Recalculates conflict for one session after local activity/dirty changes.
    /// Re-resolves latest authoritative revision.
    /// </summary>
    Task<ConflictMutationResult> RecalculateForSessionAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<SessionConflictState?> GetConflictStateAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Explicit safe refresh / successful own-save confirmation for this session only.
    /// Re-resolves latest revision; never trusts a client-supplied revision.
    /// </summary>
    Task<ConflictMutationResult> RefreshBaselineAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Clears baseline/conflict for the session (navigation). Does not claim content is current.
    /// </summary>
    Task<ConflictMutationResult> ClearSessionConflictAsync(
        string connectionId,
        CancellationToken cancellationToken = default);
}

public sealed record SessionConflictState(
    string ConnectionId,
    ResolvedResourcePresence? Resource,
    ConflictState State,
    bool DetectionAvailable,
    string? BaselineRevision,
    string? LatestRevision,
    bool HasUnsavedChanges,
    DateTimeOffset ServerUtc);

public sealed record SessionConflictChange(
    string ConnectionId,
    SessionConflictState State);

public sealed record ConflictMutationResult(
    bool SessionFound,
    bool Accepted,
    string? Error,
    SessionConflictState? State,
    SessionConflictChange? Change)
{
    public static ConflictMutationResult NotFound { get; } =
        new(false, false, null, null, null);

    public static ConflictMutationResult Rejected(string error) =>
        new(true, false, error, null, null);

    public static ConflictMutationResult Ok(SessionConflictState state, SessionConflictChange? change) =>
        new(true, true, null, state, change);
}

public interface IConflictChangePublisher
{
    Task PublishToConnectionAsync(
        string connectionId,
        SessionConflictState state,
        CancellationToken cancellationToken = default);

    Task PublishChangesAsync(
        IReadOnlyList<SessionConflictChange> changes,
        CancellationToken cancellationToken = default);
}
