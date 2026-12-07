using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using Umbraco.Cms.Api.Common.ViewModels.Pagination;
using Umbraco.Cms.Api.Management.ViewModels.DataType;
using Umbraco.Cms.Api.Management.ViewModels.DocumentType;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>
/// 0.99: the backoffice offers only what the plan includes. Block Grid and Block List data types are sent to the
/// backoffice without the blocks of features the plan does not include, so editors cannot add them (blocks already
/// on a page stay in the content, unshown); without Blog &amp; articles, article pages cannot be created. On a local
/// development host the backoffice offers everything.
/// </summary>
public sealed class UmbfyBackofficeLicenceFilter : IAsyncResultFilter
{
    private static readonly JsonSerializerOptions ApiJson = new(JsonSerializerDefaults.Web);

    private readonly IUmbfyLicensing _licensing;
    private readonly IContentTypeService _contentTypes;

    public UmbfyBackofficeLicenceFilter(IUmbfyLicensing licensing, IContentTypeService contentTypes)
    {
        _licensing = licensing;
        _contentTypes = contentTypes;
    }

    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: { } value } result)
        {
            switch (value)
            {
                case DataTypeResponseModel dataType when dataType.EditorAlias is "Umbraco.BlockGrid" or "Umbraco.BlockList":
                    UmbfyEntitlements forBlocks = _licensing.ForBackoffice(context.HttpContext.Request.Host.Host);
                    if (forBlocks.Mode != UmbfyLicenceMode.Development)
                    {
                        FilterBlocks(dataType, LockedElementKeys(forBlocks));
                    }

                    break;
                // Umbraco 17.x (later releases) and 18 load data types in batches (BatchResponseModel<DataTypeResponseModel>,
                // which 17.0 does not have, so it is recognised by shape rather than by type).
                case not null when BatchItems(value) is { } batch:
                    UmbfyEntitlements forBatch = _licensing.ForBackoffice(context.HttpContext.Request.Host.Host);
                    if (forBatch.Mode != UmbfyLicenceMode.Development)
                    {
                        IReadOnlySet<Guid>? locked = null;
                        foreach (DataTypeResponseModel item in batch.Where(d => d.EditorAlias is "Umbraco.BlockGrid" or "Umbraco.BlockList"))
                        {
                            FilterBlocks(item, locked ??= LockedElementKeys(forBatch));
                        }
                    }

                    break;
                case PagedViewModel<AllowedDocumentType> allowed:
                    UmbfyEntitlements forPages = _licensing.ForBackoffice(context.HttpContext.Request.Host.Host);
                    if (!forPages.Has(UmbfyFeatureCatalog.BlogKey))
                    {
                        AllowedDocumentType[] items = allowed.Items.Where(i => i.Id != SiteBuilderAliases.ArticleDocumentTypeKey).ToArray();
                        result.Value = new PagedViewModel<AllowedDocumentType> { Items = items, Total = allowed.Total - (allowed.Items.Count() - items.Length) };
                    }

                    break;
            }
        }

        await next().ConfigureAwait(false);
    }

    /// <summary>The data types of a batch response, or null for anything else.</summary>
    internal static IReadOnlyList<DataTypeResponseModel>? BatchItems(object value)
    {
        Type type = value.GetType();
        if (!type.IsGenericType || type.Name != "BatchResponseModel`1" || type.GetGenericArguments()[0] != typeof(DataTypeResponseModel))
        {
            return null;
        }

        return (type.GetProperty("Items")?.GetValue(value) as IEnumerable<DataTypeResponseModel>)?.ToArray();
    }

    /// <summary>Removes the blocks whose element type is locked from a Block Grid / Block List configuration.</summary>
    internal static void FilterBlocks(DataTypeModelBase dataType, IReadOnlySet<Guid> locked)
    {
        if (locked.Count == 0)
        {
            return;
        }

        dataType.Values = dataType.Values
            .Select(p => p.Alias == "blocks" && Filter(p.Value, locked) is { } filtered
                ? new DataTypePropertyPresentationModel { Alias = p.Alias, Value = filtered }
                : p)
            .ToArray();
    }

    internal static JsonArray? Filter(object? blocks, IReadOnlySet<Guid> locked)
    {
        JsonArray? array = blocks switch
        {
            JsonArray a => a,
            null => null,
            // Typed configuration objects are written the way the Management API writes them (camelCase).
            _ => JsonSerializer.SerializeToNode(blocks, ApiJson) as JsonArray,
        };
        if (array is null)
        {
            return null;
        }

        JsonArray kept = [];
        foreach (JsonNode? block in array)
        {
            if (block is JsonObject o && Guid.TryParse((string?)o["contentElementTypeKey"], out Guid key) && locked.Contains(key))
            {
                continue;
            }

            kept.Add(block?.DeepClone());
        }

        return kept;
    }

    private IReadOnlySet<Guid> LockedElementKeys(UmbfyEntitlements entitlements)
    {
        HashSet<Guid> keys = [];
        foreach (string key in entitlements.Locked())
        {
            foreach (string alias in UmbfyFeatureCatalog.Find(key)?.ElementAliases ?? [])
            {
                if (_contentTypes.Get(alias) is { } type)
                {
                    keys.Add(type.Key);
                }
            }
        }

        return keys;
    }
}

