using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Services.Changes;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Sync;
using Umbraco.Cms.Core.Web;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Web;

/// <summary>
/// Output caching for pages rendered by the UMBFY page controllers. Anonymous GET/HEAD requests only;
/// never preview, signed-in visitors, responses that set cookies, or pages with a contact form.
/// Cached pages are evicted on every server when content, media, domains or themes change — only the
/// changed website's pages when the change belongs to one site.
/// </summary>
public sealed class UmbfyOutputCachePolicy : IOutputCachePolicy
{
    public const string Tag = "umbfy-pages";

    /// <summary>Tag of one website's cached pages.</summary>
    public static string SiteTag(Guid homeKey) => "umbfy-site:" + homeKey.ToString("N");

    private readonly IOptionsMonitor<StarterKitOptions> _options;

    private readonly IViewComponentDescriptorCollectionProvider? _viewComponents;

    public UmbfyOutputCachePolicy(IOptionsMonitor<StarterKitOptions> options, IViewComponentDescriptorCollectionProvider? viewComponents = null)
    {
        _options = options;
        _viewComponents = viewComponents;
    }

    ValueTask IOutputCachePolicy.CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        StarterKitOutputCacheOptions options = _options.CurrentValue.OutputCache;
        if (!options.Enabled || !IsUmbfyPage(context.HttpContext))
        {
            return ValueTask.CompletedTask;
        }

        // The independent publication store does not participate in Starter Kit's content cache eviction.
        // Do not serve a previously cached empty/stale page or store visitor-specific form tokens.
        bool cacheable = !InqivoFormIntegration.IsAvailable(_viewComponents) && IsCacheableRequest(context.HttpContext.Request, options) &&
                         context.HttpContext.User.Identity?.IsAuthenticated != true &&
                         !InPreview(context.HttpContext) &&
                         !context.HttpContext.Request.Query.ContainsKey(Themes.ThemePreviewStore.QueryKey);

        context.EnableOutputCaching = true;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = true;
        context.ResponseExpirationTimeSpan = TimeSpan.FromSeconds(Math.Clamp(options.DurationSeconds, 1, 86_400));
        context.Tags.Add(Tag);
        if (SiteOf(context.HttpContext) is { } home)
        {
            context.Tags.Add(SiteTag(home));
        }

