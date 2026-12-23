using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class MarketingComponentsTests
{
    private static MarketingMarkupRenderer CreateRenderer() =>
        new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());

    private static MarketingItemNormalizer CreateNormalizer() =>
        new(new UmbfyLinkResolver());

    [Fact]
    public void MarketingComponents_RegisterWithoutDuplicates()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);
        Assert.True(registry.TryGet(StarterKitConstants.FeatureGridComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.TabsComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.TeamComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.ProcessComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.CountdownComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.ScheduleComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.CaseStudyComponentId, out _));
        Assert.Equal(
            FoundationComponentRegistration.All.Count + MarketingComponentRegistration.All.Count,
            registry.GetAll().Count);
    }

    [Fact]
    public void SchemaAliases_Sk07AreStable()
    {
        Assert.Equal("umbfyFeatureGrid", ComponentSchemaAliases.FeatureGridContent);
        Assert.Equal("umbfyCtaBanner", ComponentSchemaAliases.CtaBannerContent);
        Assert.Equal("umbfyTeam", ComponentSchemaAliases.TeamContent);
        Assert.Equal("umbfyProcess", ComponentSchemaAliases.ProcessContent);
        Assert.Equal("umbfyCountdown", ComponentSchemaAliases.CountdownContent);
        Assert.Equal("umbfySchedule", ComponentSchemaAliases.ScheduleContent);
        Assert.Equal("umbfyCaseStudy", ComponentSchemaAliases.CaseStudyContent);
        Assert.Equal("umbfySk07DemoPage", ComponentSchemaAliases.DemoSk07DocumentType);
        Assert.Equal("starter-kit-component-schema-v39", ComponentSchemaAliases.SchemaInstallerVersion);
        Assert.Equal("umbfy.starterkit.component-schema/4", StarterKitSchemaVersions.ComponentSchemaInstaller);
    }

    [Fact]
    public void FeatureNormalizer_DropsUnsafeIconsAndCaps()
    {
        MarketingItemNormalizer normalizer = CreateNormalizer();
        List<string> diagnostics = [];
        List<FeatureItem> items = [];
        for (int i = 0; i < 15; i++)
        {
            items.Add(new FeatureItem($"F{i}", IconKey: i == 0 ? "<script>" : $"icon.{i}", SortOrder: i));
        }

        IReadOnlyList<FeatureItem> result = normalizer.NormalizeFeatures(
            items, MarketingValidation.FeatureMin, MarketingValidation.FeatureMax, diagnostics);
        Assert.DoesNotContain(result, f => f.IconKey == "<script>");
        Assert.True(result.Count <= MarketingValidation.FeatureMax);
        Assert.Contains(diagnostics, d => d.StartsWith("feature-", StringComparison.Ordinal));
    }

    [Fact]
    public void VideoEmbed_OnlyAllowsApprovedProviders()
    {
        var yt = VideoEmbedValidator.TryResolve("https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        Assert.True(yt.Ok);
        Assert.Equal(ApprovedVideoProvider.YouTube, yt.Provider);
        Assert.Contains("youtube-nocookie.com", yt.EmbedUrl, StringComparison.Ordinal);
        Assert.Contains("ytimg.com", yt.ThumbnailUrl, StringComparison.OrdinalIgnoreCase);

        var bad = VideoEmbedValidator.TryResolve("javascript:alert(1)");
        Assert.False(bad.Ok);

        var arbitrary = VideoEmbedValidator.TryResolve("https://evil.example/embed/x");
        Assert.False(arbitrary.Ok);
    }

    [Fact]
    public void CardGrid_SuppressesNestedAnchorsWhenButtonsPresent()
    {
        MarketingItemNormalizer normalizer = CreateNormalizer();
        List<string> diagnostics = [];
        UmbfyButtonGroup buttons = new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator())
            .Resolve(
            [
                new UmbfyButtonInput(new UmbfyLinkInput("Go", Url: "https://example.com"), ButtonStyleValue.Primary()),
            ],
            ButtonGroupAppearance.SectionDefaults);

        IReadOnlyList<CardItem> cards = normalizer.NormalizeCards(
        [
            new CardItem("Card", Link: new UmbfyLinkInput("Card", Url: "https://example.com/card"), Buttons: buttons),
        ],
        MarketingValidation.CardMax,
        diagnostics);

        Assert.Single(cards);
        Assert.Null(cards[0].Link);
        Assert.Contains(diagnostics, d => d.Contains("suppressed", StringComparison.Ordinal));
    }

    [Fact]
    public void Markup_RendersFeatureGridCtaFaqTabsAndSafeVideo()
    {
        MarketingMarkupRenderer renderer = CreateRenderer();
        ButtonGroupResolver buttons = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        UmbfyButtonGroup group = buttons.Resolve(
        [
            new UmbfyButtonInput(new UmbfyLinkInput("Primary", Url: "https://example.com/a"), ButtonStyleValue.Primary()),
            new UmbfyButtonInput(
                new UmbfyLinkInput("Secondary", Url: "https://example.com/b"),
                new ButtonStyleValue(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, Variant: "outline", Size: "medium")),
        ],
        ButtonGroupAppearance.CtaDefaults);

        string featureHtml = renderer.RenderFeatureGrid(new MarketingRenderModel<FeatureGridContent>(
            new FeatureGridContent(
                "Features",
                [
                    new FeatureItem("Fast", "Ship quickly", "icon.bolt", SortOrder: 0),
                    new FeatureItem("Safe", "Validated links", "icon.shield", SortOrder: 1),
                    new FeatureItem("Accessible", "Semantic HTML", "icon.a11y", SortOrder: 2),
                ],
                Buttons: group,
                Columns: 3),
            "icon-top",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--feature-grid"));
        Assert.Contains("data-umbfy-component=\"feature-grid\"", featureHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--primary", featureHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--outline", featureHtml, StringComparison.Ordinal);

        string ctaHtml = renderer.RenderCtaBanner(new MarketingRenderModel<CtaBannerContent>(
            new CtaBannerContent("Ready?", Buttons: group),
            "centered",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--cta-banner"));
        Assert.Contains("data-umbfy-component=\"cta-banner\"", ctaHtml, StringComparison.Ordinal);

        string faqHtml = renderer.RenderFaq(new MarketingRenderModel<FaqAccordionContent>(
            new FaqAccordionContent(
                "FAQ",
                [
                    new FaqItem("What is UMBFY?", "<p>Starter Kit</p><script>alert(1)</script>", InitiallyOpen: true),
                ],
                AllowMultipleOpen: false),
            "single-column",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--faq",
            Heading: new HeadingValue("FAQ", "h2", Eyebrow: "Support")));
        Assert.Contains("<details", faqHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", faqHtml, StringComparison.OrdinalIgnoreCase);
        // FAQ content has no Eyebrow string field — shared Heading composition still renders it.
        Assert.Contains("umbfy-eyebrow", faqHtml, StringComparison.Ordinal);
        Assert.Contains("Support", faqHtml, StringComparison.Ordinal);

        string tabsHtml = renderer.RenderTabs(new MarketingRenderModel<TabsContent>(
            new TabsContent("Tabs", [new TabItem("One", "<p>A</p>"), new TabItem("Two", "<p>B</p>")]),
            "horizontal",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--tabs"));
        Assert.Contains("role=\"tablist\"", tabsHtml, StringComparison.Ordinal);
        Assert.Contains("role=\"tabpanel\"", tabsHtml, StringComparison.Ordinal);

        var video = VideoEmbedValidator.TryResolve("https://vimeo.com/123456789");
        string videoHtml = renderer.RenderVideo(new MarketingRenderModel<VideoEmbedContent>(
            new VideoEmbedContent("Demo", video.Provider, video.EmbedUrl),
            "responsive",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--video-embed"));
        Assert.Contains("sandbox=", videoHtml, StringComparison.Ordinal);
        Assert.Contains("loading=\"lazy\"", videoHtml, StringComparison.Ordinal);

        string teamHtml = renderer.RenderTeam(new MarketingRenderModel<TeamContent>(
            new TeamContent("Team", [new TeamMember("Ada", "Engineer", "Builds products", "/media/ada.jpg")], Columns: 3),
            "grid",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--team"));
        Assert.Contains("data-umbfy-component=\"team\"", teamHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-team__member", teamHtml, StringComparison.Ordinal);
        Assert.Contains("Ada", teamHtml, StringComparison.Ordinal);

        string processHtml = renderer.RenderProcess(new MarketingRenderModel<ProcessContent>(
            new ProcessContent("How it works", [new StepItem("Discover", "Talk to customers"), new StepItem("Ship", "Release often")]),
            "numbered",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--process"));
        Assert.Contains("data-umbfy-component=\"process\"", processHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-process__step", processHtml, StringComparison.Ordinal);
        Assert.Contains(">1<", processHtml, StringComparison.Ordinal);

        DateTimeOffset target = DateTimeOffset.UtcNow.AddDays(2).AddHours(3);
        string countdownHtml = renderer.RenderCountdown(new MarketingRenderModel<CountdownContent>(
            new CountdownContent("Launch", target, ExpiredMessage: "We're live"),
            "stacked",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--countdown"));
        Assert.Contains("data-umbfy-component=\"countdown\"", countdownHtml, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-countdown=", countdownHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-countdown__unit", countdownHtml, StringComparison.Ordinal);

        string scheduleHtml = renderer.RenderSchedule(new MarketingRenderModel<ScheduleContent>(
            new ScheduleContent(
                "Agenda",
                [
                    new ScheduleSession("Keynote", Day: "Day one", Time: "09:00", Speaker: "Ada"),
                    new ScheduleSession("Workshops", Day: "Day two", Time: "11:00"),
                ]),
            "days",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--schedule"));
        Assert.Contains("data-umbfy-component=\"schedule\"", scheduleHtml, StringComparison.Ordinal);
        Assert.Contains("role=\"tablist\"", scheduleHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-schedule__session", scheduleHtml, StringComparison.Ordinal);
        Assert.Contains("Keynote", scheduleHtml, StringComparison.Ordinal);

        string caseHtml = renderer.RenderCaseStudy(new MarketingRenderModel<CaseStudyContent>(
            new CaseStudyContent(
                "Work",
                [new CaseStudyItem("Acme relaunch", "Brand site", Category: "Web", Client: "Acme", ImageUrl: "/media/acme.jpg")],
                Columns: 3),
            "grid",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--case-study"));
        Assert.Contains("data-umbfy-component=\"case-study\"", caseHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-case-study__item", caseHtml, StringComparison.Ordinal);
        Assert.Contains("Acme relaunch", caseHtml, StringComparison.Ordinal);
    }

    [Fact]
    public void Pricing_FormatsIsoCurrencyAndRejectsMissingPrice()
    {
        MarketingItemNormalizer normalizer = CreateNormalizer();
        List<string> diagnostics = [];
        IReadOnlyList<PricingPlan> plans = normalizer.NormalizePlans(
        [
            new PricingPlan("Pro", 29m, "usd", BillingPeriod: "/mo"),
            new PricingPlan("Broken", null),
        ],
        diagnostics);
        Assert.Single(plans);
        Assert.Equal("$29", MarketingValidation.FormatPrice(plans[0], System.Globalization.CultureInfo.GetCultureInfo("en-US")));
        Assert.Contains(diagnostics, d => d.Contains("missing-price", StringComparison.Ordinal));
    }

    [Fact]
    public void Rtl_FeatureGridAddsDirectionClass()
    {
        string html = CreateRenderer().RenderFeatureGrid(new MarketingRenderModel<FeatureGridContent>(
            new FeatureGridContent("RTL", [new FeatureItem("One")]),
            "icon-top",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component",
            Rtl: true));
        Assert.Contains(" rtl\"", html, StringComparison.Ordinal);
    }
}
