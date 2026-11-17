using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.73: Logo Cloud, section heading alignment, header over the hero and hero video start time.</summary>
public sealed class Sk073LogoCloudTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css")).ReplaceLineEndings("\n");

    [Theory]
    [InlineData("umbfy-block umbfy-text-center", "start", "center")]
    [InlineData("umbfy-block umbfy-text-end", "start", "end")]
    [InlineData("umbfy-block umbfy-text-center", "end", "end")]
    [InlineData("umbfy-block", "start", "start")]
    [InlineData("umbfy-block umbfy-text-justify", "start", "start")]
    public void SectionHeading_FollowsTheSectionAlignment_UnlessTheEditorChoseOne(string classes, string chosen, string expected)
    {
        HeadingValue heading = HeadingMarkup.FollowSection(new HeadingValue("Trusted by", EyebrowAlign: chosen), HeadingMarkup.SectionAlign(classes));

        Assert.Equal(expected, heading.EyebrowAlign);
        Assert.Contains("umbfy-heading--align-" + expected, HeadingMarkup.RenderIntro(heading), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_LogosReadOnDarkSurfaces_InlineRowScrollsOnPhones_LeadReadsOnCustomColours()
    {
        Assert.Contains(".umbfy-on-dark .umbfy-logo-cloud__item a:hover img { filter: brightness(0) invert(1); }", Css, StringComparison.Ordinal);
        Assert.Contains("max-width: min(100%, 10rem); max-height: 3rem; object-fit: contain;", Css, StringComparison.Ordinal);
        Assert.Contains("overflow-x: auto; scroll-snap-type: x mandatory;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-has-bg:not(.umbfy-scheme):not(.umbfy-on-dark):not(.umbfy-has-bg-image) .umbfy-lead { color: inherit; }", Css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("76", 76)]
    [InlineData("76s", 76)]
    [InlineData("1m16s", 76)]
    [InlineData("1h0m5s", 3605)]
    [InlineData("0", null)]
    [InlineData("abc", null)]
    [InlineData("", null)]
    public void StartSeconds_ReadsTheShareLinkFormats(string value, int? expected) =>
        Assert.Equal(expected, VideoEmbedValidator.StartSeconds(value));

    [Theory]
    [InlineData("https://youtu.be/pJMIQARoSLA?si=d0ouPLYh8ylP6dNb&t=76", "https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0&start=76")]
    [InlineData("https://www.youtube.com/watch?v=pJMIQARoSLA&t=1m16s", "https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0&start=76")]
    [InlineData("https://www.youtube.com/embed/pJMIQARoSLA?start=76", "https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0&start=76")]
    [InlineData("https://www.youtube.com/shorts/pJMIQARoSLA", "https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0")]
    [InlineData("https://vimeo.com/76979871#t=30s", "https://player.vimeo.com/video/76979871#t=30s")]
    public void VideoLinks_KeepTheirStartTime(string link, string embed) =>
        Assert.Equal(embed, VideoEmbedValidator.TryResolve(link).EmbedUrl);

    [Fact]
    public void HeroEmbed_KeepsTheStartTime()
    {
        Assert.EndsWith("&enablejsapi=1&start=76", FoundationMarkupRenderer.HeroBackgroundEmbedUrl("https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0&start=76"), StringComparison.Ordinal);
        Assert.EndsWith("&api=1#t=30s", FoundationMarkupRenderer.HeroBackgroundEmbedUrl("https://player.vimeo.com/video/76979871#t=30s"), StringComparison.Ordinal);
        Assert.DoesNotContain("start=", FoundationMarkupRenderer.HeroBackgroundEmbedUrl("https://www.youtube-nocookie.com/embed/pJMIQARoSLA?rel=0"), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_HeaderOverTheHero_ReadsWhatIsBehindIt()
    {
        // No page-coloured band above the hero (Component Design margin, in-banner breadcrumbs).
        Assert.Contains("  margin-top: 0;\n}", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-breadcrumbs-bar--in-banner {\n  position: absolute;", Css, StringComparison.Ordinal);
        // Light header text only over a dark band, not over the page colour around a Card hero.
        Assert.Contains(":not(.umbfy-hero--panel-surface)) {\n  color: var(--umbfy-color-text-inverse", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-breadcrumbs-bar--in-banner .umbfy-breadcrumbs--pills [aria-current=\"page\"] { color: var(--umbfy-color-button-primary-fg, #fff); }", Css, StringComparison.Ordinal);
        Assert.Contains("iframe[data-umbfy-hero-player] { pointer-events: none; }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-site .umbfy-component--footer .umbfy-footer__group-title", Css, StringComparison.Ordinal);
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
