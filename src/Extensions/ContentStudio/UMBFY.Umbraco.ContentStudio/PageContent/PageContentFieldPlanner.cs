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
        foreach (ComponentPropertyIntelligence property in element.Properties)
        {
            switch (property.Kind)
            {
                case PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText
                    when property.Supported:
                    if (property.Kind != PropertyEditorKind.RichText && IsTechnical(property.Alias))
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

                case PropertyEditorKind.BlockList when allowItems:
                    if (ItemsField(property, catalogue, gaps) is { } items)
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

        return new PageContentFieldPlan(fields, gaps);

        void Add(string kind, ComponentPropertyIntelligence p) =>
            gaps.Add(new PageContentGap(kind, p.Alias, p.Name, p.Mandatory));

        void AddWhenMandatory(string kind, ComponentPropertyIntelligence p)
        {
            if (p.Mandatory)
                Add(kind, p);
        }
    }

    /// <summary>A repeating list, such as questions and answers, when it can hold only one kind of item.</summary>
    private static PageContentField? ItemsField(
        ComponentPropertyIntelligence property,
        ComponentIntelligenceCatalogue catalogue,
        List<PageContentGap> gaps)
    {
        BlockEditorIntelligence? editor = catalogue.BlockEditors.FirstOrDefault(e => e.DataTypeKey == property.DataTypeKey);
        if (editor is null || editor.Blocks.Count != 1)
            return null;

        BlockTypeIntelligence block = editor.Blocks[0];
        ComponentIntelligenceEntry? item = catalogue.ElementTypes.FirstOrDefault(e => e.Key == block.ContentElementTypeKey);
        if (item is null)
            return null;

        PageContentFieldPlan plan = Plan(item, catalogue, allowItems: false);
        if (plan.Fields.Count == 0)
            return null;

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
            Kind = PropertyEditorKind.BlockList,
            Mandatory = property.Mandatory,
            VariesByCulture = VariesByCulture(property.Variations),
            ItemElementTypeKey = item.Key,
            ItemSettingsElementTypeKey = block.SettingsElementTypeKey,
            ItemVariesByCulture = VariesByCulture(item.Variations),
            MinItems = Math.Clamp(Math.Max(editor.MinBlocks ?? 0, property.Mandatory ? 1 : 0), 0, max),
            MaxItems = max,
            ItemFields = plan.Fields,
        };
    }

    internal static PageContentField TextField(ComponentPropertyIntelligence property, string? role = null) =>
        new()
        {
            Key = role ?? property.Alias,
            Alias = property.Alias,
            Name = property.Name,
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

    internal static bool VariesByCulture(string? variations) =>
        variations?.Contains("culture", StringComparison.OrdinalIgnoreCase) == true;

    internal static bool IsTechnical(string alias) =>
        AliasWords().Matches(alias).Any(m => TechnicalWords.Contains(m.Value));

    [GeneratedRegex("[A-Z]+(?![a-z])|[A-Z]?[a-z]+")]
    private static partial Regex AliasWords();
}
