namespace UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

/// <summary>
/// Deterministic component-purpose identifiers. Suggestions are heuristic and kit-agnostic —
/// never require Starter Kit aliases.
/// </summary>
public static class ComponentPurposeIds
{
    public const string Hero = "hero";
    public const string Introduction = "introduction";
    public const string RichContent = "rich-content";
    public const string ServiceGrid = "service-grid";
    public const string Faq = "faq";
    public const string Cta = "cta";
    public const string Testimonials = "testimonials";
    public const string LayoutContainer = "layout-container";
    public const string Generic = "generic";

    public static readonly IReadOnlyList<string> All =
    [
        Hero,
        Introduction,
        RichContent,
        ServiceGrid,
        Faq,
        Cta,
        Testimonials,
        LayoutContainer,
        Generic,
    ];
}
