using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Renders Block Grid / Block List content through registered <see cref="IUmbfyBlockMapper"/>s.
/// View resolution order per block:
/// <list type="number">
/// <item><c>~/Views/Partials/Umbfy/Components/{Folder}/{Variant}.cshtml</c></item>
/// <item><c>~/Views/Partials/Umbfy/Components/{Folder}/Default.cshtml</c></item>
/// <item>the mapper's built-in C# markup</item>
/// </list>
/// Site files at those paths take precedence over the packaged views, so any component can be
/// re-skinned without forking the package.
/// </summary>
public interface IUmbfyBlockRenderer
{
    Task<IHtmlContent> RenderGridAsync(IHtmlHelper html, IEnumerable<BlockGridItem>? items, UmbfyRenderContext context);

    Task<IHtmlContent> RenderListAsync(IHtmlHelper html, IEnumerable<BlockListItem>? items, UmbfyRenderContext context);

    Task<IHtmlContent> RenderItemAsync(IHtmlHelper html, BlockGridItem item, UmbfyRenderContext context);
}

public sealed class UmbfyBlockRenderer : IUmbfyBlockRenderer
{
    private const string ViewRoot = "~/Views/Partials/Umbfy/Components/";
    private const int MaxDepth = 6;

    private static readonly ConcurrentDictionary<string, bool> ViewExists = new(StringComparer.OrdinalIgnoreCase);

    private readonly IUmbfyBlockMapperRegistry _mappers;
    private readonly ICompositeViewEngine _viewEngine;
    private readonly ILogger<UmbfyBlockRenderer> _logger;
    private readonly Licensing.IUmbfyRequestEntitlements? _entitlements;
    private readonly Design.IActiveSectionStyles? _sections;

    public UmbfyBlockRenderer(
        IUmbfyBlockMapperRegistry mappers,
        ICompositeViewEngine viewEngine,
        ILogger<UmbfyBlockRenderer> logger,
        Licensing.IUmbfyRequestEntitlements? entitlements = null,
        Design.IActiveSectionStyles? sections = null)
    {
        _mappers = mappers;
        _viewEngine = viewEngine;
        _logger = logger;
        _entitlements = entitlements;
        _sections = sections;
    }

    /// <summary>A page band: a top-level block of the page's own content, not a header or footer row.</summary>
    private static bool IsBand(UmbfyRenderContext context, int depth) =>
        depth == 0 && context.Header is null && context.Footer is null;

    public async Task<IHtmlContent> RenderGridAsync(IHtmlHelper html, IEnumerable<BlockGridItem>? items, UmbfyRenderContext context)
    {
        using IDisposable texts = VisitorTexts.Use(context.Texts);
        return new HtmlString(await RenderGridItemsAsync(html, items, context, depth: 0).ConfigureAwait(false));
    }

    public async Task<IHtmlContent> RenderListAsync(IHtmlHelper html, IEnumerable<BlockListItem>? items, UmbfyRenderContext context)
    {
        if (items is null)
        {
            return HtmlString.Empty;
        }

        using IDisposable texts = VisitorTexts.Use(context.Texts);
        StringBuilder sb = new();
        foreach (BlockListItem item in items)
        {
            sb.Append(await RenderBlockAsync(
                    html,
                    item.Content,
                    item.Settings,
                    item.ContentKey,
                    new Dictionary<string, string>(),
                    context,
                    IsBand(context, 0))
                .ConfigureAwait(false));
        }

        return new HtmlString(sb.ToString());
    }

    public async Task<IHtmlContent> RenderItemAsync(IHtmlHelper html, BlockGridItem item, UmbfyRenderContext context)
    {
        using IDisposable texts = VisitorTexts.Use(context.Texts);
        return new HtmlString(await RenderGridItemAsync(html, item, context, depth: 0).ConfigureAwait(false));
    }

