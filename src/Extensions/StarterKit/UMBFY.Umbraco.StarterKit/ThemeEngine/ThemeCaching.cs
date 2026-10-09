using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Cache identity for published effective themes. Drafts are never cached here.
/// </summary>
public sealed record ThemeCacheKey(string SiteScopeId, string ThemeId, Guid RevisionId, string ColorScheme)
{
    public string ToCacheKey() =>
        $"{ThemeConstants.CacheKeyPrefix}{SiteScopeId}|{ThemeId}|{RevisionId:N}|{ColorScheme}";
}

/// <summary>
/// Process-local + distributed-friendly theme cache invalidation.
/// </summary>
public interface IThemeCacheInvalidator
{
    void InvalidateAll();

    void InvalidateTheme(string themeId);

    void InvalidateSite(string siteScopeId);

    event EventHandler<ThemeCacheInvalidationEventArgs>? Invalidated;
}

public sealed class ThemeCacheInvalidationEventArgs : EventArgs
{
    public ThemeCacheInvalidationEventArgs(string reason, string? themeId, string? siteScopeId)
    {
        Reason = reason;
        ThemeId = themeId;
        SiteScopeId = siteScopeId;
    }

    public string Reason { get; }

    public string? ThemeId { get; }

    public string? SiteScopeId { get; }
}

/// <summary>
/// In-memory effective-theme cache. Never stores drafts.
/// Multi-instance hosts should subscribe to <see cref="IThemeCacheInvalidator.Invalidated"/>
/// (or Umbraco distributed notifications in later phases) to clear peer caches.
/// </summary>
public sealed class ThemeEffectiveCache
{
    private readonly IMemoryCache _cache;
    private readonly ConcurrentDictionary<string, byte> _keys = new(StringComparer.Ordinal);

    public ThemeEffectiveCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryGet(ThemeCacheKey key, out EffectiveTheme? effective)
    {
        if (_cache.TryGetValue(key.ToCacheKey(), out EffectiveTheme? found) && found is not null)
        {
            effective = found;
            return true;
        }

        effective = null;
        return false;
    }

    public void Set(ThemeCacheKey key, EffectiveTheme effective)
    {
        string cacheKey = key.ToCacheKey();
        _keys[cacheKey] = 0;
        _cache.Set(cacheKey, effective, new MemoryCacheEntryOptions
        {
            SlidingExpiration = TimeSpan.FromMinutes(10),
            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1),
        });
    }

    public void ClearAll()
    {
        foreach (string key in _keys.Keys.ToArray())
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }
    }

    public void ClearTheme(string themeId)
    {
        foreach (string key in _keys.Keys.Where(k => k.Contains("|" + themeId + "|", StringComparison.Ordinal)).ToArray())
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }
    }

    public void ClearSite(string siteScopeId)
    {
        string needle = ThemeConstants.CacheKeyPrefix + siteScopeId + "|";
        foreach (string key in _keys.Keys.Where(k => k.StartsWith(needle, StringComparison.Ordinal)).ToArray())
        {
            _cache.Remove(key);
            _keys.TryRemove(key, out _);
        }
    }
}

public sealed class ThemeCacheInvalidator : IThemeCacheInvalidator
{
    private readonly ThemeEffectiveCache _cache;

    public ThemeCacheInvalidator(ThemeEffectiveCache cache)
    {
        _cache = cache;
    }

    public event EventHandler<ThemeCacheInvalidationEventArgs>? Invalidated;

    public void InvalidateAll()
    {
        _cache.ClearAll();
        Invalidated?.Invoke(this, new ThemeCacheInvalidationEventArgs("all", null, null));
    }

    public void InvalidateTheme(string themeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(themeId);
        _cache.ClearTheme(themeId);
        Invalidated?.Invoke(this, new ThemeCacheInvalidationEventArgs("theme", themeId, null));
    }

    public void InvalidateSite(string siteScopeId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        _cache.ClearSite(siteScopeId);
        Invalidated?.Invoke(this, new ThemeCacheInvalidationEventArgs("site", null, siteScopeId));
    }
}
