using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Request-level rendering context shared by every block on a page.
/// </summary>
public sealed record UmbfyRenderContext(
    EffectiveTheme Theme,
    IPublishedContent? CurrentPage,
    string? Culture,
    bool IsPreview,
    bool Rtl = false)
{
    public string ThemeScope => Theme.ThemeId;

    /// <summary>
    /// The website asks visitors for cookie consent, so content that contacts another company by itself (a hero's
    /// YouTube or Vimeo video) waits for "Marketing" consent or for the visitor to press play.
    /// </summary>
    public bool AsksConsent { get; init; }

    /// <summary>The Starter Kit's own words in the page's language (Translation › Umbfy.Forms), English by default.</summary>
    public FormTexts Texts { get; init; } = FormTexts.Default;

    /// <summary>
    /// Set while a custom footer (Footer Layout, SK-08.6) renders: the site's resolved footer content (brand,
    /// contact, social profiles, copyright, legal links) that footer items show. Null everywhere else.
    /// </summary>
    public Components.Rendering.FooterRenderModel? Footer { get; init; }

    /// <summary>The node holding the Footer Layout (Site Settings, Global Defaults or a Footer node).</summary>
    public Guid? FooterSourceKey { get; init; }

    /// <summary>
    /// Set while a custom header (Header Layout, SK-08.7) renders: the site's header content and the phone menu
    /// being collected from the blocks. Null everywhere else.
    /// </summary>
    public SiteBuilder.Header.HeaderBuildState? Header { get; init; }
}

/// <summary>
/// Input for a block mapper: the block's content + settings elements, its stable key (used for
/// unique DOM ids), and the already-rendered HTML of its Block Grid areas (layout blocks).
/// </summary>
public sealed record UmbfyBlockContext(
    IPublishedElement Content,
    IPublishedElement? Settings,
    Guid BlockKey,
    UmbfyRenderContext Render,
    IReadOnlyDictionary<string, string> AreasHtml)
{
    public string ContentTypeAlias => Content.ContentType.Alias;

    /// <summary>Position among the blocks of the slot it is embedded in (a slide of a Hero Slider); 0 elsewhere.</summary>
    public int EmbeddedIndex { get; init; }

    /// <summary>The key of the block this one is embedded in (the Hero Slider around a slide); null for a block of the page.</summary>
    public Guid? EmbeddedIn { get; init; }

    /// <summary>Short, DOM-safe instance token derived from the block key.</summary>
    public string InstanceId => "b" + BlockKey.ToString("N")[..10];

    public string Area(string alias) => AreasHtml.TryGetValue(alias, out string? html) ? html : string.Empty;
}

/// <summary>
/// The output of a mapper: the view to render (overridable by sites), its model, and a C#
/// markup fallback used when no Razor view is available.
/// </summary>
public sealed record UmbfyBlockView(
    IComponentDescriptor? Component,
    string ViewFolder,
    string VariantId,
    object Model,
    Func<string> RenderFallback);

/// <summary>
/// Maps one or more Element Type aliases to a render-ready block view. Register additional
/// mappers in DI to support custom components — the Site Builder picks them up automatically.
/// </summary>
public interface IUmbfyBlockMapper
{
    IReadOnlyCollection<string> ContentTypeAliases { get; }

    /// <summary>Returns null when the block should not render (e.g. hidden or empty).</summary>
    UmbfyBlockView? Map(UmbfyBlockContext context);
}

/// <summary>Resolves the mapper for an element type alias (last registration wins, so sites can override).</summary>
public interface IUmbfyBlockMapperRegistry
{
    IUmbfyBlockMapper? Find(string contentTypeAlias);

    IReadOnlyCollection<string> SupportedAliases { get; }
}

public sealed class UmbfyBlockMapperRegistry : IUmbfyBlockMapperRegistry
{
    private readonly Dictionary<string, IUmbfyBlockMapper> _byAlias = new(StringComparer.OrdinalIgnoreCase);

    public UmbfyBlockMapperRegistry(IEnumerable<IUmbfyBlockMapper> mappers)
    {
        foreach (IUmbfyBlockMapper mapper in mappers)
        {
            foreach (string alias in mapper.ContentTypeAliases)
            {
                _byAlias[alias] = mapper;
            }
        }
    }

    public IReadOnlyCollection<string> SupportedAliases => _byAlias.Keys;

    public IUmbfyBlockMapper? Find(string contentTypeAlias) =>
        _byAlias.TryGetValue(contentTypeAlias, out IUmbfyBlockMapper? mapper) ? mapper : null;
}
