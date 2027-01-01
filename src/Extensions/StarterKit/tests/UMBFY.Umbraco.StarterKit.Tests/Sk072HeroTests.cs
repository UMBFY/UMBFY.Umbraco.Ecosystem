using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.72: Hero video, readability and alignment.</summary>
public sealed class Sk072HeroTests
{
    private static readonly FoundationMarkupRenderer Renderer = new();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static async Task<HeroRenderModel> Hero(HeroContent content, string variant)
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(content, variant, "site:default");
        return hero;
    }

    [Fact]
    public async Task YouTubeBackground_HasPosterUnderThePlayer_AndPauseAndSoundControls()
    {
        HeroRenderModel hero = await Hero(new HeroContent(
            "Welcome", MediaUrl: "/media/poster.jpg", EmbedUrl: "https://www.youtube.com/embed/aqz-KE-bpKQ",
            MediaKind: MediaSourceKind.YouTube, HeadingLevel: 1), "video");
        string html = Renderer.RenderHero(hero);

        int poster = html.IndexOf("<img class=\"umbfy-hero__poster\" src=\"/media/poster.jpg\"", StringComparison.Ordinal);
        int player = html.IndexOf("<iframe data-umbfy-hero-player src=\"https://www.youtube-nocookie.com/embed/aqz-KE-bpKQ?", StringComparison.Ordinal);
        Assert.True(poster >= 0 && player > poster, "poster first, then the player");
        Assert.Contains("iv_load_policy=3&amp;disablekb=1&amp;fs=0&amp;enablejsapi=1", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-hero-pause", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-hero-sound", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InlineEmbed_GetsPosterAndControlsToo()
    {
        HeroRenderModel hero = await Hero(new HeroContent(
            "Welcome", MediaUrl: "/media/poster.jpg", EmbedUrl: "https://player.vimeo.com/video/76979871",
            MediaKind: MediaSourceKind.Vimeo, HeadingLevel: 1), "centered");
        string html = Renderer.RenderHero(hero);

        Assert.Contains("<div class=\"umbfy-hero__embed\"><img class=\"umbfy-hero__poster\"", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-hero-pause", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StyleBackgroundImage_GetsTheDefaultOverlay_UnlessOneIsSet()
    {
        HeroRenderModel hero = await Hero(new HeroContent("Welcome", HeadingLevel: 1), "centered");

        Assert.Contains("umbfy-has-bg-image umbfy-has-overlay", Renderer.RenderHero(hero with { CssClasses = hero.CssClasses + " umbfy-has-bg-image" }), StringComparison.Ordinal);
        string chosen = Renderer.RenderHero(hero with { CssClasses = hero.CssClasses + " umbfy-has-bg-image umbfy-has-overlay" });
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(chosen, "umbfy-has-overlay"));
    }

    [Fact]
    public async Task Heading_FollowsTheHeroAlignment_UnlessTheEditorChoseOne()
    {
        HeroRenderModel centred = await Hero(new HeroContent("Welcome", Eyebrow: "New", HeadingLevel: 1), "centered");
        Assert.Contains("umbfy-heading--align-center", Renderer.RenderHero(centred with { Settings = centred.Settings with { TextAlignment = "center" } }), StringComparison.Ordinal);

        HeroRenderModel chosen = centred with { Content = centred.Content with { EyebrowAlign = "end" }, Settings = centred.Settings with { TextAlignment = "center" } };
        Assert.Contains("umbfy-heading--align-end", Renderer.RenderHero(chosen), StringComparison.Ordinal);

        HeroRenderModel split = await Hero(new HeroContent("Welcome", HeadingLevel: 1), "split-left");
        Assert.Contains("umbfy-heading--align-start", Renderer.RenderHero(split with { Settings = split.Settings with { TextAlignment = "start" } }), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_KeepsCopyAboveTheOverlay_AndSchemesAboveComponentDefaults()
    {
        Assert.Contains(".umbfy-component--hero.umbfy-has-overlay > .umbfy-hero__inner { position: relative; z-index: 2; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component.umbfy-scheme.umbfy-scheme { background-color: var(--umbfy-s-bg); color: var(--umbfy-s-fg); }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-hero__inner.umbfy-align-end { justify-items: end; text-align: end; }", Css, StringComparison.Ordinal);
        Assert.Contains("background-repeat: no-repeat;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-cd--overlap-previous:not(.umbfy-main > section:first-of-type)", Css, StringComparison.Ordinal);
        // Video is hidden only while the script waits for playback; without it the class is never set.
        Assert.Contains(".umbfy-hero--video-waiting iframe[data-umbfy-hero-player] { opacity: 0;", Css, StringComparison.Ordinal);
    }

    /// <summary>
    /// The hero's default band set the <c>background</c> shorthand, which reset the gradient of the block's Section
    /// style: the theme stylesheet that carries it loads before umbfy-site.css.
    /// </summary>
    [Fact]
    public void Stylesheet_LeavesASectionStyleGradientAlone_AndABlocksOwnBackgroundWins()
    {
        foreach (string selector in new[] { ".umbfy-component--hero", ".umbfy-component--hero.umbfy-component--variant-minimal" })
        {
            Assert.DoesNotMatch("(?m)^" + System.Text.RegularExpressions.Regex.Escape(selector) + @" \{[^}]*\bbackground:", Css);
        }

        Assert.Contains(".umbfy-component--hero.umbfy-has-bg { background-image: none; }", Css, StringComparison.Ordinal);
        Assert.Contains("var(--umbfy-hero-tint, var(--umbfy-section-gradient, var(--umbfy-s-bg, #000)));", Css, StringComparison.Ordinal);
    }

    /// <summary>A Card, Elevated or Tinted hero is painted dark itself, so the "light panel in a dark band" text colours
    /// made its heading dark on dark (1:1).</summary>
    [Fact]
    public void Stylesheet_AHerosOwnDarkPanel_KeepsLightText_AndItsVideoFillsThePanel()
    {
        Assert.Contains(".umbfy-cd--panel:not(.umbfy-hero--panel-surface):is(.umbfy-cd--preset-card, .umbfy-cd--preset-elevated, .umbfy-cd--preset-tinted) > .umbfy-container,", Css, StringComparison.Ordinal);
        // A theme's own H1 colour is for the page; over a hero's video the heading is light, as over a photo.
        Assert.Contains(":is(.umbfy-scheme, .umbfy-on-dark, .umbfy-has-bg-image, .umbfy-hero--has-video) {\n  --umbfy-type-display-xl-color: initial;", Css, StringComparison.Ordinal);
        // Blocks inside the light panel of a dark Section Container take its dark text too (their headings were 1:1).
        Assert.Contains(".umbfy-cd--preset-tinted) > .umbfy-container :is([data-umbfy-theme], .umbfy-block):not(", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-section-colours):is(.umbfy-cd--preset-card, .umbfy-cd--preset-elevated, .umbfy-cd--preset-tinted) > .umbfy-container,", Css, StringComparison.Ordinal);
        Assert.Contains(":is(.umbfy-hero__video, .umbfy-bg-video, .umbfy-bg-video__toggle) { grid-area: auto !important; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-light-media.umbfy-light-media.umbfy-light-media { --umbfy-band-fg: var(--umbfy-s-fg) !important; }", Css, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
