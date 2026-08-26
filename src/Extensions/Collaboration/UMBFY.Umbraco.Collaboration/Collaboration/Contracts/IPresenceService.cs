using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Presence business boundary. Hub/transport adapters must stay thin and call this service.
/// </summary>
public interface IPresenceService
{
    /// <summary>COL-00 stub for resource-scoped status (COL-03).</summary>
    Task<PresenceStatus?> GetCurrentAsync(CancellationToken cancellationToken = default);

    Task<PresenceMutationResult> RegisterSessionAsync(
        CollaborationConnectionContext connection,
        CancellationToken cancellationToken = default);

    Task<PresenceMutationResult> HeartbeatAsync(
        string connectionId,
        bool isActive,
        CancellationToken cancellationToken = default);

    Task<PresenceMutationResult> MarkActivityAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<PresenceMutationResult> DisconnectSessionAsync(
        string connectionId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UserPresence>> GetOnlineUsersAsync(CancellationToken cancellationToken = default);

    Task<UserPresence?> GetUserPresenceAsync(string userKey, CancellationToken cancellationToken = default);

    Task<PresenceExpiryResult> ExpireStaleSessionsAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Result of a presence mutation. <see cref="Change"/> is set only for meaningful state transitions.
/// </summary>
public sealed record PresenceMutationResult(
    UserPresence? Presence,
    PresenceChange? Change,
    bool SessionFound)
{
    public static PresenceMutationResult NotFound { get; } = new(null, null, false);

    public static PresenceMutationResult Unchanged(UserPresence presence) =>
        new(presence, null, true);

    public static PresenceMutationResult Changed(UserPresence presence, PresenceChange change) =>
        new(presence, change, true);

    public static PresenceMutationResult Offline(PresenceChange change) =>
        new(change.Presence, change, true);
}

/// <summary>
/// Stale-session expiry outcome including removed sessions for resource leave fan-out (COL-03).
/// </summary>
public sealed record PresenceExpiryResult(
    IReadOnlyList<PresenceChange> Changes,
    IReadOnlyList<PresenceSession> RemovedSessions);
