using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-NEXT-01: playground taxonomy and catalogue enrichment.</summary>
public sealed class ComponentPlaygroundTests
{
    private static ComponentPlayground Create()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        return new ComponentPlayground(registry);
    }

    [Fact]
    public void Groups_MatchSkNextTaxonomy()
    {
        ComponentPlayground playground = Create();
        Assert.Equal(
            ["layout", "content", "media", "navigation", "interactive", "forms", "integrations", "commerce"],
            playground.Groups.Select(g => g.Id).ToArray());
    }

    [Fact]
    public void RegisteredComponents_AreValidatedAndMapped()
    {
        ComponentPlayground playground = Create();
        IReadOnlyList<ComponentPlaygroundEntry> registered = playground.GetEntries().Where(e => e.Registered).ToArray();

        Assert.Equal(37, registered.Count); // 0.100: + Instagram Feed; 0.101: + HTML Embed; 0.102: + Site Map; + Hero Slider
        Assert.All(registered, e => Assert.Equal(ComponentValidationStatus.Validated, e.ValidationStatus));
        Assert.Contains(registered, e => e.Id == StarterKitConstants.HeroComponentId && e.PlaygroundGroup == "content");
        Assert.Contains(registered, e => e.Id == StarterKitConstants.PricingTableComponentId && e.PlaygroundGroup == "commerce");
        Assert.Contains(registered, e => e.Id == StarterKitConstants.FaqAccordionComponentId && e.PlaygroundGroup == "interactive");
    }

    [Fact]
    public void UtilityAndPlannedEntries_AppearInFormsAndIntegrations()
    {
        ComponentPlayground playground = Create();
        Assert.Contains(playground.GetEntries("forms"), e => e.Id == "umbfy.utility.contact-form" && !e.Registered);
        Assert.Contains(playground.GetEntries("integrations"), e => e.Id == "umbfy.planned.maps" && e.ValidationStatus == ComponentValidationStatus.Planned);
    }

    [Fact]
    public void Search_FiltersByNameAndAlias()
    {
        ComponentPlayground playground = Create();
        Assert.Contains(playground.GetEntries(query: "hero"), e => e.Id == StarterKitConstants.HeroComponentId);
        Assert.Contains(playground.GetEntries(query: "umbfyPricing"), e => e.Id == StarterKitConstants.PricingTableComponentId);
        Assert.Empty(playground.GetEntries(query: "zzzz-not-a-component"));
    }

    [Fact]
    public void TryGet_ResolvesByIdOrElementAlias()
    {
        ComponentPlayground playground = Create();
        Assert.Equal(StarterKitConstants.TextSectionComponentId, playground.TryGet(StarterKitConstants.TextSectionComponentId)?.Id);
        Assert.Equal(StarterKitConstants.TextSectionComponentId, playground.TryGet("umbfyTextSection")?.Id);
        Assert.Null(playground.TryGet("missing.component"));
    }
}
