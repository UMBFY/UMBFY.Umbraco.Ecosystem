using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Serialization;
using Umbraco.Cms.Core.Sync;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Umbraco distributed cache refresher for theme asset active-reference invalidation.
/// </summary>
public sealed class ThemeAssetCacheRefresher
    : PayloadCacheRefresherBase<ThemeAssetCacheRefresherNotification, ThemeAssetInvalidationPayload>
{
    public static readonly Guid UniqueId = new("a4b8c2d1-9e7f-4c3a-8b1d-6f5e4d3c2b1a");

    private readonly IThemeCacheInvalidator _themeCache;
    private readonly ThemeAssetManifestService? _manifestService;
    private readonly AssetPipelineDiagnostics _diagnostics;

    public ThemeAssetCacheRefresher(
        AppCaches appCaches,
        IJsonSerializer serializer,
        IEventAggregator eventAggregator,
        ICacheRefresherNotificationFactory factory,
        IThemeCacheInvalidator themeCache,
        AssetPipelineDiagnostics diagnostics,
        ThemeAssetManifestService? manifestService = null)
        : base(appCaches, serializer, eventAggregator, factory)
    {
        _themeCache = themeCache;
        _diagnostics = diagnostics;
        _manifestService = manifestService;
    }

    public override Guid RefresherUniqueId => UniqueId;

    public override string Name => "UMBFY Starter Kit Theme Asset Cache Refresher";

    public override void Refresh(ThemeAssetInvalidationPayload[] payloads)
    {
        ArgumentNullException.ThrowIfNull(payloads);
        foreach (ThemeAssetInvalidationPayload payload in payloads)
        {
            if (payload.SiteScopeId is not null)
            {
                _themeCache.InvalidateSite(payload.SiteScopeId);
            }
            else if (payload.ThemeId is not null)
            {
                _themeCache.InvalidateTheme(payload.ThemeId);
            }
            else
            {
                _themeCache.InvalidateAll();
            }

            _manifestService?.InvalidateLocal(payload.SiteScopeId, payload.ThemeId);
            _diagnostics.RecordCrossNodeInvalidation();
        }

        base.Refresh(payloads);
    }
}

public sealed class ThemeAssetCacheRefresherNotification : CacheRefresherNotification
{
    public ThemeAssetCacheRefresherNotification(object messageObject, MessageType messageType)
        : base(messageObject, messageType)
    {
    }
}
