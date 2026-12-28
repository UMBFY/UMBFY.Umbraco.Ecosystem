namespace UMBFY.Umbraco.MediaOrder.Integration;

/// <summary>
/// Default usage adapter used when Content Guard is not installed or integration is disabled.
/// Reports that usage is unknown; callers must not treat an empty result as "unused".
/// </summary>
public sealed class NullContentGuardUsageAdapter : IContentGuardUsageAdapter
{
    public bool IsAvailable => false;

    public Task<IReadOnlyCollection<Guid>> GetPotentiallyUnusedAsync(
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Guid>>([]);

    public Task<int?> GetReferenceCountAsync(Guid mediaKey, CancellationToken cancellationToken = default) =>
        Task.FromResult<int?>(null);
}
