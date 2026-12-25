using System.Text.RegularExpressions;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// Decides, from the live schema alone, which fields of a block the AI may write and which an editor must complete.
/// Knows no package or block by name.
/// </summary>
public static partial class PageContentFieldPlanner
{
    public const int MaxItems = 8;

    private const int MaxHelpText = 300;
    private const int DefaultShortText = 255;
    private const int DefaultLongText = 1_000;
    private const int DefaultRichText = 6_000;

    /// <summary>Text fields whose alias contains one of these words hold configuration, not copy for a reader.</summary>
    private static readonly HashSet<string> TechnicalWords = new(StringComparer.OrdinalIgnoreCase)
    {
        "url", "uri", "href", "class", "classes", "css", "style", "styles", "script", "scripts", "js", "html", "embed",
        "json", "xml", "code", "anchor", "id", "guid", "key", "icon", "colour", "color", "regex", "tracking", "slug",
        "redirect", "canonical", "robots", "umbraco", "email", "phone", "latitude", "longitude", "src", "token",
    };

    public static PageContentFieldPlan Plan(ComponentIntelligenceEntry element, ComponentIntelligenceCatalogue catalogue)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(catalogue);
        return Plan(element, catalogue, allowItems: true);
    }

    private static PageContentFieldPlan Plan(
        ComponentIntelligenceEntry element,
        ComponentIntelligenceCatalogue catalogue,
        bool allowItems)
    {
        var fields = new List<PageContentField>();
        var gaps = new List<PageContentGap>();
        IReadOnlyList<PageContentPicture> pictures = Pictures(element);
        foreach (ComponentPropertyIntelligence property in element.Properties)
        {
            // A person keeps this field for themselves. "You fill it" is a reminder, "never change it" is not.
            if (property.Use is BlockFieldFiller.You or BlockFieldFiller.Never)
            {
                if (property.Mandatory || property.Use == BlockFieldFiller.You)
                    Add(GapKind(property), property);
                continue;
            }

            switch (property.Kind)
            {
                case PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText
                    when property.Supported:
                    // A text that describes a picture can only be written by someone who has seen the picture.
                    if (IsAltText(property))
                    {
                        if (pictures.All(p => p.AltText?.Alias != property.Alias))
                            AddWhenMandatory(PageContentGapKinds.Value, property);
                    }
                    else if (property.Kind != PropertyEditorKind.RichText && property.Use != BlockFieldFiller.Ai && IsTechnical(property.Alias))
                        AddWhenMandatory(PageContentGapKinds.Value, property);
                    else
                        fields.Add(TextField(property));
                    break;

                // An optional choice keeps the site's own default; only a required one needs an answer.
                case PropertyEditorKind.Dropdown when property.Supported && property.Constraints?.AllowedValues is { Count: > 0 } values:
                    if (property.Mandatory)
                        fields.Add(TextField(property) with { AllowedValues = values });
                    break;

                case PropertyEditorKind.MediaPicker:
                    Add(PageContentGapKinds.Image, property);
                    break;
                case PropertyEditorKind.MultiUrlPicker:
                    Add(PageContentGapKinds.Link, property);
                    break;
                case PropertyEditorKind.ContentPicker:
                    Add(PageContentGapKinds.ContentReference, property);
                    break;

                case PropertyEditorKind.BlockList or PropertyEditorKind.BlockGrid:
                    if (allowItems && ItemsField(property, catalogue, gaps) is { } items)
                        fields.Add(items);
                    else
                        Add(PageContentGapKinds.Value, property);
                    break;

                case PropertyEditorKind.Boolean:
                    break;

                case PropertyEditorKind.Unsupported or PropertyEditorKind.Unknown:
                    Add(PageContentGapKinds.CustomEditor, property);
                    break;

                default:
                    AddWhenMandatory(PageContentGapKinds.Value, property);
                    break;
            }
        }

        return new PageContentFieldPlan(fields, gaps, pictures) { Links = Links(element) };

        void Add(string kind, ComponentPropertyIntelligence p) =>
            gaps.Add(new PageContentGap(kind, p.Alias, p.Name, p.Mandatory));

        void AddWhenMandatory(string kind, ComponentPropertyIntelligence p)
        {
            if (p.Mandatory)
                Add(kind, p);
        }
    }

    private static string GapKind(ComponentPropertyIntelligence property) => property.Kind switch
    {
        PropertyEditorKind.MediaPicker => PageContentGapKinds.Image,
        PropertyEditorKind.MultiUrlPicker => PageContentGapKinds.Link,
        PropertyEditorKind.ContentPicker => PageContentGapKinds.ContentReference,
        _ => PageContentGapKinds.Value,
    };

    /// <summary>The picture fields a reviewer can fill, each with the field for its alternative text when the block has one.</summary>
    private static PageContentPicture[] Pictures(ComponentIntelligenceEntry element)
    {
        ComponentPropertyIntelligence[] pickers =
        [
            .. element.Properties.Where(p => p.Use != BlockFieldFiller.Never && p.PropertyEditorAlias == global::Umbraco.Cms.Core.Constants.PropertyEditors.Aliases.MediaPicker3),
        ];
        ComponentPropertyIntelligence[] texts = [.. element.Properties.Where(p => p.Use != BlockFieldFiller.Never && IsAltText(p))];
        return
        [
            .. pickers.Select(picker =>
            {
                ComponentPropertyIntelligence? alt = pickers.Length == 1 && texts.Length == 1
                    ? texts[0]
                    : texts.FirstOrDefault(t => t.Alias.Contains(picker.Alias, StringComparison.OrdinalIgnoreCase));
                return new PageContentPicture(
                    picker.Alias, picker.Name, picker.Mandatory, VariesByCulture(picker.Variations), picker.DataTypeKey,
                    alt is null ? null : TextField(alt));
            }),
        ];
    }

    private static PageContentLink[] Links(ComponentIntelligenceEntry element) =>
    [
        .. from property in element.Properties
           let kind = PageLinks.KindOf(property)
           where kind is not null && property.Use != BlockFieldFiller.Never
           select new PageContentLink(
               property.Alias, property.Name, property.Mandatory, VariesByCulture(property.Variations), property.DataTypeKey,
               property.PropertyEditorAlias, kind),
    ];

    private static bool IsAltText(ComponentPropertyIntelligence property) =>
        property.Supported
        && property.Kind is (PropertyEditorKind.ShortText or PropertyEditorKind.LongText)
        && IsAltTextAlias(property.Alias);

    internal static bool IsAltTextAlias(string alias) =>
        AliasWords().Matches(alias).Any(m => m.Value.Equals("alt", StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// A repeating list, such as questions and answers. When several kinds of item are allowed, the one that holds the most
    /// text is used for all of them; an editor can mix in others later.
    /// </summary>
    private static PageContentField? ItemsField(
        ComponentPropertyIntelligence property,
        ComponentIntelligenceCatalogue catalogue,
        List<PageContentGap> gaps)
    {
        BlockEditorIntelligence? editor = catalogue.BlockEditors.FirstOrDefault(e => e.DataTypeKey == property.DataTypeKey);
        if (editor is null)
            return null;

        (BlockTypeIntelligence Block, ComponentIntelligenceEntry Item, PageContentFieldPlan Plan)[] candidates =
        [
            .. from allowed in editor.Blocks
               where property.Kind != PropertyEditorKind.BlockGrid || allowed.AllowAtRoot != false
               join element in catalogue.ElementTypes on allowed.ContentElementTypeKey equals element.Key
               where element.AiMayUse
               let fields = Plan(element, catalogue, allowItems: false)
               where fields.Fields.Count > 0
               select (allowed, element, fields),
        ];
        if (candidates.Length == 0)
            return null;

        (BlockTypeIntelligence block, ComponentIntelligenceEntry item, PageContentFieldPlan plan) =
            candidates.OrderBy(c => c.Plan.Gaps.Any(g => g.Mandatory)).ThenByDescending(c => c.Plan.Fields.Count).First();

        gaps.AddRange(plan.Gaps.Select(g => g with
        {
            PropertyAlias = $"{property.Alias}.{g.PropertyAlias}",
            PropertyName = $"{property.Name}: {g.PropertyName}",
        }));

        int max = editor.UseSingleBlockMode == true ? 1 : Math.Clamp(editor.MaxBlocks ?? MaxItems, 1, MaxItems);
        return new PageContentField
        {
            Key = property.Alias,
            Alias = property.Alias,
            Name = property.Name,
            Help = Help(property),
            Kind = PropertyEditorKind.BlockList,
            Mandatory = property.Mandatory,
            VariesByCulture = VariesByCulture(property.Variations),
            ItemElementTypeKey = item.Key,
            ItemSettingsElementTypeKey = block.SettingsElementTypeKey,
            ItemVariesByCulture = VariesByCulture(item.Variations),
            ItemGridDataTypeKey = property.Kind == PropertyEditorKind.BlockGrid ? property.DataTypeKey : null,
            MinItems = Math.Clamp(Math.Max(editor.MinBlocks ?? 0, property.Mandatory ? 1 : 0), 0, max),
            MaxItems = max,
            ItemFields = plan.Fields,
            ItemPictures = plan.Pictures,
            ItemLinks = plan.Links,
        };
    }

    internal static PageContentField TextField(ComponentPropertyIntelligence property, string? role = null) =>
        new()
        {
            Key = role ?? property.Alias,
            Alias = property.Alias,
            Name = property.Name,
            Help = Help(property),
            Kind = property.Kind,
            Role = role,
            Mandatory = property.Mandatory,
            VariesByCulture = VariesByCulture(property.Variations),
            ValidationRegExp = property.ValidationRegExp,
            MaxChars = property.Constraints?.MaxChars is int max and > 0
                ? max
                : property.Kind switch
                {
                    PropertyEditorKind.RichText => DefaultRichText,
                    PropertyEditorKind.LongText => DefaultLongText,
                    _ => DefaultShortText,
                },
        };

    /// <summary>What AI is told about a field: the person's note, or else the start of the help text.</summary>
    internal static string? Help(ComponentPropertyIntelligence property) =>
        property.Note ?? (property.HelpText is { Length: > MaxHelpText } help ? help[..MaxHelpText] : property.HelpText);

    internal static bool VariesByCulture(string? variations) =>
        variations?.Contains("culture", StringComparison.OrdinalIgnoreCase) == true;

    internal static bool IsTechnical(string alias) =>
        AliasWords().Matches(alias).Any(m => TechnicalWords.Contains(m.Value));

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+")]
    private static partial Regex AliasWords();
}
