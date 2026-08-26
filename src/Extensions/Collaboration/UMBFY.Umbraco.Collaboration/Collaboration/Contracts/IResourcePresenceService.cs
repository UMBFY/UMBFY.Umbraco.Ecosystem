using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IResourcePresenceService
{
    Task<ResourcePresenceMutationResult> SetSessionResourceAsync(
        string connectionId,
        ResourcePresenceClaim claim,
        CancellationToken cancellationToken = default);

    Task<ResourcePresenceMutationResult> ClearSessionResourceAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ResourcePresenceUser>> GetUsersForResourceAsync(
        string resourceKey,
        CancellationToken cancellationToken = default);

    Task<ResourcePresenceSnapshot> GetResourcePresenceSnapshotAsync(
        string resourceKey,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Builds leave events for sessions removed by disconnect/expiry.
    /// </summary>
    IReadOnlyList<ResourcePresenceChange> CreateLeaveChanges(IEnumerable<PresenceSession> removedSessions);
}

public sealed record ResourcePresenceUser(
    CollaborationUser User,
    ResolvedResourcePresence Resource,
    int SessionCount);

public sealed record ResourcePresenceSnapshot(
    ResolvedResourcePresence Resource,
    IReadOnlyList<ResourcePresenceUser> Users,
    DateTimeOffset ServerUtc);

public enum ResourcePresenceChangeKind
{
    UserEnteredResource,
    UserLeftResource,
}

public sealed record ResourcePresenceChange(
    ResourcePresenceChangeKind Kind,
    ResolvedResourcePresence Resource,
    CollaborationUser User,
    IReadOnlyList<ResourcePresenceUser> UsersOnResource);

public sealed record ResourcePresenceMutationResult(
    bool SessionFound,
    bool Accepted,
    string? Error,
    IReadOnlyList<ResourcePresenceChange> Changes,
    ResourcePresenceSnapshot? Snapshot)
{
    public static ResourcePresenceMutationResult NotFound { get; } =
        new(false, false, null, Array.Empty<ResourcePresenceChange>(), null);

    public static ResourcePresenceMutationResult Rejected(string error) =>
        new(true, false, error, Array.Empty<ResourcePresenceChange>(), null);

    public static ResourcePresenceMutationResult Ok(
        IReadOnlyList<ResourcePresenceChange> changes,
        ResourcePresenceSnapshot? snapshot) =>
        new(true, true, null, changes, snapshot);
}
