using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Web;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Web;

/// <summary>
/// Output caching for pages rendered by the UMBFY page controllers. Anonymous GET/HEAD requests only;
/// never preview, signed-in visitors, responses that set cookies, or pages with a contact form.
/// Cached pages are evicted on every server when content, media, domains or themes change.
/// </summary>
public sealed class UmbfyOutputCachePolicy : IOutputCachePolicy
{
    public const string Tag = "umbfy-pages";

    private readonly IOptionsMonitor<StarterKitOptions> _options;

    public UmbfyOutputCachePolicy(IOptionsMonitor<StarterKitOptions> options) => _options = options;

    ValueTask IOutputCachePolicy.CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        StarterKitOutputCacheOptions options = _options.CurrentValue.OutputCache;
        if (!options.Enabled || !IsUmbfyPage(context.HttpContext))
        {
            return ValueTask.CompletedTask;
        }

        bool cacheable = IsCacheableRequest(context.HttpContext.Request, options) &&
                         context.HttpContext.User.Identity?.IsAuthenticated != true &&
                         !InPreview(context.HttpContext);

        context.EnableOutputCaching = true;
        context.AllowCacheLookup = cacheable;
        context.AllowCacheStorage = cacheable;
        context.AllowLocking = true;
        context.ResponseExpirationTimeSpan = TimeSpan.FromSeconds(Math.Clamp(options.DurationSeconds, 1, 86_400));
        context.Tags.Add(Tag);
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
    INotificationAsyncHandler<DictionaryCacheRefresherNotification>,
    INotificationAsyncHandler<ThemeAssetCacheRefresherNotification>
{
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyOutputCacheEvictionHandler> _logger;

    public UmbfyOutputCacheEvictionHandler(IServiceProvider services, ILogger<UmbfyOutputCacheEvictionHandler> logger)
    {
        _services = services;
        _logger = logger;
    }

    public Task HandleAsync(ContentCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(MediaCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DomainCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(ContentTypeCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DataTypeCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(DictionaryCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    public Task HandleAsync(ThemeAssetCacheRefresherNotification notification, CancellationToken cancellationToken) => EvictAsync(cancellationToken);

    private async Task EvictAsync(CancellationToken cancellationToken)
    {
        // Pages link to each other (navigation, listings, footer), so any change evicts every UMBFY page.
        if (_services.GetService<IOutputCacheStore>() is not { } store)
        {
            return;
        }

        try
        {
            await store.EvictByTagAsync(UmbfyOutputCachePolicy.Tag, cancellationToken).ConfigureAwait(false);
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
