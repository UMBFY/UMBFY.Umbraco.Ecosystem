using System.Globalization;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>A media picker in a block, with the block's own field for the alternative text if it has one.</summary>
public sealed record PageContentPicture(
    string Alias,
    string Name,
    bool Mandatory,
    bool VariesByCulture,
    Guid DataTypeKey,
    PageContentField? AltText);

/// <summary>A picture the reviewer chose for one slot of one section.</summary>
public sealed record PageContentPictureChoice
{
    public const int MaxAltTextLength = 500;

    public string SectionId { get; init; } = string.Empty;
    public string Slot { get; init; } = string.Empty;
    public Guid MediaKey { get; init; }
    public string? AltText { get; init; }
}

/// <summary>One place for a picture in the written page, with what could go there.</summary>
public sealed record PagePictureSlot
{
    public required string SectionId { get; init; }
    public required string Slot { get; init; }
    public required string Name { get; init; }
    public required bool Mandatory { get; init; }
    public required Guid PickerDataTypeKey { get; init; }

    /// <summary>What the picture could show, for choosing, commissioning or buying one.</summary>
    public required string Idea { get; init; }

    /// <summary>The largest size the site crops this picture to. Null when it has no crops.</summary>
    public PagePictureSize? Size { get; init; }

    /// <summary>False when the block has no field for it; the media item's own text is then all there is.</summary>
    public required bool TakesAltText { get; init; }

    public int MaxAltTextLength { get; init; }

    public IReadOnlyList<PagePictureSuggestion> Suggestions { get; init; } = [];
}

public sealed record PagePictureSize(int Width, int Height);

public sealed record PagePictureSuggestion(Guid MediaKey, string Name, string AltText);

/// <summary>
/// Names the picture places of a written section. A slot is the property alias, or for a list item
/// <c>list[0].alias</c>.
/// </summary>
public static class PagePictures
{
    private const string IdeaKeyPrefix = "pictureIdea_";
    private const string LinkTextKeyPrefix = "linkText_";
    private const int MaxIdeaChars = 300;
    private const int MaxLinkTextChars = 80;

    public static string ItemSlot(string listAlias, int index, string pictureAlias) =>
        string.Create(CultureInfo.InvariantCulture, $"{listAlias}[{index}].{pictureAlias}");

    /// <summary>The gap a slot belongs to: <c>list[0].alias</c> is reported once, as <c>list.alias</c>.</summary>
    public static string GapAlias(string slot)
    {
        ArgumentNullException.ThrowIfNull(slot);
        int start = slot.IndexOf('[', StringComparison.Ordinal);
        return start < 0 ? slot : slot[..start] + slot[(slot.IndexOf(']', start) + 1)..];
    }

