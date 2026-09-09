namespace UMBFY.Umbraco.ContentGuard.WhereUsed;

public interface IWhereUsedSourceResolver
{
    /// <summary>
    /// Resolves content and media metadata for the given keys in batch.
    /// Keys that cannot be found are returned as <see cref="WhereUsedSourceState.Missing"/>.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, WhereUsedSourceMetadata>> ResolveAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default);

    Task<(bool Exists, WhereUsedSourceKind? Kind)> TryResolveTargetKindAsync(
        Guid targetKey,
        WhereUsedSourceKind expectedKind,
        CancellationToken cancellationToken = default);
}
