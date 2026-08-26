using UMBFY.Umbraco.Collaboration.Presence;

namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Publishes presence snapshots and meaningful state changes to connected clients.
/// Implementations may use SignalR; SignalR types must not leak through this contract.
/// </summary>
public interface IPresenceChangePublisher
{
    Task PublishSnapshotAsync(
        string connectionId,
        IReadOnlyList<UserPresence> snapshot,
        CancellationToken cancellationToken = default);

    Task PublishChangeAsync(PresenceChange change, CancellationToken cancellationToken = default);
}
