using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>
/// Blocks held inside another block's property (0.80: the Hero's Form). The renderer renders them through the normal
/// mappers into the parent's areas, and the form endpoints find them by key like any other block on the page.
/// </summary>
public static class EmbeddedBlocks
{
    /// <summary>Element type alias → properties holding embedded blocks (rendered into the area of the same alias).</summary>
    private static readonly IReadOnlyDictionary<string, string[]> Slots = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        [ComponentSchemaAliases.HeroContent] = [SiteBuilderAliases.HeroForm],
    };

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

    /// <summary>An embedded block of the element with this key, or null.</summary>
    public static IPublishedElement? Find(IPublishedElement? content, Guid key) =>
        Of(content).SelectMany(s => s.Items).FirstOrDefault(i => i.Content.Key == key)?.Content;
}
