using Microsoft.Extensions.Options;
using UMBFY.Umbraco.PropertyRules.Configuration;
using UMBFY.Umbraco.PropertyRules.Domain.Rules;
using UMBFY.Umbraco.PropertyRules.Internal;
using Umbraco.Cms.Core.Cache;

namespace UMBFY.Umbraco.PropertyRules.Caching;

/// <summary>
/// Rule cache over Umbraco's runtime cache, with cluster-wide invalidation through
/// <see cref="PropertyRulesCacheRefresher"/>.
/// </summary>
public sealed class PropertyRuleCache : IPropertyRuleCache
{
    private const string KeyPrefix = "umbfy.propertyrules.rules.";

    private readonly IAppPolicyCache _runtimeCache;
    private readonly DistributedCache _distributedCache;
    private readonly IOptionsMonitor<PropertyRulesOptions> _options;

    /// <summary>Tracks which content types this server has cached, so "evict all" is exact.</summary>
    private readonly HashSet<Guid> _cachedKeys = [];
    private readonly Lock _cachedKeysLock = new();

    /// <summary>Creates the cache.</summary>
    public PropertyRuleCache(
        AppCaches appCaches,
        DistributedCache distributedCache,
        IOptionsMonitor<PropertyRulesOptions> options)
    {
        Guard.NotNull(appCaches);
        _runtimeCache = appCaches.RuntimeCache;
        _distributedCache = Guard.NotNull(distributedCache);
        _options = Guard.NotNull(options);
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<PropertyRule>> GetOrAddAsync(
        Guid contentTypeKey,
        Func<CancellationToken, Task<IReadOnlyList<PropertyRule>>> factory,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(factory);
        cancellationToken.ThrowIfCancellationRequested();

        string key = CacheKey(contentTypeKey);

        if (_runtimeCache.Get(key) is IReadOnlyList<PropertyRule> cached)
        {
            return cached;
        }

        IReadOnlyList<PropertyRule> rules = await factory(cancellationToken).ConfigureAwait(false);

        // Insert outside the cache's own factory delegate: IAppPolicyCache's GetCacheItem is
        // synchronous, and blocking on an async database read inside it would hold the
        // cache lock for the duration of the query.
        _runtimeCache.Insert(
            key,
            () => rules,
            _options.CurrentValue.CacheDuration,
            isSliding: false);

        lock (_cachedKeysLock)
        {
            _cachedKeys.Add(contentTypeKey);
        }

        return rules;
    }

    /// <inheritdoc />
    public void Invalidate(Guid contentTypeKey)
    {
        InvalidateLocal(contentTypeKey);
        _distributedCache.RefreshByPayload(
            PropertyRulesCacheRefresher.UniqueId,
            new[] { new PropertyRulesCachePayload { ContentTypeKey = contentTypeKey } });
    }

    /// <inheritdoc />
    public void InvalidateAll()
    {
        InvalidateAllLocal();
        _distributedCache.RefreshByPayload(
            PropertyRulesCacheRefresher.UniqueId,
            new[] { new PropertyRulesCachePayload { ContentTypeKey = null } });
    }

    /// <inheritdoc />
    public void InvalidateLocal(Guid contentTypeKey)
    {
        _runtimeCache.Clear(CacheKey(contentTypeKey));

        lock (_cachedKeysLock)
        {
            _cachedKeys.Remove(contentTypeKey);
        }
    }

    /// <inheritdoc />
    public void InvalidateAllLocal()
    {
        Guid[] keys;
        lock (_cachedKeysLock)
        {
            keys = _cachedKeys.ToArray();
            _cachedKeys.Clear();
        }

        foreach (Guid key in keys)
        {
            _runtimeCache.Clear(CacheKey(key));
        }

        // Belt and braces: a server that joined after another cached a type would not have
        // it in _cachedKeys, so also clear by prefix.
        _runtimeCache.ClearByKey(KeyPrefix);
    }

    private static string CacheKey(Guid contentTypeKey) =>
        KeyPrefix + contentTypeKey.ToString("N");
}
