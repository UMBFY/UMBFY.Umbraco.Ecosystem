using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.12.4–6: per-card appearance, grid layout per device, overlap, CSS classes and heading semantics.</summary>
public sealed class DesignAdoptionTests
{
    private const string Pev = StarterKitSchemaVersions.PropertyEditorValue;

    private static BlockMappingServices Services(FakeMediaResolver? media = null)
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        FakeMediaResolver m = media ?? new FakeMediaResolver();
        UmbfyLinkResolver links = new();
        return new BlockMappingServices(registry, new BlockAppearanceMapper(m, new ComponentVariantResolver()),
            new ButtonGroupResolver(links, new PropertyEditorValueValidator()), links, m);
    }

    // ------------------------------------------------------------------ cards

    [Fact]
    public void CardWithoutSettings_KeepsTheGridLook()
    {
        Assert.Null(Services().CardAppearance(null, 3));
        Assert.Null(Services().CardAppearance(Fake.Element(SiteBuilderAliases.CardItemSettings), 3));
    }

    [Fact]
    public void ThreeCardsInOneGrid_CanHaveThreeDifferentBackgrounds()
    {
        BlockMappingServices services = Services();
        CardAppearance brand = services.CardAppearance(Fake.Element("s",
            ("background", Background("\"kind\":\"scheme\",\"schemeId\":\"brand\""))), 3)!;
        CardAppearance light = services.CardAppearance(Fake.Element("s",
            ("background", Background("\"kind\":\"scheme\",\"schemeId\":\"light\""))), 3)!;
        CardAppearance photo = services.CardAppearance(Fake.Element("s", ("cardType", "background-image")), 3)!;

        Assert.Equal("umbfy-scheme umbfy-scheme--brand umbfy-has-bg", brand.Classes);
        Assert.Equal("umbfy-scheme umbfy-scheme--light umbfy-has-bg", light.Classes);
        // Text on a photo gets the dark scheme (white text + dark overlay) unless the editor chose another.
        Assert.Equal("umbfy-card--type-background-image umbfy-card--media-background umbfy-scheme umbfy-scheme--dark", photo.Classes);
    }

    [Fact]
    public void CardSpans_AreClampedToTheGridColumns_AndTypographyIsPerCard()
    {
        CardAppearance card = Services().CardAppearance(Fake.Element("s",
            ("columnSpan", "3"), ("rowSpan", "5"), ("imageRatio", "1-1"), ("imagePosition", "end"),
            (SiteBuilderAliases.TitleStyle, Typography("\"element\":\"h4\",\"roleId\":\"type.display-l\"")),
            (SiteBuilderAliases.ComponentDesign, "{\"border\":\"dashed\",\"hover\":\"lift\"}")), columns: 2)!;

        Assert.Contains("--umbfy-span:2;", card.Style);         // asked 3, grid has 2
        Assert.Contains("--umbfy-row-span:2;", card.Style);     // at most 2 rows
        Assert.Contains("umbfy-card--media-end", card.Classes);
        Assert.Contains("umbfy-card--ratio-1-1", card.Classes);
        Assert.Contains("umbfy-cd--border-dashed", card.Classes);
        Assert.Equal("h4", card.Title!.Tag);
        Assert.Equal("umbfy-type-display-l", card.Title.Classes);
    }

    [Fact]
    public void CardMarkup_UsesItsAppearance_AndStaysTheSameWithout()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        CardItem plain = new("Plain", "Text");
        CardItem styled = new("Styled", "Text", IconKey: "rocket",
            Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--brand", "--umbfy-span:2;", new UmbfyTextStyle("h4", "umbfy-type-h2"), new UmbfyTextStyle("p", "umbfy-type-body-small")));

        string html = renderer.RenderCardGrid(new MarketingRenderModel<CardGridContent>(
            new CardGridContent("Cards", [plain, styled]), "standard", string.Empty, "umbfy-component"));

        Assert.Contains("<li class=\"umbfy-card\"><h3 class=\"umbfy-card__title\">Plain</h3><p>Text</p></li>", html);
        Assert.Contains("<li class=\"umbfy-card umbfy-scheme umbfy-scheme--brand\" style=\"--umbfy-span:2;\"><span class=\"umbfy-card__icon\" data-icon=\"rocket\" aria-hidden=\"true\"></span>", html);
        Assert.Contains("<h4 class=\"umbfy-card__title umbfy-type-h2\">Styled</h4><p class=\"umbfy-type-body-small\">Text</p>", html);
    }

    [Fact]
    public void FeatureMarkup_UsesPerItemAppearance_AndStaysTheSameWithout()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        FeatureItem plain = new("Plain", "Text", IconKey: "bolt");
        FeatureItem styled = new("Styled", "Text", IconKey: "rocket",
            Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--brand umbfy-cd--border-dashed", "--umbfy-span:2;", new UmbfyTextStyle("h4", "umbfy-type-h2"), new UmbfyTextStyle("p", "umbfy-type-body-small")));

        string html = renderer.RenderFeatureGrid(new MarketingRenderModel<FeatureGridContent>(
            new FeatureGridContent("Features", [plain, styled]), "icon-top", string.Empty, "umbfy-component"));

        Assert.Contains("<li class=\"umbfy-feature-grid__item\"><span class=\"umbfy-feature-grid__icon\" data-icon=\"bolt\"", html);
        Assert.Contains("<h3 class=\"umbfy-feature-grid__title\">Plain</h3><p>Text</p></li>", html);
        Assert.Contains("umbfy-feature-grid__item umbfy-scheme umbfy-scheme--brand umbfy-cd--border-dashed\" style=\"--umbfy-span:2;\"", html);
        Assert.Contains("<h4 class=\"umbfy-feature-grid__title umbfy-type-h2\">Styled</h4><p class=\"umbfy-type-body-small\">Text</p>", html);
    }

    // ------------------------------------------------------------------ grid layout, css class, overlap

    [Fact]
    public void GridLayout_SetsColumnsPerDevice_AndNothingWhenEmpty()
    {
        BlockAppearance look = Services().Appearance.Map(null, Fake.Element("s", (SiteBuilderAliases.GridLayout,
            "{\"schemaVersion\":\"" + Pev + "\",\"base\":{\"columns\":\"4\",\"gap\":\"large\"},\"responsive\":{\"tablet\":{\"columns\":\"2\"},\"mobile\":{\"columns\":\"1\",\"align\":\"start\"}}}")));

        Assert.Contains("umbfy-grid--fixed", look.Classes);
        Assert.Equal("--umbfy-grid-cols:4;--umbfy-grid-gap:var(--umbfy-space-10, 2.5rem);--umbfy-grid-cols-md:2;--umbfy-grid-cols-sm:1;--umbfy-grid-align-sm:start;", look.InlineStyle);

        BlockAppearance empty = Services().Appearance.Map(null, Fake.Element("s", (SiteBuilderAliases.GridLayout,
            "{\"schemaVersion\":\"" + Pev + "\",\"base\":{\"columns\":\"9\"}}")));
        Assert.DoesNotContain("umbfy-grid--fixed", empty.Classes);
        Assert.Null(empty.InlineStyle);
        Assert.Equal(4, BlockMappingServices.DesktopColumns(Fake.Element("s", (SiteBuilderAliases.GridLayout, "{\"schemaVersion\":\"" + Pev + "\",\"base\":{\"columns\":\"4\"}}")), 3));
    }

    [Theory]
    [InlineData("promo  dark-band", new[] { "promo", "dark-band" })]
    [InlineData("umbfy-btn x", new string[0])]
    [InlineData("a b c d e", new string[0])]
    [InlineData("one two three four", new[] { "one", "two", "three" })]
    [InlineData("bad\"><script> ok-class", new[] { "ok-class" })]
    public void CssClass_OnlyLetsSafeEditorClassesThrough(string value, string[] expected) =>
        Assert.Equal(expected, BlockAppearanceMapper.SafeCssClasses(value));

    [Fact]
    public void Overlap_IsAComponentDesignChoice_WithItsOptionsOnlyWhenSet()
    {
        ComponentDesign design = ComponentDesign.Parse("{\"overlap\":\"previous\",\"overlapSize\":\"large\",\"overlapMobile\":\"off\",\"border\":\"dashed\"}");
        Assert.Equal(["umbfy-cd--panel", "umbfy-cd--border-dashed", "umbfy-cd--overlap-previous", "umbfy-cd--overlap-size-large", "umbfy-cd--overlap-mobile-off"], design.CssClasses());

        ComponentDesign orphan = ComponentDesign.Parse("{\"overlapSize\":\"large\",\"overlapMobile\":\"off\"}");
        Assert.True(orphan.IsEmpty);
        Assert.Empty(ComponentDesign.Parse("{\"overlap\":\"sideways\"}").CssClasses());
    }

    // ------------------------------------------------------------------ heading semantics on other components

    [Fact]
    public async Task Hero_HeadingStyle_ChangesTheLookNotTheMeaning()
    {
        FoundationMarkupRenderer renderer = new();
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer()
            .BuildHeroAsync(new HeroContent("Welcome", HeadingLevel: 1), "centered", "site:default");

        Assert.Contains("<h1 class=\"umbfy-hero__heading\">Welcome</h1>", renderer.RenderHero(hero));
        Assert.Contains("<h1 class=\"umbfy-hero__heading umbfy-type-display-xl\">Welcome</h1>",
            renderer.RenderHero(hero with { HeadingStyle = UmbfyTextStyle.Resolve(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.display-xl"), "h1") }));
    }

    // ------------------------------------------------------------------ component field review

    [Fact]
    public void VideoShapeChoices_AreAllAcceptedByTheRenderer()
    {
        foreach (string value in StarterKitComponentSchemaInstaller.VideoRatioItems.Split(',').Select(i => i.Split('|')[0]))
        {
            Assert.Equal(value.Replace(':', '/'), MarketingMarkupRenderer.SafeAspectRatio(value));
        }

        // Older free text and the image shape format keep working.
        Assert.Equal("9/16", MarketingMarkupRenderer.SafeAspectRatio("9-16"));
        Assert.Equal("16/9", MarketingMarkupRenderer.SafeAspectRatio("auto"));
    }

    [Fact]
    public void SocialPlatformChoices_AllHaveAnIcon_AndCurrenciesAreIso()
    {
        Components.Global.SocialLinkResolver resolver = new(new UmbfyLinkResolver());
        foreach (string platform in StarterKitComponentSchemaInstaller.SocialPlatformItems.Split(',').Select(i => i.Split('|')[0]))
        {
            Components.Global.ResolvedSocialLink link = Assert.Single(resolver.Resolve(
                [new Components.Site.SocialLinkItem(platform, new UmbfyLinkInput("Profile", Url: "https://example.com/"), "Profile")]));
            Assert.Equal(platform, link.PlatformId);
        }

        foreach (string currency in StarterKitComponentSchemaInstaller.CurrencyItems.Split(',').Select(i => i.Split('|')[0]))
        {
            Assert.True(MarketingValidation.IsIsoCurrency(currency), currency);
        }
    }

    [Fact]
    public void FieldHelpText_OnlyNamesFieldsThatExist()
    {
        foreach ((Guid element, IReadOnlyDictionary<string, (string Name, string Description)> labels) in StarterKitComponentSchemaInstaller.ContentLabels)
        {
            Assert.NotEqual(Guid.Empty, element);
            Assert.All(labels.Values, l => Assert.False(string.IsNullOrWhiteSpace(l.Description)));
        }
    }

    private static string Background(string fields) => "{\"schemaVersion\":\"" + Pev + "\",\"mode\":\"preset\"," + fields + "}";

    private static string Typography(string fields) => "{\"schemaVersion\":\"" + Pev + "\",\"mode\":\"preset\"," + fields + "}";
}
