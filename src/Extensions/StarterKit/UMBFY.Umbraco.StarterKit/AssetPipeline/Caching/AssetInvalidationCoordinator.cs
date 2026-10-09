using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Cache;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Local + distributed invalidation for active asset references and effective theme caches.
/// </summary>
public sealed class AssetInvalidationCoordinator : IAssetInvalidationCoordinator
{
    private readonly IThemeCacheInvalidator _themeCache;
    private readonly ThemeAssetManifestService _manifestService;
    private readonly IServiceProvider _services;
    private readonly AssetPipelineDiagnostics _diagnostics;
    private readonly ILogger<AssetInvalidationCoordinator> _logger;

    public AssetInvalidationCoordinator(
        IThemeCacheInvalidator themeCache,
        ThemeAssetManifestService manifestService,
        IServiceProvider services,
        AssetPipelineDiagnostics diagnostics,
        ILogger<AssetInvalidationCoordinator> logger)
    {
        _themeCache = themeCache;
        _manifestService = manifestService;
        _services = services;
        _diagnostics = diagnostics;
        _logger = logger;
    }

    public void InvalidateLocal(string? siteScopeId, string? themeId)
    {
        if (siteScopeId is not null)
        {
            _themeCache.InvalidateSite(siteScopeId);
        }
        else if (themeId is not null)
        {
            _themeCache.InvalidateTheme(themeId);
        }
        else
        {
            _themeCache.InvalidateAll();
        }

        _manifestService.InvalidateLocal(siteScopeId, themeId);
    }

    public void NotifyDistributed(ThemeAssetInvalidationPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        InvalidateLocal(payload.SiteScopeId, payload.ThemeId);

        DistributedCache? distributedCache = _services.GetService<DistributedCache>();
        if (distributedCache is null)
        {
            _logger.LogDebug(
                "Distributed cache unavailable; local invalidation only ({Reason})",
                payload.Reason);
            return;
        }

        try
        {
            distributedCache.RefreshByPayload(
                ThemeAssetCacheRefresher.UniqueId,
                new[] { payload });
            _diagnostics.RecordCrossNodeInvalidation();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to publish distributed asset invalidation; local cache cleared");
        }
    }
}
