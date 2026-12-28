using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;
using Editors = Umbraco.Cms.Core.Constants.PropertyEditors.Aliases;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>Who fills a field of a block. Read from the plan that page writing follows, so what people see is what happens.</summary>
public static class BlockFieldFiller
{
    /// <summary>AI writes or picks the value.</summary>
    public const string Ai = "ai";

    /// <summary>A picture or link that the reviewer chooses before the page is created.</summary>
    public const string Choice = "choice";

    /// <summary>An editor fills it on the page. AI does not write or improve it, but a translation includes it.</summary>
    public const string You = "you";

    /// <summary>Keeps the value the site gives to a new block.</summary>
    public const string Default = "default";

    /// <summary>Content Studio never changes it. A translated page gets the same value.</summary>
    public const string Never = "never";

    internal static ComponentIntelligenceEntry Describe(ComponentIntelligenceEntry element, ComponentIntelligenceCatalogue catalogue)
    {
        PageContentFieldPlan plan = PageContentFieldPlanner.Plan(element, catalogue);
        HashSet<string> written = [.. plan.Fields.Select(f => f.Alias)];
        HashSet<string> chosen = [.. plan.Pictures.Select(p => p.Alias), .. plan.Links.Select(l => l.Alias)];
        return element with
        {
            Properties =
            [
                .. element.Properties.Select(p => p with
                {
                    FilledBy = written.Contains(p.Alias) ? Ai
                        : chosen.Contains(p.Alias) ? Choice
                        : p.Use is You or Never ? p.Use
                        : p.Kind is PropertyEditorKind.Boolean || (!p.Mandatory && p.Kind is PropertyEditorKind.Dropdown or PropertyEditorKind.CheckboxList
                            or PropertyEditorKind.Numeric or PropertyEditorKind.DateTime) ? Default
                        : You,
                }),
            ],
        };
    }

    /// <summary>What a person can choose for a field, with what happens automatically first. Empty when there is no choice.</summary>
    internal static IReadOnlyList<string> Uses(ComponentPropertyIntelligence property) => property.FilledBy switch
    {
        Ai => property.Kind == PropertyEditorKind.Dropdown ? [Ai, You] : [Ai, You, Never],
        Choice => [Choice, Never],

        // Its name looks like a setting. A person can know better, except for a picture that AI has not seen.
        You when property is { Supported: true, Kind: PropertyEditorKind.ShortText or PropertyEditorKind.LongText } =>
            PageContentFieldPlanner.IsAltTextAlias(property.Alias) ? [You, Never] : [You, Ai, Never],
        You when property.Kind is PropertyEditorKind.BlockList or PropertyEditorKind.BlockGrid
            || property.PropertyEditorAlias == Editors.MultipleTextstring => [You, Never],
        _ => [],
    };
}
