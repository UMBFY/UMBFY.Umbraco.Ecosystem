using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>Who fills a field of a block. Read from the plan that page writing follows, so what people see is what happens.</summary>
public static class BlockFieldFiller
{
    /// <summary>AI writes or picks the value.</summary>
    public const string Ai = "ai";

    /// <summary>A picture or link that the reviewer chooses before the page is created.</summary>
    public const string Choice = "choice";

    /// <summary>An editor fills it on the page.</summary>
    public const string You = "you";

    /// <summary>Keeps the value the site gives to a new block.</summary>
    public const string Default = "default";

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
                        : p.Kind is PropertyEditorKind.Boolean || (!p.Mandatory && p.Kind is PropertyEditorKind.Dropdown or PropertyEditorKind.CheckboxList
                            or PropertyEditorKind.Numeric or PropertyEditorKind.DateTime) ? Default
                        : You,
                }),
            ],
        };
    }
}
