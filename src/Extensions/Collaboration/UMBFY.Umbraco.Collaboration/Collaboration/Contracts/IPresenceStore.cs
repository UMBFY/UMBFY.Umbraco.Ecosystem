using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Ephemeral presence session store. Implementations must be thread-safe.
/// In-memory for single-node; Redis for load-balanced multi-node (COL-08).
/// </summary>
public interface IPresenceStore
{
    /// <summary>COL-00 resource presence lookup (resource-scoped presence is COL-03).</summary>
    Task<PresenceStatus?> GetAsync(PresenceContext context, CancellationToken cancellationToken = default);

    Task UpsertSessionAsync(PresenceSession session, CancellationToken cancellationToken = default);

    Task<PresenceSession?> FindByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PresenceSession>> GetSessionsForUserAsync(string userKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PresenceSession>> GetSessionsForResourceAsync(string resourceKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PresenceSession>> GetAllSessionsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes the session for <paramref name="connectionId"/>. Returns the removed session when found.
    /// </summary>
    Task<PresenceSession?> RemoveByConnectionIdAsync(string connectionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Removes sessions whose <see cref="PresenceSession.LastSeenAt"/> is older than the expiry threshold.
    /// Returns the removed sessions.
    /// </summary>
    Task<IReadOnlyList<PresenceSession>> RemoveExpiredAsync(
        DateTimeOffset utcNow,
        TimeSpan sessionExpiresAfter,
        CancellationToken cancellationToken = default);
}
