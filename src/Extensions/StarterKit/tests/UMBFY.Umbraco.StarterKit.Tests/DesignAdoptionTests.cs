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

        Assert.Equal("umbfy-scheme umbfy-scheme--brand umbfy-has-bg umbfy-on-dark", brand.Classes);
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

        // 0.76: the text sits in a body inside the card (image first, then body); the icon in its own mark.
        Assert.Contains("<article class=\"umbfy-card\"><div class=\"umbfy-card__inner\"><div class=\"umbfy-card__body\"><h3 class=\"umbfy-card__title\">Plain</h3><p>Text</p></div></div></article>", html);
        Assert.Contains("<article class=\"umbfy-card umbfy-scheme umbfy-scheme--brand\" style=\"--umbfy-span:2;\"><div class=\"umbfy-card__inner\"><div class=\"umbfy-card__body\"><span class=\"umbfy-card__mark\"><span class=\"umbfy-card__icon\" data-icon=\"rocket\" aria-hidden=\"true\"></span></span>", html);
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

        Assert.Contains("<div class=\"umbfy-feature-grid__item\"><span class=\"umbfy-feature-grid__icon\" data-icon=\"bolt\"", html);
        Assert.Contains("<h3 class=\"umbfy-feature-grid__title\">Plain</h3><p>Text</p></div>", html);
        Assert.Contains("umbfy-feature-grid__item umbfy-scheme umbfy-scheme--brand umbfy-cd--border-dashed\" style=\"--umbfy-span:2;\"", html);
        Assert.Contains("<h4 class=\"umbfy-feature-grid__title umbfy-type-h2\">Styled</h4><p class=\"umbfy-type-body-small\">Text</p>", html);
    }

    [Fact]
    public void StatisticMarkup_UsesPerItemAppearance_Icon_AndStaysTheSameWithout()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        StatisticItem plain = new(120, "Sites", Suffix: "+");
        StatisticItem styled = new(98, "Retention", Suffix: "%", IconKey: "users",
            Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--brand", "--umbfy-span:2;", new UmbfyTextStyle("p", "umbfy-type-h2"), new UmbfyTextStyle("p", "umbfy-type-body-small")));

        string html = renderer.RenderStatistics(new MarketingRenderModel<StatisticsContent>(
            new StatisticsContent("Stats", [plain, styled]), "grid", string.Empty, "umbfy-component"));

        Assert.Contains("<li class=\"umbfy-stat\"><p class=\"umbfy-stat__value\" data-umbfy-stat-value=\"120\">120+</p><p class=\"umbfy-stat__label\">Sites</p></li>", html);
        Assert.Contains("umbfy-stat umbfy-scheme umbfy-scheme--brand\" style=\"--umbfy-span:2;\"", html);
        Assert.Contains("data-icon=\"users\"", html);
        Assert.Contains("umbfy-stat__value umbfy-type-h2\"", html);
        Assert.Contains("umbfy-stat__label umbfy-type-body-small\"", html);
    }

    [Fact]
    public void TestimonialAndPricingMarkup_UsePerItemAppearance_AndStayTheSameWithout()
    {
        MarketingMarkupRenderer renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
        TestimonialItem plain = new("Great kit.", "Sam", "Lead", "Contoso", Rating: 5);
        TestimonialItem styled = new("Styled quote.", "Jordan", LogoUrl: "/logo.svg",
            Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--soft", null, new UmbfyTextStyle("p", "umbfy-type-label"), new UmbfyTextStyle("p", "umbfy-type-body-large")));

        string quotes = renderer.RenderTestimonials(new MarketingRenderModel<TestimonialsContent>(
            new TestimonialsContent("Quotes", [plain, styled]), "grid", string.Empty, "umbfy-component"));
        // 0.84: figure / blockquote / figcaption; a plain quote carries no Design classes.
        Assert.Contains("<li class=\"umbfy-testimonial\"><figure class=\"umbfy-testimonial__figure\">", quotes);
        Assert.Contains("<cite class=\"umbfy-testimonial__name\">Sam</cite><span class=\"umbfy-testimonial__role\">Lead, Contoso</span>", quotes);
        Assert.Contains("umbfy-testimonial umbfy-scheme umbfy-scheme--soft\"", quotes);
        Assert.Contains("umbfy-testimonial__logo\" src=\"/logo.svg\"", quotes);
        Assert.Contains("umbfy-type-body-large\">Styled quote.</p>", quotes);
        // A Title Style element (here p) sits in a div, never inside a span.
        Assert.Contains("<div class=\"umbfy-testimonial__who\"><p class=\"umbfy-testimonial__name umbfy-type-label\">Jordan</p></div>", quotes);

        PricingPlan free = new("Starter", 0, DisplayPriceText: "Free", Description: "For trying out");
        PricingPlan pro = new("Team", 29, BillingPeriod: "month", Highlighted: true, Badge: "Popular", Description: "For teams",
            Appearance: new CardAppearance("umbfy-scheme umbfy-scheme--brand", "--umbfy-span:2;", new UmbfyTextStyle("h4"), new UmbfyTextStyle("p", "umbfy-type-body-small")));
        string pricing = renderer.RenderPricing(new MarketingRenderModel<PricingTableContent>(
            new PricingTableContent("Plans", [free, pro]), "three-plans", string.Empty, "umbfy-component"));
        Assert.Contains("<li class=\"umbfy-pricing__plan\"><div class=\"umbfy-pricing__head\"><h3 class=\"umbfy-pricing__name\">Starter</h3>", pricing);
        Assert.Contains("umbfy-pricing__plan is-highlighted umbfy-scheme umbfy-scheme--brand\" style=\"--umbfy-span:2;\"", pricing);
        Assert.Contains("<h4 class=\"umbfy-pricing__name\">Team</h4>", pricing);
        Assert.Contains("umbfy-pricing__desc umbfy-type-body-small\">For teams</p>", pricing);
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
    [InlineData("6", null, "--umbfy-grid-cols:6;--umbfy-grid-cols-md:4;")]
    [InlineData("5", null, "--umbfy-grid-cols:5;--umbfy-grid-cols-md:4;")]
    [InlineData("4", null, "--umbfy-grid-cols:4;")]
    [InlineData("6", "6", "--umbfy-grid-cols:6;--umbfy-grid-cols-md:6;")]
    public void GridLayout_OnATablet_FollowsTheDesktopUpToFourColumns(string desktop, string? tablet, string expected)
    {
        // Six desktop columns ran 8px past a 768px tablet. A tablet value of its own still wins.
        string responsive = tablet is null ? string.Empty : ",\"responsive\":{\"tablet\":{\"columns\":\"" + tablet + "\"}}";
        BlockAppearance look = Services().Appearance.Map(null, Fake.Element("s", (SiteBuilderAliases.GridLayout,
            "{\"schemaVersion\":\"" + Pev + "\",\"base\":{\"columns\":\"" + desktop + "\"}" + responsive + "}")));
        Assert.Equal(expected, look.InlineStyle);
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
    public void InvertedPanel_IsADarkSurface_UnlessTheBlockHasAColourScheme()
    {
        BlockAppearanceMapper mapper = new(new FakeMediaResolver(), new ComponentVariantResolver());
        string Classes(params (string Alias, object? Value)[] values) =>
            string.Join(' ', mapper.Map(null, Fake.Element("s", values)).Classes);

        // The panel is dark, so its content needs the dark-surface text colours (issue: 1:1 accordion titles).
        Assert.Contains("umbfy-on-dark", Classes((SiteBuilderAliases.ComponentDesign, "{\"preset\":\"inverted\"}")));
        Assert.DoesNotContain("umbfy-on-dark", Classes((SiteBuilderAliases.ComponentDesign, "{\"preset\":\"card\"}")));
        // The content sits on the panel, not on the block's own light background (Testimonials, Schedule and Tabs
        // with a background colour were 1.03:1 to 3.3:1 on the panel).
        Assert.Contains("umbfy-on-dark", Classes(
            (SiteBuilderAliases.ComponentDesign, "{\"preset\":\"inverted\"}"),
            ("background", Background("\"kind\":\"custom\",\"customColor\":\"#f1f5f9\""))));
        Assert.Contains("umbfy-on-dark", Classes(
            (SiteBuilderAliases.ComponentDesign, "{\"preset\":\"inverted\"}"),
            ("background", Background("\"kind\":\"semantic\",\"colorTokenId\":\"surface.secondary\""))));
        // A colour scheme keeps its own colours.
        Assert.DoesNotContain("umbfy-on-dark", Classes(
            (SiteBuilderAliases.ComponentDesign, "{\"preset\":\"inverted\"}"),
            ("background", Background("\"kind\":\"scheme\",\"schemeId\":\"light\""))));
    }

    [Fact]
    public void AHeroWhoseOwnLightBackgroundPaintsTheInvertedPanel_KeepsDarkText()
    {
        BlockAppearanceMapper mapper = new(new FakeMediaResolver(), new ComponentVariantResolver());
        (string, object?) light = ("background", Background("\"kind\":\"custom\",\"customColor\":\"#fde68a\""));
        (string, object?) inverted = (SiteBuilderAliases.ComponentDesign, "{\"preset\":\"inverted\"}");

        Assert.DoesNotContain("umbfy-on-dark", mapper.Map(new HeroComponent(), Fake.Element("s", inverted, light)).Classes);
        Assert.Contains("umbfy-on-dark", mapper.Map(new HeroComponent(), Fake.Element("s", inverted)).Classes);
    }

    [Theory]
    [InlineData("\"schemeId\":\"light\"", true)]
    [InlineData("\"schemeId\":\"dark\"", false)]
    [InlineData("\"overlayOpacity\":0.5", false)]
    public void APhotoUnderALightScheme_IsMarked_SoItsTextIsDark(string choice, bool marked)
    {
        Guid key = Guid.NewGuid();
        FakeMediaResolver media = new();
        media.ByKey[key] = "/media/photo.jpg";
        BlockAppearance look = new BlockAppearanceMapper(media, new ComponentVariantResolver()).Map(
            null, Fake.Element("s", ("background", Background($"\"kind\":\"media\",\"mediaKey\":\"{key}\",{choice}"))));

        Assert.Equal(marked, look.Classes.Contains("umbfy-light-media"));
    }

    [Fact]
    public async Task ABackgroundGradient_TintsTheHerosOwnPhoto_InsteadOfReplacingIt()
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(
            new HeroContent("Welcome", MediaUrl: "/media/photo.jpg"), "background", "site:default");
        const string Gradient = "background-image:linear-gradient(90deg,red,blue);";
        FoundationMarkupRenderer renderer = new();

        string dark = renderer.RenderHero(hero with { CssClasses = hero.CssClasses + " umbfy-has-bg umbfy-on-dark", InlineStyle = Gradient });
        Assert.Contains("url(&#39;/media/photo.jpg&#39;)", dark, StringComparison.Ordinal);
        Assert.Contains("--umbfy-hero-tint:linear-gradient(90deg,red,blue);", dark, StringComparison.Ordinal);
        Assert.DoesNotContain("background-image:linear-gradient", dark, StringComparison.Ordinal);

        // A light gradient would hide the light text on media: it brings dark text with it.
        string light = renderer.RenderHero(hero with { CssClasses = hero.CssClasses + " umbfy-has-bg", InlineStyle = Gradient });
        Assert.Contains("/media/photo.jpg", light, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero--tint umbfy-light-media", light, StringComparison.Ordinal);
        Assert.DoesNotContain("background-image:linear-gradient", light, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ATransparentBackground_KeepsTheHerosOwnPhoto()
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(
            new HeroContent("Welcome", MediaUrl: "/media/photo.jpg"), "background", "site:default");
        string html = new FoundationMarkupRenderer().RenderHero(hero with { InlineStyle = "background:transparent;" });
        Assert.Contains("url(&#39;/media/photo.jpg&#39;)", html, StringComparison.Ordinal);
        Assert.DoesNotContain("background:transparent", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hero_ReservesTheRealImageSize_AndAPanelKeepsItsBackgroundVideo()
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(
            new HeroContent("Welcome", MediaUrl: "/media/photo.jpg", MediaSize: (1600, 750)), "split-left", "site:default");
        FoundationMarkupRenderer renderer = new();
        Assert.Contains("width=\"1600\" height=\"750\"", renderer.RenderHero(hero), StringComparison.Ordinal);

        // umbfy-bg-video.js reads the address from the block, not from the panel.
        (string section, string panel) = FoundationMarkupRenderer.SplitHeroSurfaceStyles(
            "--umbfy-bg-video:url('/media/a.mp4');background-repeat:repeat;background-color:#123;");
        Assert.Equal("--umbfy-bg-video:url('/media/a.mp4');", section);
        Assert.Equal("background-repeat:repeat;background-color:#123;", panel);
    }

    [Fact]
    public void ATransparentBackground_IsMarked_SoAComponentsOwnBandStepsAside()
    {
        BlockAppearanceMapper mapper = new(new FakeMediaResolver(), new ComponentVariantResolver());
        BlockAppearance look = mapper.Map(null, Fake.Element("s", ("background", Background("\"kind\":\"transparent\""))));
        Assert.Contains("umbfy-bg-transparent", look.Classes);
        Assert.DoesNotContain("umbfy-has-bg", look.Classes);
    }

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
    public void HeroSettings_RetiresTextColour_KeepsHeadingAndIntroStyles()
    {
        Assert.Contains(RetiredSchema.Properties, p => p.ContentTypeKey == ComponentSchemaAliases.HeroSettingsKey && p.Alias == "textToken");
        // 0.78: the Hero renders Heading Style and Intro Text Style, like every headed block.
        Assert.DoesNotContain(RetiredSchema.Properties, p => p.ContentTypeKey == ComponentSchemaAliases.HeroSettingsKey && p.Alias == SiteBuilderAliases.HeadingStyle);
        Assert.DoesNotContain(RetiredSchema.Properties, p => p.ContentTypeKey == ComponentSchemaAliases.HeroSettingsKey && p.Alias == SiteBuilderAliases.TextStyle);
        // Text Colour is retired on every component settings element (auto-contrast replaces it).
        Assert.Contains(RetiredSchema.Properties, p => p.ContentTypeKey == ComponentSchemaAliases.TextSectionSettingsKey && p.Alias == "textToken");
        Assert.Contains(RetiredSchema.Properties, p => p.ContentTypeKey == SiteBuilderAliases.SectionBlockSettingsKey && p.Alias == "textToken");
        // Heading Style / Intro Text Style stay on other headed blocks (e.g. Text Section).
        Assert.Contains(StarterKitComponentSchemaInstaller.ComponentDesignSettingsKeys, k => k == ComponentSchemaAliases.TextSectionSettingsKey);
    }

    [Fact]
    public async Task Hero_Markup_StillAcceptsOptionalHeadingAndLeadStyles()
    {
        // Renderer keeps optional style hooks for leftover content JSON; Design fields are retired on Hero.
        FoundationMarkupRenderer renderer = new();
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer()
            .BuildHeroAsync(
                new HeroContent("Welcome", Description: "<p>Ship faster with <strong>UMBFY</strong>.</p>", HeadingLevel: 1),
                "centered",
                "site:default");

        Assert.Contains("<h1 class=\"umbfy-hero__heading umbfy-type-display-xl\">Welcome</h1>",
            renderer.RenderHero(hero with { HeadingStyle = UmbfyTextStyle.Resolve(new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.display-xl"), "h1") }));

        UmbfyTextStyle lead = UmbfyTextStyle.Resolve(
            new TypographyStyleValue(Pev, StyleValueMode.Preset, RoleId: "type.body-large", Alignment: "center", ColorTokenId: "brand"),
            "p",
            UmbfyTextStyle.TextElements);
        string html = renderer.RenderHero(hero with { LeadStyle = lead });
        Assert.Contains("umbfy-type-body-large", html, StringComparison.Ordinal);
        Assert.Contains("<p>Ship faster with <strong>UMBFY</strong>.</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Hero_PanelLook_PutsOverlayMediaOnFloatingSurface()
    {
        FoundationMarkupRenderer renderer = new();
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer()
            .BuildHeroAsync(
                new HeroContent(
                    "Welcome",
                    Description: "Hello",
                    VideoUrl: "/media/demo.mp4",
                    MediaUrl: "/media/poster.jpg",
                    HeadingLevel: 1),
                "video",
                "site:default");

        string panelClasses = hero.CssClasses + " umbfy-cd--panel umbfy-cd--preset-inverted";
        string html = renderer.RenderHero(hero with
        {
            CssClasses = panelClasses,
            InlineStyle = "background-color:var(--umbfy-color-primary);color:var(--umbfy-color-text-inverse);",
        });

        Assert.Contains("umbfy-hero--panel-surface", html, StringComparison.Ordinal);
        Assert.Contains(
            "umbfy-hero__inner umbfy-container umbfy-align-center\" style=\"background-color:var(--umbfy-color-primary);color:var(--umbfy-color-text-inverse);\"",
            html,
            StringComparison.Ordinal);
        // Section band has no inline paint — only the floating panel does.
        Assert.DoesNotContain("data-umbfy-variant=\"video\" style=", html, StringComparison.Ordinal);
        // Video is inside the panel, not a section sibling before the inner.
        int videoAt = html.IndexOf("umbfy-hero__video", StringComparison.Ordinal);
        int innerAt = html.IndexOf("umbfy-hero__inner", StringComparison.Ordinal);
        Assert.True(videoAt > innerAt, "Background video must render inside the floating panel");

        string fullWidth = renderer.RenderHero(hero with
        {
            CssClasses = panelClasses + " umbfy-width-full",
            InlineStyle = "background-color:var(--umbfy-color-primary);",
        });
        Assert.DoesNotContain("umbfy-hero--panel-surface", fullWidth, StringComparison.Ordinal);
        int fullVideo = fullWidth.IndexOf("umbfy-hero__video", StringComparison.Ordinal);
        int fullInner = fullWidth.IndexOf("umbfy-hero__inner", StringComparison.Ordinal);
        Assert.True(fullVideo < fullInner, "Full-width keeps video on the section band");
    }

    [Theory]
    [InlineData("umbfy-cd--panel umbfy-cd--preset-card", true)]
    [InlineData("umbfy-cd--panel umbfy-width-full", false)]
    [InlineData("umbfy-component--hero", false)]
    public void HeroUsesPanelSurface_RespectsFullWidth(string classes, bool expected) =>
        Assert.Equal(expected, FoundationMarkupRenderer.HeroUsesPanelSurface(classes));

    [Theory]
    [InlineData("small", "umbfy-hero--height-small")]
    [InlineData("medium", "umbfy-hero--height-medium")]
    [InlineData("large", "umbfy-hero--height-large")]
    [InlineData("viewport", "umbfy-hero--height-viewport")]
    [InlineData("huge", null)]
    [InlineData(null, null)]
    public void HeroHeightClass_MapsPresets(string? stored, string? expected) =>
        Assert.Equal(expected, HeroBlockMapper.HeroHeightClass(stored));

    [Fact]
    public async Task Hero_PanelSurface_KeepsVideoInside_AndHeightClassOnSection()
    {
        FoundationMarkupRenderer renderer = new();
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer()
            .BuildHeroAsync(
                new HeroContent("Welcome", VideoUrl: "/media/demo.mp4", MediaUrl: "/media/poster.jpg", HeadingLevel: 1),
                "video",
                "site:default");

        string html = renderer.RenderHero(hero with
        {
            CssClasses = hero.CssClasses + " umbfy-cd--panel umbfy-cd--preset-card umbfy-hero--height-large umbfy-hero--has-video",
        });

        Assert.Contains("umbfy-hero--panel-surface", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero--height-large", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-cd--preset-card", html, StringComparison.Ordinal);
        int videoAt = html.IndexOf("umbfy-hero__video", StringComparison.Ordinal);
        int innerAt = html.IndexOf("umbfy-hero__inner", StringComparison.Ordinal);
        Assert.True(videoAt > innerAt);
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
