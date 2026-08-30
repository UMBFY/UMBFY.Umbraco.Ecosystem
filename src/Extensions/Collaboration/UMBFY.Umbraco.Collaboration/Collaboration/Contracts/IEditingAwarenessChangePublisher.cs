namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface IEditingAwarenessChangePublisher
{
    Task PublishSnapshotAsync(
        string connectionId,
        ResourceAwarenessSnapshot snapshot,
        CancellationToken cancellationToken = default);

    Task PublishChangeAsync(
        ResourceActivityChange change,
        CancellationToken cancellationToken = default);
}
