using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>Card Background: the card's own colour or picture, with the block's Background around it.</summary>
public sealed class CardBackgroundTests
{
    private static readonly BlockAppearanceMapper Mapper = new(new FakeMediaResolver(), new ComponentVariantResolver());

    private static BlockAppearance Map(IComponentDescriptor? component, params (string Alias, object? Value)[] values) =>
        Mapper.Map(component, Fake.Element("s", values));

    private static string Background(string body) => "{\"schemaVersion\":\"1\",\"mode\":\"preset\"," + body + "}";

    private static (string, object?) Card(string body) => (SiteBuilderAliases.CardBackground, Background(body));

    private static (string, object?) Band(string body) => ("background", Background(body));

    private static (string, object?) Design(string json) => (SiteBuilderAliases.ComponentDesign, json);

    [Fact]
    public void WithoutOne_NothingChanges()
    {
        BlockAppearance plain = Map(null, Band("\"kind\":\"scheme\",\"schemeId\":\"dark\""), Design("{\"preset\":\"card\"}"));
        BlockAppearance empty = Map(null, Band("\"kind\":\"scheme\",\"schemeId\":\"dark\""), Design("{\"preset\":\"card\"}"), Card("\"kind\":\"inherit\""));
        Assert.Equal(plain.ClassAttribute, empty.ClassAttribute);
        Assert.Equal(plain.InlineStyle, empty.InlineStyle);
        Assert.DoesNotContain("umbfy-panel-painted", plain.Classes);
    }

    [Fact]
    public void TheCardDecidesTheText_AndTheBackgroundIsPaintAroundIt()
    {
        BlockAppearance look = Map(null,
            Band("\"kind\":\"scheme\",\"schemeId\":\"dark\""), Card("\"kind\":\"scheme\",\"schemeId\":\"light\""), Design("{\"preset\":\"elevated\",\"shadow\":\"soft\"}"));
        Assert.Contains("umbfy-panel-painted", look.Classes);
        Assert.Contains("umbfy-cd--panel", look.Classes);
        Assert.Contains("umbfy-scheme--light", look.Classes);
        Assert.DoesNotContain("umbfy-scheme--dark", look.Classes);
        Assert.DoesNotContain("umbfy-on-dark", look.Classes);
        // The look keeps its shape; the classes that colour its text for a light or dark panel stay out.
        Assert.Contains("umbfy-cd--painted-elevated", look.Classes);
        Assert.Contains("umbfy-cd--shadow-soft", look.Classes);
        Assert.DoesNotContain("umbfy-cd--preset-elevated", look.Classes);
        Assert.Contains("--umbfy-panel-color:var(--umbfy-scheme-light-bg);", look.InlineStyle, StringComparison.Ordinal);
        Assert.Contains("--umbfy-band-paint:none center / cover no-repeat var(--umbfy-scheme-dark-bg);", look.InlineStyle, StringComparison.Ordinal);
    }

    [Fact]
    public void ADarkColourNeedsNoPanelChoice_AndHasLightText()
    {
        BlockAppearance look = Map(new CtaBannerComponent(), Card("\"kind\":\"custom\",\"customColor\":\"#123456\""));
        Assert.Contains("umbfy-cd--panel", look.Classes);
        Assert.Contains("umbfy-cd--painted-card", look.Classes);
        Assert.Contains("umbfy-on-dark", look.Classes);
        Assert.Contains("--umbfy-panel-color:#123456;", look.InlineStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("background-color:", look.InlineStyle, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-band-painted", look.Classes); // the CTA's own brand band shows around it
    }

    [Fact]
    public void AHerosBackgroundPaintsItsCardAlready() =>
        Assert.DoesNotContain("umbfy-panel-painted", Map(new HeroComponent(), Card("\"kind\":\"scheme\",\"schemeId\":\"dark\"")).Classes);

    [Fact]
    public void AMissingImage_KeepsTheThemesPanel() =>
        Assert.DoesNotContain("umbfy-panel-painted", Map(null, Card("\"kind\":\"media\"")).Classes);
}