    /// <summary>Every slot of a section, given what was written into its lists, and the text next to each one.</summary>
    public static IEnumerable<(string Slot, PageContentPicture Picture, IReadOnlyList<PageContentValue> Text)> Slots(
        PageContentFieldPlan plan,
        IReadOnlyList<PageContentValue> values)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return Places(plan.Fields, values, plan.Pictures, f => f.ItemPictures, p => p.Alias);
    }

    /// <summary>Every place in a section that a person fills: the block's own, then those in the items of its lists.</summary>
    internal static IEnumerable<(string Slot, T Place, IReadOnlyList<PageContentValue> Text)> Places<T>(
        IReadOnlyList<PageContentField> fields,
        IReadOnlyList<PageContentValue> values,
        IReadOnlyList<T> own,
        Func<PageContentField, IReadOnlyList<T>> inItems,
        Func<T, string> alias)
    {
        ArgumentNullException.ThrowIfNull(values);
        foreach (T place in own)
            yield return (alias(place), place, values);

        foreach (PageContentField list in fields.Where(f => inItems(f).Count > 0))
        {
            IReadOnlyList<PageContentItem> items = values.FirstOrDefault(v => v.Key == list.Key)?.Items ?? [];
            for (int i = 0; i < items.Count; i++)
            {
                foreach (T place in inItems(list))
                    yield return (ItemSlot(list.Alias, i, alias(place)), place, items[i].Values);
            }
        }
    }

    /// <summary>The fields to write, plus one optional answer per picture and link: what it could show, and its words.</summary>
    public static IReadOnlyList<PageContentField> WithIdeas(PageContentFieldPlan plan)
    {
        ArgumentNullException.ThrowIfNull(plan);

        // Without text to write there is no AI call, and a picture alone does not justify one.
        return plan.Fields.Count == 0 ? plan.Fields : Add(plan.Fields, plan.Pictures, plan.Links);

        static IReadOnlyList<PageContentField> Add(
            IReadOnlyList<PageContentField> fields,
            IReadOnlyList<PageContentPicture> pictures,
            IReadOnlyList<PageContentLink> links) =>
        [
            .. fields.Select(f => f.ItemPictures.Count + f.ItemLinks.Count > 0
                ? f with { ItemFields = Add(f.ItemFields, f.ItemPictures, f.ItemLinks) }
                : f),
            .. pictures.Select(p => new PageContentField
            {
                Key = IdeaKeyPrefix + p.Alias,
                Alias = p.Alias,
                Name = p.Name,
                Kind = PropertyEditorKind.ShortText,
                Role = PictureIdeaRole,
                MaxChars = MaxIdeaChars,
            }),
            .. links.Select(l => new PageContentField
            {
                Key = LinkTextKeyPrefix + l.Alias,
                Alias = l.Alias,
                Name = l.Name,
                Kind = PropertyEditorKind.ShortText,
                Role = LinkTextRole,
                MaxChars = MaxLinkTextChars,
            }),
        ];
    }

    /// <summary>Marks an answer that is advice about a picture and not a value of the block.</summary>
    internal const string PictureIdeaRole = "picture-idea";

    /// <summary>Marks an answer that proposes the words of a link.</summary>
    internal const string LinkTextRole = "link-text";

    /// <summary>Separates the picture ideas and link words from the text that goes on the page.</summary>
    public static (IReadOnlyList<PageContentValue> Values, IReadOnlyDictionary<string, string> Ideas) Split(IReadOnlyList<PageContentValue> answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        var ideas = new Dictionary<string, string>(StringComparer.Ordinal);
        return (Take(answer, alias => alias), ideas);

        IReadOnlyList<PageContentValue> Take(IReadOnlyList<PageContentValue> values, Func<string, string> slot)
        {
            var kept = new List<PageContentValue>();
            foreach (PageContentValue value in values)
            {
                if (IdeaAlias(value.Key) is { } alias)
                {
                    ideas[slot(alias)] = value.Text;
                }
                else if (value.Items.Count == 0)
                {
                    kept.Add(value);
                }
                else
                {
                    // An item without text of its own is dropped; the index must be the one the stored item gets.
                    var items = new List<PageContentItem>();
                    foreach (PageContentItem item in value.Items)
                    {
                        int index = items.Count;
                        if (item.Values.All(v => IdeaAlias(v.Key) is not null))
                            continue;
                        items.Add(new PageContentItem(Take(item.Values, alias => ItemSlot(value.Key, index, alias))));
                    }

                    if (items.Count > 0)
                        kept.Add(value with { Items = items });
                }
            }

            return kept;
        }
    }

    /// <summary>The alias of the picture or link that an answer is about, or null when the answer is a value of the block.</summary>
    private static string? IdeaAlias(string key) =>
        key.StartsWith(IdeaKeyPrefix, StringComparison.Ordinal) ? key[IdeaKeyPrefix.Length..]
        : key.StartsWith(LinkTextKeyPrefix, StringComparison.Ordinal) ? key[LinkTextKeyPrefix.Length..]
        : null;
}