        context.CacheVaryByRules.VaryByHost = true;
        context.CacheVaryByRules.QueryKeys = "*";
        return ValueTask.CompletedTask;
    }

    ValueTask IOutputCachePolicy.ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation) =>
        ValueTask.CompletedTask;

    ValueTask IOutputCachePolicy.ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        if (!context.EnableOutputCaching || !context.AllowCacheStorage)
        {
            return ValueTask.CompletedTask;
        }

        HttpResponse response = context.HttpContext.Response;
        if (response.StatusCode != StatusCodes.Status200OK ||
            !StringValues.IsNullOrEmpty(response.Headers.SetCookie) ||
            context.HttpContext.User.Identity?.IsAuthenticated == true)
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }

    /// <summary>Prevents the current response from being stored (per-visitor content such as antiforgery tokens).</summary>
    public static void DoNotStore(HttpContext http)
    {
        if (http.Features.Get<IOutputCacheFeature>() is { } feature)
        {
            feature.Context.AllowCacheStorage = false;
        }
    }

    internal static bool IsCacheableRequest(HttpRequest request, StarterKitOutputCacheOptions options)
    {
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
        {
            return false;
        }

        if (!StringValues.IsNullOrEmpty(request.Headers.Authorization))
        {
            return false;
        }

        foreach (string name in request.Cookies.Keys)
        {
            if (IsBypassCookie(name, options))
            {
                return false;
            }
        }

        return true;
    }

    internal static bool IsBypassCookie(string name, StarterKitOutputCacheOptions options)
    {
        // Members (ASP.NET Core Identity), Umbraco preview, plus anything the site configures.
        if (name.StartsWith(".AspNetCore.Identity.", StringComparison.Ordinal) ||
            string.Equals(name, "UMB_PREVIEW", StringComparison.Ordinal))
        {
            return true;
        }

        foreach (string prefix in options.BypassCookies)
        {
            if (!string.IsNullOrEmpty(prefix) && name.StartsWith(prefix, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsUmbfyPage(HttpContext http) =>
        http.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action &&
        typeof(UmbfyPageControllerBase).IsAssignableFrom(action.ControllerTypeInfo);

    private static Guid? SiteOf(HttpContext http)
    {
        try
        {
            return http.RequestServices.GetService<IUmbracoContextAccessor>() is { } accessor &&
                   accessor.TryGetUmbracoContext(out IUmbracoContext? umbraco) &&
                   umbraco.PublishedRequest?.PublishedContent is { } page
                ? UmbfySiteSettingsService.HomeOf(page).Key
                : null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static bool InPreview(HttpContext http) =>
        http.RequestServices.GetService<IUmbracoContextAccessor>() is { } accessor &&
        accessor.TryGetUmbracoContext(out IUmbracoContext? umbraco) &&
        umbraco.InPreviewMode;
}

/// <summary>Evicts cached UMBFY pages when anything they render changes (runs on every server).</summary>
public sealed class UmbfyOutputCacheEvictionHandler :
    INotificationAsyncHandler<ContentCacheRefresherNotification>,
    INotificationAsyncHandler<MediaCacheRefresherNotification>,
    INotificationAsyncHandler<DomainCacheRefresherNotification>,
    INotificationAsyncHandler<ContentTypeCacheRefresherNotification>,
    INotificationAsyncHandler<DataTypeCacheRefresherNotification>,
    INotificationAsyncHandler<DictionaryCacheRefresherNotification>
{
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyOutputCacheEvictionHandler> _logger;

    public UmbfyOutputCacheEvictionHandler(IServiceProvider services, ILogger<UmbfyOutputCacheEvictionHandler> logger)
    {
        _services = services;
        _logger = logger;
    }

    public async Task HandleAsync(ContentCacheRefresherNotification notification, CancellationToken cancellationToken)
    {
        IReadOnlyCollection<Guid>? sites = notification.MessageType == MessageType.RefreshByPayload &&
                                           notification.MessageObject is ContentCacheRefresher.JsonPayload[] payloads
            ? SitesAffected(payloads)
            : null;
        if (sites is null)
        {
            await EvictAsync(cancellationToken).ConfigureAwait(false);
            return;
        }

        foreach (Guid home in sites)
        {
            await EvictAsync(cancellationToken, UmbfyOutputCachePolicy.SiteTag(home)).ConfigureAwait(false);
        }
    }

    public Task HandleAsync(MediaCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DomainCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(ContentTypeCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DataTypeCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DictionaryCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);


    /// <summary>
    /// The websites a content change belongs to, or null when every site must be evicted: structural
    /// changes (moves, deletes, branch publishes), Website Settings and Global Defaults, or anything
    /// outside a UMBFY site. Within a site pages link to each other (menus, listings, footer), so the
    /// whole site is evicted.
    /// </summary>
    /// <remarks>
    /// Runs inside Umbraco's cache refresh, so it only reads the in-memory navigation structure:
    /// loading content here could wait on a database lock held by the operation being refreshed.
    /// </remarks>
    internal IReadOnlyCollection<Guid>? SitesAffected(IEnumerable<ContentCacheRefresher.JsonPayload> payloads)
    {
        if (_services.GetService<IDocumentNavigationQueryService>() is not { } navigation ||
            !navigation.TryGetRootKeysOfType(SiteBuilderAliases.HomeDocumentType, out IEnumerable<Guid> homeKeys))
        {
            return null;
        }

        HashSet<Guid> homes = [.. homeKeys];
        HashSet<Guid> sites = [];
        try
        {
            foreach (ContentCacheRefresher.JsonPayload payload in payloads)
            {
                if (payload.ChangeTypes.HasFlag(TreeChangeTypes.RefreshAll) ||
                    payload.ChangeTypes.HasFlag(TreeChangeTypes.RefreshBranch) ||
                    payload.ChangeTypes.HasFlag(TreeChangeTypes.Remove) ||
                    payload.Key is not { } key)
                {
                    return null;
                }

                if (homes.Contains(key))
                {
                    sites.Add(key);
                    continue;
                }

                Guid home = navigation.TryGetAncestorsKeysOfType(key, SiteBuilderAliases.HomeDocumentType, out IEnumerable<Guid> ancestors)
                    ? ancestors.FirstOrDefault()
                    : Guid.Empty;
                if (home == Guid.Empty)
                {
                    return null; // Website Settings, Global Defaults, or content outside any UMBFY site.
                }

                sites.Add(home);
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Could not work out which site changed; evicting every UMBFY page");
            return null;
        }

        return sites;
    }

    private async Task EvictAsync(CancellationToken cancellationToken, string tag = UmbfyOutputCachePolicy.Tag)
    {
        if (_services.GetService<IOutputCacheStore>() is not { } store)
        {
            return;
        }

        try
        {
            await store.EvictByTagAsync(tag, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "UMBFY output cache could not be evicted");
        }
    }
}

public static class UmbfyOutputCacheExtensions
{
    /// <summary>Registers output caching and the UMBFY page policy (safe to combine with the site's own AddOutputCache).</summary>
    public static IServiceCollection AddUmbfyOutputCache(this IServiceCollection services)
    {
        services.AddOutputCache();
        services.AddSingleton<UmbfyOutputCachePolicy>();
        services.AddOptions<OutputCacheOptions>()
            .Configure<IServiceProvider>((options, sp) => options.AddBasePolicy(sp.GetRequiredService<UmbfyOutputCachePolicy>()));
        return services;
    }

    /// <summary>Adds the output cache middleware unless disabled (sites that already call UseOutputCache set Enabled or UseMiddleware to false).</summary>
    public static IApplicationBuilder UseUmbfyOutputCache(this IApplicationBuilder app)
    {
        StarterKitOutputCacheOptions options = app.ApplicationServices.GetRequiredService<IOptions<StarterKitOptions>>().Value.OutputCache;
        return options.Enabled && options.UseMiddleware ? app.UseOutputCache() : app;
    }
}
