namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Publishes resource-scoped presence snapshots and meaningful enter/leave changes.
/// </summary>
public interface IResourcePresenceChangePublisher
{
    Task PublishSnapshotAsync(
        string connectionId,
        ResourcePresenceSnapshot snapshot,
        CancellationToken cancellationToken = default);

    Task PublishChangeAsync(
        ResourcePresenceChange change,
        CancellationToken cancellationToken = default);
}
