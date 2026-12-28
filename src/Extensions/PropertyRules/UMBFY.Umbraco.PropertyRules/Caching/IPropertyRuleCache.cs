using UMBFY.Umbraco.PropertyRules.Domain.Rules;

namespace UMBFY.Umbraco.PropertyRules.Caching;

/// <summary>
/// Caches each content type's rule set so an editor keystroke never reaches the database.
/// Invalidation is per content type: saving a rule on one Document Type does not evict
/// every other type's rules.
/// </summary>
public interface IPropertyRuleCache
{
    /// <summary>
    /// Returns the cached rule set for a content type, populating it from
    /// <paramref name="factory"/> on a miss.
    /// </summary>
    Task<IReadOnlyList<PropertyRule>> GetOrAddAsync(
        Guid contentTypeKey,
        Func<CancellationToken, Task<IReadOnlyList<PropertyRule>>> factory,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Evicts one content type locally and tells every other server in the cluster to do
    /// the same.
    /// </summary>
    void Invalidate(Guid contentTypeKey);

    /// <summary>Evicts every content type locally and across the cluster.</summary>
    void InvalidateAll();

    /// <summary>Evicts one content type on this server only. Called by the cache refresher.</summary>
    void InvalidateLocal(Guid contentTypeKey);

    /// <summary>Evicts everything on this server only. Called by the cache refresher.</summary>
    void InvalidateAllLocal();
}