    private async Task<string> RenderGridItemsAsync(IHtmlHelper html, IEnumerable<BlockGridItem>? items, UmbfyRenderContext context, int depth)
    {
        if (items is null)
        {
            return string.Empty;
        }

        StringBuilder sb = new();
        bool injectAfterHero = depth == 0;
        foreach (BlockGridItem item in items)
        {
            sb.Append(await RenderGridItemAsync(html, item, context, depth).ConfigureAwait(false));
            if (injectAfterHero &&
                EmbeddedBlocks.IsBanner(item.Content?.ContentType.Alias))
            {
                injectAfterHero = false;
                // SK-08.14: "After banner" breadcrumbs sit just under the opening Hero.
                if (html.ViewContext.HttpContext.Items.TryGetValue("__umbfy_site_context", out object? cached) &&
                    cached is UmbfySiteContext site &&
                    site.BreadcrumbChrome.Placement == BreadcrumbPlacement.AfterBanner &&
                    site.Breadcrumbs.Items.Count > 0)
                {
                    IHtmlContent crumbs = await html.UmbfyBreadcrumbsAsync().ConfigureAwait(false);
                    await using StringWriter writer = new();
                    crumbs.WriteTo(writer, HtmlEncoder.Default);
                    sb.Append(writer.ToString());
                }
            }
        }

        return sb.ToString();
    }

    private async Task<string> RenderGridItemAsync(IHtmlHelper html, BlockGridItem item, UmbfyRenderContext context, int depth)
    {
        Dictionary<string, string> areas = new(StringComparer.OrdinalIgnoreCase);
        if (depth < MaxDepth && item.Areas is not null)
        {
            foreach (BlockGridArea area in item.Areas)
            {
                areas[area.Alias] = await RenderGridItemsAsync(html, area, context, depth + 1).ConfigureAwait(false);
            }
        }

        return await RenderBlockAsync(html, item.Content, item.Settings, item.ContentKey, areas, context, IsBand(context, depth))
            .ConfigureAwait(false);
    }

    private async Task<string> RenderBlockAsync(
        IHtmlHelper html,
        IPublishedElement? content,
        IPublishedElement? settings,
        Guid key,
        IReadOnlyDictionary<string, string> areas,
        UmbfyRenderContext context,
        bool band = false,
        int embeddedIndex = 0)
    {
        if (content is null)
        {
            return string.Empty;
        }

        string alias = content.ContentType.Alias;
        if (string.Equals(alias, ComponentSchemaAliases.InqivoFormContent, StringComparison.OrdinalIgnoreCase))
        {
            // Even an unavailable selection must not become a cached empty section.
            Web.UmbfyOutputCachePolicy.DoNotStore(html.ViewContext.HttpContext);
            html.ViewContext.HttpContext.Response.Headers.CacheControl = "private, no-store";
        }

        if (_entitlements is { } entitlements && !entitlements.Current.AllowsElement(alias))
        {
            // 0.99: blocks of features outside the website's plan are hidden (the content is kept).
            return PreviewNote(context, $"The “{FriendlyName(alias)}” block is not included in this website's plan, so visitors do not see it.");
        }

        IUmbfyBlockMapper? mapper = _mappers.Find(alias);
        if (mapper is null)
        {
            _logger.LogDebug("No UMBFY block mapper registered for {Alias}", alias);
            return PreviewNote(context, $"No renderer is registered for the block type “{alias}”.");
        }

        // Embedded blocks (the Hero's Form, the slides of a Hero Slider) render through their own mappers into the area of the same name.
        foreach ((string slot, BlockListModel items) in EmbeddedBlocks.ToRender(content, settings))
        {
            bool slides = EmbeddedBlocks.AreBands(slot);
            StringBuilder embedded = new();
            int shown = 0;
            foreach (BlockListItem item in items)
            {
                string rendered = await RenderBlockAsync(
                        html,
                        item.Content,
                        item.Settings,
                        item.ContentKey,
                        new Dictionary<string, string>(),
                        context,
                        band && slides,
                        shown)
                    .ConfigureAwait(false);
                if (rendered.Length == 0)
                {
                    continue;
                }

                if (slides && shown > 0)
                {
                    embedded.Append(EmbeddedBlocks.Separator);
                }

                embedded.Append(rendered);
                shown++;
            }

            areas = new Dictionary<string, string>(areas, StringComparer.OrdinalIgnoreCase) { [slot] = embedded.ToString() };
        }

        UmbfyBlockView? view;
        try
        {
            // Set just before the block is mapped: its areas have been rendered already, and mapping is synchronous.
            if (_sections is not null)
            {
                _sections.ContentBand = band && alias != ComponentSchemaAliases.HeroSliderContent;
            }

            view = mapper.Map(new UmbfyBlockContext(content, settings, key, context, areas) { EmbeddedIndex = embeddedIndex });
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "UMBFY block {Alias} ({Key}) failed to map", alias, key);
            return PreviewNote(context, $"The “{content.ContentType.Alias}” block could not be rendered. Check its content and try again.");
        }
        finally
        {
            if (_sections is not null)
            {
                _sections.ContentBand = false;
            }
        }

