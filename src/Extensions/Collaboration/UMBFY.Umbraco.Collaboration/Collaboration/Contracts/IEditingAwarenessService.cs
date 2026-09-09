using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IEditingAwarenessService
{
    /// <summary>
    /// Returns the session's current resource activity when a resource is attached; otherwise null.
    /// </summary>
    ResourceActivity? TryGetSessionActivity(string connectionId);

    Task<EditingAwarenessMutationResult> SetActivityAsync(
        string connectionId,
        ResourceActivity activity,
        CancellationToken cancellationToken = default);

    Task<EditingAwarenessMutationResult> ClearActivityAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<ResourceAwarenessSnapshot> GetResourceAwarenessAsync(
        string resourceKey,
        CancellationToken cancellationToken = default);

    IReadOnlyList<ResourceActivityChange> CreateActivityClearChanges(IEnumerable<PresenceSession> removedSessions);

    /// <summary>
    /// Computes activity fan-out for a connection that is about to leave (before session removal).
    /// </summary>
    IReadOnlyList<ResourceActivityChange> PreviewLeaveChanges(string connectionId);

    /// <summary>
    /// Computes activity fan-out when a connection is about to change or clear its resource.
    /// No-op when <paramref name="nextResourceKey"/> matches the current resource.
    /// </summary>
    IReadOnlyList<ResourceActivityChange> PreviewResourceTransition(
        string connectionId,
        string? nextResourceKey);
}

public sealed record ResourceCollaborator(
    CollaborationUser User,
    ResourceActivity Activity,
    bool HasUnsavedChanges,
    int SessionCount,
    string Status = "Online");

public sealed record ResourceAwarenessSnapshot(
    ResolvedResourcePresence Resource,
    IReadOnlyList<ResourceCollaborator> Collaborators,
    DateTimeOffset ServerUtc);

public enum ResourceActivityChangeKind
{
    ActivityChanged,
    ActivityCleared,
}

public sealed record ResourceActivityChange(
    ResourceActivityChangeKind Kind,
    ResolvedResourcePresence Resource,
    CollaborationUser User,
    ResourceActivity Activity,
    bool HasUnsavedChanges,
    IReadOnlyList<ResourceCollaborator> Collaborators);

public sealed record EditingAwarenessMutationResult(
    bool SessionFound,
    bool Accepted,
    string? Error,
    ResourceActivityChange? Change,
    ResourceAwarenessSnapshot? Snapshot)
{
    public static EditingAwarenessMutationResult NotFound { get; } =
        new(false, false, null, null, null);

    public static EditingAwarenessMutationResult Rejected(string error) =>
        new(true, false, error, null, null);

    public static EditingAwarenessMutationResult Ok(
        ResourceActivityChange? change,
        ResourceAwarenessSnapshot? snapshot) =>
        new(true, true, null, change, snapshot);
}
