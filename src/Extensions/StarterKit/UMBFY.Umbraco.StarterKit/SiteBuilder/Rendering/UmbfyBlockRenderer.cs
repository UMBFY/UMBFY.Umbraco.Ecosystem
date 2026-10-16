using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewEngines;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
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

    public UmbfyBlockRenderer(
        IUmbfyBlockMapperRegistry mappers,
        ICompositeViewEngine viewEngine,
        ILogger<UmbfyBlockRenderer> logger)
    {
        _mappers = mappers;
        _viewEngine = viewEngine;
        _logger = logger;
    }

    public async Task<IHtmlContent> RenderGridAsync(IHtmlHelper html, IEnumerable<BlockGridItem>? items, UmbfyRenderContext context) =>
        new HtmlString(await RenderGridItemsAsync(html, items, context, depth: 0).ConfigureAwait(false));

    public async Task<IHtmlContent> RenderListAsync(IHtmlHelper html, IEnumerable<BlockListItem>? items, UmbfyRenderContext context)
    {
        if (items is null)
        {
            return HtmlString.Empty;
        }

        StringBuilder sb = new();
        foreach (BlockListItem item in items)
        {
            sb.Append(await RenderBlockAsync(
                    html,
                    item.Content,
                    item.Settings,
                    item.ContentKey,
                    new Dictionary<string, string>(),
                    context)
                .ConfigureAwait(false));
        }

        return new HtmlString(sb.ToString());
    }

    public async Task<IHtmlContent> RenderItemAsync(IHtmlHelper html, BlockGridItem item, UmbfyRenderContext context) =>
        new HtmlString(await RenderGridItemAsync(html, item, context, depth: 0).ConfigureAwait(false));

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
                string.Equals(item.Content?.ContentType.Alias, ComponentSchemaAliases.HeroContent, StringComparison.Ordinal))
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

        return await RenderBlockAsync(html, item.Content, item.Settings, item.ContentKey, areas, context).ConfigureAwait(false);
    }

    private async Task<string> RenderBlockAsync(
        IHtmlHelper html,
        IPublishedElement? content,
        IPublishedElement? settings,
        Guid key,
        IReadOnlyDictionary<string, string> areas,
        UmbfyRenderContext context)
    {
        if (content is null)
        {
            return string.Empty;
        }

        string alias = content.ContentType.Alias;
        IUmbfyBlockMapper? mapper = _mappers.Find(alias);
        if (mapper is null)
        {
            _logger.LogDebug("No UMBFY block mapper registered for {Alias}", alias);
            return PreviewNote(context, $"No renderer is registered for the block type “{alias}”.");
        }

        UmbfyBlockView? view;
        try
        {
            view = mapper.Map(new UmbfyBlockContext(content, settings, key, context, areas));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "UMBFY block {Alias} ({Key}) failed to map", alias, key);
            return PreviewNote(context, $"The “{content.ContentType.Alias}” block could not be rendered. Check its content and try again.");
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
        foreach (string path in CandidateViews(view))
        {
            if (!Exists(path))
            {
                continue;
            }

            try
            {
                IHtmlContent rendered = await html.PartialAsync(path, view.Model).ConfigureAwait(false);
                return AnnotateBlockKey(ToString(rendered), key);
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
            return AnnotateBlockKey(view.RenderFallback(), key);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "UMBFY built-in markup failed for block {Alias} ({Key})", alias, key);
            return string.Empty;
        }
    }

    /// <summary>
    /// SK-VE-01: stamp the Block Grid content key onto the root element so the Visual Editor
    /// can highlight and scroll to the selected block without wrapping markup.
    /// </summary>
    internal static string AnnotateBlockKey(string html, Guid key)
    {
        if (string.IsNullOrEmpty(html) || key == Guid.Empty)
        {
            return html;
        }

        int start = 0;
        while (start < html.Length && char.IsWhiteSpace(html[start]))
        {
            start++;
        }

        if (start >= html.Length || html[start] != '<')
        {
            return html;
        }

        ReadOnlySpan<char> slice = html.AsSpan(start);
        if (slice.StartsWith("<!--", StringComparison.Ordinal) ||
            slice.StartsWith("<!", StringComparison.Ordinal) ||
            slice.StartsWith("<?", StringComparison.Ordinal))
        {
            return html;
        }

        int gt = html.IndexOf('>', start);
        if (gt < 0)
        {
            return html;
        }

        ReadOnlySpan<char> tag = html.AsSpan(start, gt - start);
        if (tag.Contains("data-umbfy-block-key=", StringComparison.Ordinal))
        {
            return html;
        }

        string attr = " data-umbfy-block-key=\"" + key.ToString("D") + "\"";
        int insertAt = gt > start && html[gt - 1] == '/' ? gt - 1 : gt;
        return html.Insert(insertAt, attr);
    }

    private static IEnumerable<string> CandidateViews(UmbfyBlockView view)
    {
        string folder = SafeSegment(view.ViewFolder);
        if (folder.Length == 0)
        {
            yield break;
        }

        string variant = ToPascal(SafeSegment(view.VariantId));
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
