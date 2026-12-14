using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #435: the shared Item Accessibility composition. The link model has carried an accessible label since
/// the link editor shipped and the button renderer honours it, but no item type exposed the field and the item
/// renderers dropped it, so an editor could not name a "Read more" link for a screen reader.
/// </summary>
public sealed class ItemAccessibilityTests
{
    private static string Render(params CardItem[] cards) =>
        new MarketingMarkupRenderer(new FoundationMarkupRenderer(), new UmbfyLinkResolver())
            .RenderCardGrid(new MarketingRenderModel<CardGridContent>(
                new CardGridContent("Cards", cards),
                "standard",
                string.Empty,
                "umbfy-component"));

    private static UmbfyLinkInput Link(string label, string? accessible = null) =>
        new(label, Url: "/case-studies/northwind", AriaLabel: accessible);

    [Fact]
    public void TheCompositionIsStable_AndUsesTheAliasTheButtonAlreadyUses()
    {
        Assert.Equal("umbfyItemAccessibility", ComponentSchemaAliases.ItemAccessibilityComposition);
        Assert.Equal("accessibleLabel", ComponentSchemaAliases.AccessibleLabelAlias);
        Assert.Equal(
            Guid.Parse("a1000001-0007-4000-8000-000000000052"),
            ComponentSchemaAliases.ItemAccessibilityCompositionKey);
    }

    [Fact]
    public void ItAttachesOnlyToItemsWhoseRenderedLinkHonoursTheLabel()
    {
        Guid[] targets = StarterKitComponentSchemaInstaller.ItemAccessibilityTargets;
        Assert.Equal(targets.Length, targets.Distinct().Count());

        Assert.Contains(ComponentSchemaAliases.CardItemKey, targets);
        Assert.Contains(ComponentSchemaAliases.FeatureItemKey, targets);
        Assert.Contains(ComponentSchemaAliases.CaseStudyItemKey, targets);

        // The Button element has owned the field all along; a second owner would be a duplicate alias.
        Assert.DoesNotContain(ComponentSchemaAliases.ButtonElementKey, targets);

        // Social links build their own label from the member's name, so the field would do nothing there.
        Assert.DoesNotContain(ComponentSchemaAliases.SocialLinkKey, targets);
    }

    [Fact]
    public void AnAccessibleLabel_IsAnnouncedInsteadOfTheLinkText()
    {
        string html = Render(new CardItem("Read more", Link: Link("Read more", "Read the Northwind case study")));

        Assert.Contains("aria-label=\"Read the Northwind case study\"", html, StringComparison.Ordinal);
        Assert.Contains(">Read more</a>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAccessibleLabel_IsEncoded()
    {
        string html = Render(new CardItem("Read more", Link: Link("Read more", "Tom & Jerry <script>")));

        Assert.Contains("aria-label=\"Tom &amp; Jerry &lt;script&gt;\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ALabelThatOnlyRepeatsTheLinkText_AddsNoAttribute()
    {
        Assert.DoesNotContain(
            "aria-label",
            Render(new CardItem("Read more", Link: Link("Read more", "  Read more  "))),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemWithoutALabel_RendersExactlyAsBefore()
    {
        string withLabel = Render(new CardItem("Read more", Link: Link("Read more")));

        Assert.DoesNotContain("aria-label", withLabel, StringComparison.Ordinal);
        Assert.Contains("<a href=\"/case-studies/northwind\"", withLabel, StringComparison.Ordinal);
    }

    [Fact]
    public void AnItemWithNoLink_HasNoLinkToName() =>
        Assert.Null(SiteBuilder.Rendering.BlockMappingServices.ItemLink(Fake.Element("item", ("title", "Northwind"))));
}
