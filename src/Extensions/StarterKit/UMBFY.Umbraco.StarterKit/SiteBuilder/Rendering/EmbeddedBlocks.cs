using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Blocks held inside another block's property (the Hero's Form, the Hero Slider's Slides). The renderer renders them through the normal
/// mappers into the parent's areas, and the form endpoints find them by key like any other block on the page.
/// </summary>
public static class EmbeddedBlocks
{
    /// <summary>Element type alias → properties holding embedded blocks (rendered into the area of the same alias).</summary>
    private static readonly IReadOnlyDictionary<string, string[]> Slots = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [ComponentSchemaAliases.HeroContent] = [SiteBuilderAliases.HeroForm],
        [ComponentSchemaAliases.HeroSliderContent] = [SiteBuilderAliases.HeroSliderSlides],
    };

    /// <summary>
    /// Between the rendered blocks of one slot, so a parent that frames each of them (the Hero Slider) can take them
    /// apart. A control character: it is not valid in HTML, so no block writes it.
    /// </summary>
    internal const char Separator = '\u001E';

    /// <summary>
    /// Whether the blocks of a slot are the page's own bands: a slide stands where a Hero would, so it takes the
    /// theme's Base Content Section as that Hero does. The slider around it is only a frame and never does.
    /// </summary>
    internal static bool AreBands(string slot) => slot == SiteBuilderAliases.HeroSliderSlides;

    /// <summary>A Hero, or a Hero Slider: a block that opens the page with its own title.</summary>
    internal static bool IsBanner(string? alias) =>
        alias is ComponentSchemaAliases.HeroContent or ComponentSchemaAliases.HeroSliderContent;

    /// <summary>The embedded block lists of an element, by slot alias.</summary>
    public static IEnumerable<(string Slot, BlockListModel Items)> Of(IPublishedElement? content)
    {
        if (content is null || !Slots.TryGetValue(content.ContentType.Alias, out string[]? slots))
        {
            yield break;
        }

        foreach (string slot in slots)
        {
            if (PublishedValues.Raw(content, slot) is BlockListModel { Count: > 0 } items)
            {
                yield return (slot, items);
            }
        }
    }

    /// <summary>
    /// The embedded blocks to render: the Hero's form only under Split with Form. A form left in the field after the
    /// style changed is not rendered, so it neither shows nor costs the page its output cache (a form never caches).
    /// </summary>
    public static IEnumerable<(string Slot, BlockListModel Items)> ToRender(IPublishedElement? content, IPublishedElement? settings) =>
        content?.ContentType.Alias == ComponentSchemaAliases.HeroContent && !IsSplitWithForm(PublishedValues.Text(settings, "variant"))
            ? []
            : Of(content);

    private static bool IsSplitWithForm(string? variant) =>
        string.Equals(variant, "split-form", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(variant, "Split with Form", StringComparison.OrdinalIgnoreCase);

    /// <summary>An embedded block of the element with this key, at any depth (the form of a slide's Hero), or null.</summary>
    public static IPublishedElement? Find(IPublishedElement? content, Guid key)
    {
        foreach (BlockListItem item in Of(content).SelectMany(s => s.Items))
        {
            if (item.Content.Key == key)
            {
                return item.Content;
            }

            if (Find(item.Content, key) is { } nested)
            {
                return nested;
            }
        }

        return null;
    }
}
