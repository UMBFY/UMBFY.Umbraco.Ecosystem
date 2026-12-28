namespace UMBFY.Umbraco.MediaOrder.Integration;

/// <summary>
/// Soft, optional bridge to Content Guard's "where-used" capability.
/// Media Order packages must not reference the Content Guard project, so usage data is
/// consumed through this abstraction. When no adapter is available the package treats
/// usage as <em>unknown</em> rather than inventing a result.
/// </summary>
public interface IContentGuardUsageAdapter
{
    /// <summary>True when a real usage backend is wired up; Null adapter returns false.</summary>
    bool IsAvailable { get; }

    /// <summary>
    /// Returns the subset of <paramref name="mediaKeys"/> that are potentially unused
    /// (no inbound references). Returns an empty set when usage cannot be determined.
    /// </summary>
    Task<IReadOnlyCollection<Guid>> GetPotentiallyUnusedAsync(
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default);

    /// <summary>Returns the inbound reference count for a single media item, or null when unknown.</summary>
    Task<int?> GetReferenceCountAsync(Guid mediaKey, CancellationToken cancellationToken = default);
}
