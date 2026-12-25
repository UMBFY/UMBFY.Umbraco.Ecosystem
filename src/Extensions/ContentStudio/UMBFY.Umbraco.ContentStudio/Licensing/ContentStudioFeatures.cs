using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Licensing;

/// <summary>
/// One thing that a plan includes or not. Its key is written into licences and plans, so it is never renamed. A core
/// feature is in every plan, also the free one.
/// </summary>
public sealed record ContentStudioFeature(string Key, string Name, string Group, bool Core = false);

/// <summary>
/// What a plan can include. Reading a site (inventory, content check, SEO score) needs no plan at all. The UMBFY portal
/// uses a copy of this list; see the PortalCapabilityCatalog test.
/// </summary>
public static class ContentStudioFeatures
{
    public const string Text = "content-studio.text";
    public const string Pages = "content-studio.pages";
    public const string Translation = "content-studio.translation";
    public const string Pictures = "content-studio.pictures";
    public const string BrandVoice = "content-studio.brand-voice";
    public const string Routing = "content-studio.routing";

    public static IReadOnlyList<ContentStudioFeature> All { get; } =
    [
        new(Text, "Better text and SEO for existing pages, and field mapping", "Basics", Core: true),
        new(Pages, "Whole pages with Block Grid", "Pages"),
        new(Translation, "Translation", "Pages"),
        new(Pictures, "Pictures made by AI", "Pages"),
        new(BrandVoice, "Business profile and brand voice", "Quality"),
        new(Routing, "AI model for each task, with fallback", "AI"),
    ];

    public static ContentStudioFeature Get(string key) => All.Single(f => f.Key == key);

    /// <summary>Everything that has to be in the plan for this job.</summary>
    internal static IEnumerable<string> For(GenerationJobDto job)
    {
        yield return job.JobType switch
        {
            PagePlanJobTypes.PagePlan or PagePlanJobTypes.PageContent => Pages,
            PagePlanJobTypes.Translation => Translation,
            PagePlanJobTypes.Picture => Pictures,
            BusinessDiscoveryJobTypes.BusinessDiscovery => BrandVoice,
            _ => Text,
        };
        if (BusinessAwareJobContextResolver.ExpectsBusinessContext(null, job))
            yield return BrandVoice;
    }
}

/// <summary>
/// The numbers that a plan can limit. The numbers themselves are part of the plan in the UMBFY portal and arrive with the
/// licence, never from this package. A plan that does not mention a key has no limit.
/// </summary>
public static class ContentStudioLimits
{
    /// <summary>New and translated pages in total, counted by the portal.</summary>
    public const string Pages = ContentStudioFeatures.Pages;

    /// <summary>AI connections that are switched on at the same time.</summary>
    public const string Connections = "content-studio.connections";
}
