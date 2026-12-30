using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class FoundationComponentsTests
{
    private static (ThemeRegistry Registry, ThemeInheritanceResolver Inheritance) CreateThemeStack()
    {
        DesignTokenValidator tokenValidator = new();
        ThemeConfigurationValidator validator = new(tokenValidator);
        ThemeRegistry registry = new(validator);
        registry.Register(NeutralTestTheme.Create());
        return (registry, new ThemeInheritanceResolver(registry, validator));
    }

    private static EffectiveTheme NeutralEffective() =>
        CreateThemeStack().Inheritance.ResolveEffective(StarterKitConstants.DefaultThemeId);

    internal static FoundationComponentRenderer CreateFoundationRenderer()
    {
        (ThemeRegistry themes, ThemeInheritanceResolver inheritance) = CreateThemeStack();
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        return new FoundationComponentRenderer(
            registry,
            new ComponentVariantResolver(),
            new BuiltInThemes(themes, inheritance),
            new AppearanceResolver(new DesignTokenValidator()),
            new ComponentAssetDependencyResolver(),
            new ComponentRenderingDiagnostics(),
            NullLogger<FoundationComponentRenderer>.Instance);
    }

    [Fact]
    public void FoundationComponents_RegisterWithoutDuplicates()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        FoundationComponentRegistration.RegisterAll(registry);
        Assert.Equal(FoundationComponentRegistration.All.Count, registry.GetAll().Count);
        Assert.True(registry.TryGet(StarterKitConstants.HeroComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.HeaderComponentId, out _));
        Assert.True(registry.TryGet(StarterKitConstants.TextSectionComponentId, out _));
    }

    [Fact]
    public void Catalog_IncludesHeroesAndNavigationCategories()
    {
        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        ComponentCatalog catalog = new(registry);
        Assert.NotEmpty(catalog.GetByCategory(ComponentCategory.HeroesAndIntroductions.Id));
        Assert.NotEmpty(catalog.GetByCategory(ComponentCategory.NavigationAndGlobal.Id));
        Assert.Contains(catalog.Search("hero"), c => c.Id == StarterKitConstants.HeroComponentId);
    }

    [Fact]
    public void Navigation_RejectsUnsafeAndCapsDepth()
    {
        NavigationResolver resolver = new(new UmbfyLinkResolver());
        ResolvedNavigation nav = resolver.Resolve(
        [
            new NavigationItem("Safe", new UmbfyLinkInput("Safe", Url: "/safe"), Children:
            [
                new NavigationItem("Child", new UmbfyLinkInput("Child", Url: "/safe/child"), Children:
                [
                    new NavigationItem("Deep", new UmbfyLinkInput("Deep", Url: "/safe/child/deep"), Children:
                    [
                        new NavigationItem("TooDeep", new UmbfyLinkInput("TooDeep", Url: "/x")),
                    ]),
                ]),
            ]),
            new NavigationItem("Bad", new UmbfyLinkInput("Bad", Url: "javascript:alert(1)")),
        ], currentPath: "/safe", maxDepth: 2);

        Assert.Single(nav.Items);
        Assert.True(nav.Items[0].IsActive);
        Assert.Contains(nav.Diagnostics, d => d.StartsWith("nav-depth-truncated", StringComparison.Ordinal) ||
                                              d.StartsWith("nav-unresolved", StringComparison.Ordinal));
    }

    [Fact]
    public void ButtonGroup_EnforcesMaxItemsAndShapes()
    {
        ButtonGroupResolver resolver = new(new UmbfyLinkResolver(), new PropertyEditorValueValidator());
        List<UmbfyButtonInput> inputs = [];
        for (int i = 0; i < 5; i++)
        {
            inputs.Add(new UmbfyButtonInput(
                new UmbfyLinkInput($"B{i}", Url: $"https://example.com/{i}"),
                ButtonStyleValue.Primary(),
                Shape: "pill"));
        }

        UmbfyButtonGroup group = resolver.Resolve(inputs, ButtonGroupAppearance.HeroDefaults);
        Assert.Equal(3, group.Buttons.Count);
        Assert.All(group.Buttons, b => Assert.Equal("pill", b.Shape));
    }

    [Fact]
    public void SocialLinks_ForceSafeExternalRel()
    {
        SocialLinkResolver resolver = new(new UmbfyLinkResolver());
        IReadOnlyList<ResolvedSocialLink> links = resolver.Resolve(
        [
            new SocialLinkItem("github", new UmbfyLinkInput("GitHub", Url: "https://github.com/UMBFY"), "GitHub"),
            new SocialLinkItem("bad", new UmbfyLinkInput("X", Url: "javascript:void(0)")),
        ]);
        Assert.Single(links);
        Assert.Equal("_blank", links[0].Link.Target);
        Assert.Equal("noopener noreferrer", links[0].Link.Rel);
    }

    [Fact]
    public void Breadcrumbs_MarkCurrentAndOptionallyEmitJsonLd()
    {
        BreadcrumbBuilder builder = new();
        BreadcrumbTrail trail = builder.Build(
        [
            ("Home", "/"),
            ("Docs", "/docs"),
            ("Page", "/docs/page"),
        ], includeStructuredData: true);

        Assert.Equal(3, trail.Items.Count);
        Assert.True(trail.Items[^1].IsCurrent);
        Assert.Null(trail.Items[^1].Href);
        string html = new FoundationMarkupRenderer().RenderBreadcrumbs(trail);
        Assert.Contains("aria-current=\"page\"", html, StringComparison.Ordinal);
        Assert.Contains("application/ld+json", html, StringComparison.Ordinal);
        Assert.Contains("BreadcrumbList", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HeaderFooterHero_RenderAccessibleMarkup()
    {
        FoundationComponentRenderer renderer = CreateFoundationRenderer();
        FoundationMarkupRenderer markup = new();

        SiteConfiguration site = SiteConfiguration.CreateDemo("site:default");
        HeaderRenderModel header = new(
            site.Brand,
            new NavigationResolver(new UmbfyLinkResolver()).Resolve(site.PrimaryNavigation, "/", "horizontal"),
            null,
            site.Header,
            "standard",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--header");
        string headerHtml = markup.RenderHeader(header);
        Assert.Contains("data-umbfy-component=\"header\"", headerHtml, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-nav-toggle", headerHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-mobile-nav", headerHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("javascript:", headerHtml, StringComparison.OrdinalIgnoreCase);

        FooterRenderModel footer = new(
            site.Brand,
            site.Footer,
            [],
            new SocialLinkResolver(new UmbfyLinkResolver()).Resolve(site.SocialLinks),
            site.CopyrightText,
            "standard",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--footer");
        string footerHtml = markup.RenderFooter(footer);
        Assert.Contains("data-umbfy-component=\"footer\"", footerHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-social", footerHtml, StringComparison.Ordinal);

        HeroContent heroContent = new(
            "Welcome",
            Eyebrow: "Intro",
            Description: "Ship faster",
            Buttons: new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()).Resolve(
            [
                new UmbfyButtonInput(new UmbfyLinkInput("Start", Url: "https://example.com/start"), ButtonStyleValue.Primary()),
                new UmbfyButtonInput(
                    new UmbfyLinkInput("Learn", Url: "/learn"),
                    new ButtonStyleValue(StarterKitSchemaVersions.PropertyEditorValue, StyleValueMode.Preset, Variant: "outline", Size: "medium")),
            ], ButtonGroupAppearance.HeroDefaults),
            HeadingLevel: 1);

        (HeroRenderModel hero, var ctx) = await renderer.BuildHeroAsync(heroContent, "centered", "site:default");
        Assert.True(ctx.IsSuccess);
        string heroHtml = markup.RenderHero(hero);
        Assert.Contains("<h1", heroHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--primary", heroHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-btn--outline", heroHtml, StringComparison.Ordinal);

        (HeroRenderModel videoHero, var videoCtx) = await renderer.BuildHeroAsync(
            heroContent with { VideoUrl = "/media/demo.mp4", MediaUrl = "/media/poster.jpg" },
            "video",
            "site:default");
        Assert.True(videoCtx.IsSuccess);
        string videoHtml = markup.RenderHero(videoHero);
        Assert.Contains("umbfy-hero__video", videoHtml, StringComparison.Ordinal);
        Assert.Contains("autoplay", videoHtml, StringComparison.Ordinal);
        Assert.Contains("muted", videoHtml, StringComparison.Ordinal);
        Assert.Contains("/media/demo.mp4", videoHtml, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-hero-sound", videoHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-visually-hidden", videoHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-has-overlay", videoHtml, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Unmute video\"", videoHtml, StringComparison.Ordinal);

        // Background variant + YouTube must autoplay muted (not freeze on a poster image).
        (HeroRenderModel ytHero, var ytCtx) = await renderer.BuildHeroAsync(
            heroContent with
            {
                EmbedUrl = "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?rel=0",
                MediaUrl = "/media/poster.jpg",
                MediaKind = MediaSourceKind.YouTube,
            },
            "background",
            "site:default");
        Assert.True(ytCtx.IsSuccess);
        string ytHtml = markup.RenderHero(ytHero);
        Assert.Contains("umbfy-hero--has-video", ytHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero__video", ytHtml, StringComparison.Ordinal);
        Assert.Contains("autoplay=1", ytHtml, StringComparison.Ordinal);
        Assert.Contains("mute=1", ytHtml, StringComparison.Ordinal);
        Assert.Contains("enablejsapi=1", ytHtml, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-hero-sound", ytHtml, StringComparison.Ordinal);
        Assert.Contains("umbfy-has-overlay", ytHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-has-bg-image", ytHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("background-image:url", ytHtml, StringComparison.Ordinal);

        Assert.Contains("mute=1", FoundationMarkupRenderer.HeroBackgroundEmbedUrl(
            "https://www.youtube-nocookie.com/embed/dQw4w9WgXcQ?rel=0")!, StringComparison.Ordinal);
        Assert.Contains("muted=1", FoundationMarkupRenderer.HeroBackgroundEmbedUrl(
            "https://player.vimeo.com/video/123456789")!, StringComparison.Ordinal);

        (HeroRenderModel appHero, var appCtx) = await renderer.BuildHeroAsync(
            heroContent with { MediaUrl = "/media/app.png" },
            "app-mock",
            "site:default");
        Assert.True(appCtx.IsSuccess);
        string appHtml = markup.RenderHero(appHero);
        Assert.Contains("umbfy-hero__media--app-mock", appHtml, StringComparison.Ordinal);
    }

    [Fact]
    public void SchemaAliases_Sk06AreStable()
    {
        Assert.Equal("umbfyHero", ComponentSchemaAliases.HeroContent);
        Assert.Equal("umbfySk06DemoPage", ComponentSchemaAliases.DemoSk06DocumentType);
        Assert.Equal("starter-kit-component-schema-v40", ComponentSchemaAliases.SchemaInstallerVersion);
        Assert.Equal("umbfy.starterkit.component-schema/4", StarterKitSchemaVersions.ComponentSchemaInstaller);
        Assert.Equal("Umb.PropertyEditorUi.BlockGrid", ComponentSchemaAliases.BlockGridPropertyEditorUiAlias);
    }

    [Fact]
    public void Rtl_HeaderAddsDirectionClass()
    {
        FoundationMarkupRenderer markup = new();
        HeaderRenderModel model = new(
            BrandIdentity.CreateDemo(),
            ResolvedNavigation.Empty,
            null,
            HeaderConfiguration.CreateDefault(),
            "standard",
            StarterKitConstants.DefaultThemeId,
            "umbfy-component umbfy-component--header",
            Rtl: true);
        string html = markup.RenderHeader(model);
        Assert.Contains(" rtl\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Branding_ShowsSiteNameWhenNoLogo_AndOptionallyBesideLogo()
    {
        FoundationMarkupRenderer markup = new();
        string textOnly = markup.RenderBranding(new BrandIdentity(null, null, "Acme Co", "Acme Co", "/"));
        Assert.Contains("umbfy-brand__text", textOnly, StringComparison.Ordinal);
        Assert.Contains("Acme Co", textOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", textOnly, StringComparison.Ordinal);

        string withLogo = markup.RenderBranding(new BrandIdentity("/media/logo.svg", null, "Acme Co", "Acme", "/", ShowNameWithLogo: true));
        Assert.Contains("umbfy-brand__logo", withLogo, StringComparison.Ordinal);
        Assert.Contains("umbfy-brand__text", withLogo, StringComparison.Ordinal);
        Assert.Contains("Acme Co", withLogo, StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderBranding_CarriesTheLogoForDarkBackgrounds_ForDarkMode()
    {
        FoundationMarkupRenderer markup = new();
        BrandIdentity brand = new("/media/logo.svg", "/media/logo-light.svg", "Acme Co", "Acme", "/");

        string header = markup.RenderBranding(brand, darkModeLogo: true);
        Assert.Contains("umbfy-brand--has-dark-logo", header, StringComparison.Ordinal);
        Assert.Contains("class=\"umbfy-brand__logo umbfy-brand__logo--dark-mode\" src=\"/media/logo-light.svg\"", header, StringComparison.Ordinal);
        Assert.Contains("src=\"/media/logo.svg\"", header, StringComparison.Ordinal);

        // Without a Logo for Dark Backgrounds, or outside the header, there is one logo.
        Assert.DoesNotContain("dark-mode", markup.RenderBranding(brand with { AlternateLogoUrl = null }, darkModeLogo: true), StringComparison.Ordinal);
        Assert.DoesNotContain("dark-mode", markup.RenderBranding(brand), StringComparison.Ordinal);
        Assert.DoesNotContain("dark-mode", markup.RenderBranding(brand, preferAlternate: true, darkModeLogo: true), StringComparison.Ordinal);
        Assert.Contains("umbfy-brand__logo--dark-mode", markup.RenderHeader(new HeaderRenderModel(brand, ResolvedNavigation.Empty, null, HeaderConfiguration.CreateDefault(), "standard", StarterKitConstants.DefaultThemeId, "umbfy-component umbfy-component--header")), StringComparison.Ordinal);
    }
}