        if (view is null)
        {
            // Hidden or empty blocks render nothing on the live site; explain it in preview.
            return PreviewNote(context, $"A “{FriendlyName(alias)}” block is hidden or has no content yet, so it is not shown.");
        }

        return await RenderViewAsync(html, view, alias, key).ConfigureAwait(false);
    }

    private async Task<string> RenderViewAsync(IHtmlHelper html, UmbfyBlockView view, string alias, Guid key)
    {
        // #438: note a registered layout as it renders, so the head links its stylesheet on this page only.
        RenderedCustomLayouts.Record(html.ViewContext.HttpContext, view.VariantId);

        foreach (string path in CandidateViews(view))
        {
            if (!Exists(path))
            {
                continue;
            }

            try
            {
                IHtmlContent rendered = await html.PartialAsync(path, view.Model).ConfigureAwait(false);
                return ToString(rendered);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // A broken site override must not take the page down — fall back to packaged markup.
                _logger.LogError(ex, "UMBFY view {View} failed for block {Alias} ({Key}); using built-in markup", path, alias, key);
                break;
            }
        }

        try
        {
            return view.RenderFallback();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "UMBFY built-in markup failed for block {Alias} ({Key})", alias, key);
            return string.Empty;
        }
    }

    private static IEnumerable<string> CandidateViews(UmbfyBlockView view)
    {
        string folder = SafeSegment(view.ViewFolder);
        if (folder.Length == 0)
        {
            yield break;
        }

        // #438: a namespaced layout (vendor.name) lives in its vendor's own folder, so a developer's partial can
        // never be the file the package deploys and overwrites. Both segments are sanitised the same way.
        string id = view.VariantId ?? string.Empty;
        int dot = id.IndexOf('.', StringComparison.Ordinal);
        if (dot > 0)
        {
            string vendor = SafeSegment(id[..dot]);
            string layout = ToPascal(SafeSegment(id[(dot + 1)..]));
            if (vendor.Length > 0 && layout.Length > 0)
            {
                yield return ViewRoot + folder + "/" + vendor + "/" + layout + ".cshtml";
            }

            yield return ViewRoot + folder + "/Default.cshtml";
            yield break;
        }

        string variant = ToPascal(SafeSegment(id));
        if (variant.Length > 0 && !string.Equals(variant, "Default", StringComparison.Ordinal))
        {
            yield return ViewRoot + folder + "/" + variant + ".cshtml";
        }

        yield return ViewRoot + folder + "/Default.cshtml";
    }

    private bool Exists(string path) =>
        ViewExists.GetOrAdd(path, p => _viewEngine.GetView(executingFilePath: null, viewPath: p, isMainPage: false).Success);

    private static string PreviewNote(UmbfyRenderContext context, string message) =>
        context.IsPreview
            ? "<div class=\"umbfy-preview-note\" role=\"note\">" + WebUtility.HtmlEncode(message) + "</div>"
            : string.Empty;

    private static string FriendlyName(string alias) =>
        alias.StartsWith("umbfy", StringComparison.Ordinal) && alias.Length > 5 ? alias[5..] : alias;

    private static string ToString(IHtmlContent content)
    {
        using StringWriter writer = new();
        content.WriteTo(writer, HtmlEncoder.Default);
        return writer.ToString();
    }

    private static string SafeSegment(string value)
    {
        StringBuilder sb = new(value.Length);
        foreach (char c in value)
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '-' or '_')
            {
                sb.Append(c);
            }
        }

        return sb.ToString();
    }

    private static string ToPascal(string kebab) =>
        string.Concat(kebab.Split(['-', '_'], StringSplitOptions.RemoveEmptyEntries)
            .Select(p => char.ToUpperInvariant(p[0]) + p[1..].ToLowerInvariant()));
}