/// <summary>Clears cached UMBFY pages when licences change, so a new or ended plan shows at once.</summary>
public sealed class UmbfyLicenceCacheEviction : IHostedService
{
    private readonly IUmbfyLicensing _licensing;
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyLicenceCacheEviction> _logger;

    public UmbfyLicenceCacheEviction(IUmbfyLicensing licensing, IServiceProvider services, ILogger<UmbfyLicenceCacheEviction> logger)
    {
        _licensing = licensing;
        _services = services;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _licensing.Changed += OnChanged;
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        _licensing.Changed -= OnChanged;
        return Task.CompletedTask;
    }

    private void OnChanged(object? sender, EventArgs e)
    {
        if (_services.GetService<IOutputCacheStore>() is not { } store)
        {
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await store.EvictByTagAsync(UmbfyOutputCachePolicy.Tag, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "UMBFY output cache could not be cleared after a licence change");
            }
        });
    }
}

/// <summary>
/// Keeps the installation's UMBFY portal subscription current when the UMBFY Hub is installed: asks the Hub for the
/// Starter Kit licence shortly after start and every 5 minutes, off the request path (the Hub caches it and keeps it
/// usable offline for a while).
/// </summary>
public sealed class UmbfyHubLicenceRefresh : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly IUmbfyLicensing _licensing;
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyHubLicenceRefresh> _logger;

    public UmbfyHubLicenceRefresh(IUmbfyLicensing licensing, IServiceProvider services, ILogger<UmbfyHubLicenceRefresh> logger)
    {
        _licensing = licensing;
        _services = services;
        _logger = logger;
    }

    /// <summary>
    /// Reads the subscription through the UMBFY Hub; with <paramref name="fromPortal"/>, asks the portal now instead of
    /// using the Hub's cache. False when the Hub is not installed.
    /// </summary>
    public static async Task<bool> ReadAsync(IServiceProvider services, IUmbfyLicensing licensing, bool fromPortal, CancellationToken cancellationToken)
    {
        if (services.GetService<UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseContext>() is not { } hub)
        {
            return false;
        }

        if (fromPortal && hub is UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseRefresher refresher)
        {
            await refresher.RefreshAsync(cancellationToken).ConfigureAwait(false);
        }

        licensing.SetHubLicence(await hub.GetAsync(StarterKitConstants.PackageId, cancellationToken).ConfigureAwait(false));
        return true;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_services.GetService<UMBFY.Umbraco.Shared.Licensing.IUmbfyLicenseContext>() is null)
        {
            return; // The UMBFY Hub is not installed: licence keys only.
        }

        try
        {
            await Task.Delay(FirstDelay, stoppingToken).ConfigureAwait(false);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ReadAsync(_services, _licensing, fromPortal: false, stoppingToken).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "The UMBFY Hub licence could not be read; the last one stays in use.");
                }

                await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }
}
