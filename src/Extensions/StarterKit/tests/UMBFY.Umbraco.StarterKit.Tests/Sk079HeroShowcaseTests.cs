using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.79: Hero › Product Showcase — centred copy above a wide product shot.</summary>
public sealed class Sk079HeroShowcaseTests
{
    private static readonly FoundationMarkupRenderer Renderer = new();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static async Task<string> Render(HeroContent content, string variant)
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(content, variant, "site:default");
        return Renderer.RenderHero(hero);
    }

    [Fact]
    public void Registry_OffersShowcase_WithCentredCopy()
    {
        HeroComponent hero = new();

        Assert.Contains(hero.SupportedVariants, v => v.Id == "showcase" && v.Name == "Product Showcase");
        Assert.True(HeroComponent.CentersText("showcase"));
        Assert.True(HeroComponent.CentersText("centered"));
        Assert.False(HeroComponent.CentersText("split-left"));
        Assert.False(HeroComponent.CentersText("app-mock"));
    }

    [Fact]
    public async Task Showcase_PutsTheCopyFirst_ThenAWideShot()
    {
        string html = await Render(new HeroContent(
            "Ship faster", Description: "One workspace.", SupportingText: "No card needed.",
            MediaUrl: "/media/app.png", MediaAlt: "Dashboard", MediaKind: MediaSourceKind.Image, HeadingLevel: 1), "showcase");

        Assert.Contains("data-umbfy-variant=\"showcase\"", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-component--variant-showcase", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero__inner umbfy-container umbfy-align-center", html, StringComparison.Ordinal);
        int heading = html.IndexOf("Ship faster", StringComparison.Ordinal);
        int support = html.IndexOf("umbfy-hero__support", StringComparison.Ordinal);
        int media = html.IndexOf("umbfy-hero__media umbfy-hero__media--end", StringComparison.Ordinal);
        Assert.True(heading >= 0 && support > heading && media > support, "heading, supporting line, then the shot");
        Assert.Contains("sizes=\"" + ResponsiveImages.Full + "\"", html, StringComparison.Ordinal);
        Assert.Contains("alt=\"Dashboard\"", html, StringComparison.Ordinal);
        Assert.Contains("fetchpriority=\"high\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OtherVariants_KeepTheSupportingLineAfterTheMedia_AndHalfWidthImages()
    {
        string html = await Render(new HeroContent(
            "Ship faster", SupportingText: "No card needed.", MediaUrl: "/media/app.png",
            MediaKind: MediaSourceKind.Image, HeadingLevel: 1), "split-left");

        Assert.True(html.IndexOf("umbfy-hero__support", StringComparison.Ordinal) > html.IndexOf("umbfy-hero__media", StringComparison.Ordinal));
        Assert.Contains("sizes=\"" + ResponsiveImages.Half + "\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Showcase_WithoutMedia_IsACentredTextHero()
    {
        string html = await Render(new HeroContent("Ship faster", SupportingText: "No card needed.", HeadingLevel: 1), "showcase");

        Assert.DoesNotContain("umbfy-hero__media", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-align-center", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero__support", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_SpansTheShot_AndKeepsTheCopyReadable()
    {
        Assert.Contains(".umbfy-component--hero.umbfy-component--variant-showcase .umbfy-hero__inner > :not(.umbfy-hero__media) { max-width: 48rem; }", Css, StringComparison.Ordinal);
        Assert.Contains("justify-self: stretch; width: 100%;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--hero.umbfy-component--variant-showcase .umbfy-hero__embed", Css, StringComparison.Ordinal);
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
