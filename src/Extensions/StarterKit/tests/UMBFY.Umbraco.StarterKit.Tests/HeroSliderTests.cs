using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>Hero Slider: Hero blocks as slides, one shown at a time.</summary>
public sealed class HeroSliderTests
{
    private static readonly FoundationMarkupRenderer Renderer = new();

    private static HeroSliderRenderModel Model(params string[] slides) =>
        new(slides, "Offers", "slide", "site:default", "umbfy-component--hero-slider");

    private static BlockListModel List(params IPublishedElement[] items) =>
        new([.. items.Select(i => new BlockListItem(i.Key, i, Guid.Empty, null!))]);

    [Fact]
    public void Slides_AreFramedInOrder_WithTheFirstActive_AndCarouselSemantics()
    {
        string html = Renderer.RenderHeroSlider(Model("<section>one</section>", "<section>two</section>"));

        Assert.Contains("data-umbfy-hero-slider data-autoplay=\"0\" role=\"region\" aria-roledescription=\"carousel\" aria-label=\"Offers\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"1 of 2\" data-active><section>one</section>", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"2 of 2\"><section>two</section>", html, StringComparison.Ordinal);
        // Hidden until the script runs: without it the slides scroll and dead buttons would mislead.
        Assert.Contains("umbfy-hero-slider__controls\" hidden>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-slider-pause", html, StringComparison.Ordinal);
    }

    [Fact]
    public void OneSlide_IsJustAHero_AndNoSlidesIsNothing()
    {
        string html = Renderer.RenderHeroSlider(Model("<section>one</section>"));
        Assert.Contains("<section>one</section>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("carousel", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<button", html, StringComparison.Ordinal);
        Assert.Empty(Renderer.RenderHeroSlider(Model()));
    }

    [Theory]
    [InlineData("arrows-dots", true, true)]
    [InlineData("arrows", true, false)]
    [InlineData("dots", false, true)]
    public void Controls_FollowTheChoice_AndAutoplayAlwaysHasAPauseButton(string controls, bool arrows, bool dots)
    {
        string html = Renderer.RenderHeroSlider(Model("a", "b") with { Controls = controls, AutoplaySeconds = 7 });
        Assert.Equal(arrows, html.Contains("data-umbfy-slider-next", StringComparison.Ordinal));
        Assert.Equal(dots, html.Contains("data-umbfy-slider-dot", StringComparison.Ordinal));
        Assert.Contains("data-autoplay=\"7000\"", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-slider-pause aria-label=\"Pause slides\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("thumbnails")]
    [InlineData("thumbnails-side")]
    public void Thumbnails_TakeThePlaceOfTheDots_AndOpenTheirSlide(string variant)
    {
        HeroSliderRenderModel model = Model("a", "b") with
        {
            VariantId = variant,
            Controls = "dots",
            Previews = [new("First <b>", "/media/one.jpg"), new("Second")],
        };
        string html = Renderer.RenderHeroSlider(model);

        Assert.Equal(2, html.Split("data-umbfy-slider-dot").Length - 1);
        Assert.DoesNotContain("umbfy-hero-slider__dot\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Go to slide 1: First &lt;b&gt;\" aria-current=\"true\"", html, StringComparison.Ordinal);
        Assert.Contains("<img src=\"/media/one.jpg\" alt=\"\"", html, StringComparison.Ordinal);
        // No picture: the slide's number, not an empty frame. No arrows and no autoplay: no empty bar either.
        Assert.Contains("umbfy-hero-slider__thumb-image\">2</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-hero-slider__bar", html, StringComparison.Ordinal);

        Assert.Contains("data-umbfy-slider-pause", Renderer.RenderHeroSlider(model with { AutoplaySeconds = 5 }), StringComparison.Ordinal);
        // Without previews every slide still has a button.
        Assert.Equal(2, Renderer.RenderHeroSlider(model with { Previews = null }).Split("data-umbfy-slider-dot").Length - 1);
    }

    [Fact]
    public void EditorTexts_AreEncoded()
    {
        string html = Renderer.RenderHeroSlider(Model("a", "b") with { Label = "\"><script>x</script>", AnchorId = "\"x" });
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("id=\"\"x", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null, 0)]
    [InlineData("off", 0)]
    [InlineData("-5", 0)]
    [InlineData("1", 4)]
    [InlineData("7", 7)]
    [InlineData("900", 30)]
    public void Autoplay_IsOffOrReadable(string? stored, int seconds) => Assert.Equal(seconds, HeroSliderLayout.Autoplay(stored));

    [Theory]
    [InlineData("dots", "dots")]
    [InlineData("ARROWS", "arrows")]
    [InlineData("none", "arrows-dots")]
    [InlineData(null, "arrows-dots")]
    public void Controls_FallBackToArrowsAndDots(string? stored, string expected) => Assert.Equal(expected, HeroSliderLayout.Controls(stored));

    [Fact]
    public void AFormInASlide_IsFoundByTheFormEndpoint()
    {
        IPublishedElement form = Fake.Element(SiteBuilderAliases.ContactFormBlock);
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent, (SiteBuilderAliases.HeroForm, List(form)));
        IPublishedElement slider = Fake.Element(ComponentSchemaAliases.HeroSliderContent, (SiteBuilderAliases.HeroSliderSlides, List(hero)));

        Assert.Same(form, EmbeddedBlocks.Find(slider, form.Key));
        Assert.Same(hero, EmbeddedBlocks.Find(slider, hero.Key));
        Assert.Same(form, ContactFormSubmissionHandler.FindInGrid([new BlockGridItem(slider.Key, slider, Guid.Empty, null!)], form.Key));
        Assert.Null(EmbeddedBlocks.Find(slider, Guid.NewGuid()));
    }

    [Fact]
    public void ASliderOpensThePage_LikeAHero()
    {
        Assert.True(EmbeddedBlocks.IsBanner(ComponentSchemaAliases.HeroSliderContent));
        Assert.True(EmbeddedBlocks.IsBanner(ComponentSchemaAliases.HeroContent));
        Assert.False(EmbeddedBlocks.IsBanner(ComponentSchemaAliases.TextSectionContent));
    }

    [Fact]
    public void Schema_Grid_AndLicensing_KnowTheSlider()
    {
        Assert.Contains(ComponentSchemaAliases.HeroSliderContentKey, BlockGridLayout.PackageBlockKeys);
        // It is a page band: never offered inside columns, and never inside itself.
        Assert.DoesNotContain(ComponentSchemaAliases.HeroSliderContentKey, BlockGridLayout.ColumnContentKeys);
        Assert.Contains(StarterKitComponentSchemaInstaller.FriendlyElements, e => e.Key == ComponentSchemaAliases.HeroSliderContentKey);
        Assert.Equal(StarterKitConstants.HeroSliderComponentId, UmbfyFeatureCatalog.ForElement(ComponentSchemaAliases.HeroSliderContent)?.Key);
        Assert.True(RetiredSchema.IsPackageDataType(SiteBuilderAliases.VariantDataTypeKey(StarterKitConstants.HeroSliderComponentId)));
        Assert.Equal(HeroSliderLayout.ControlChoices, StarterKitComponentSchemaInstaller.HeroSliderControlItems.Split(',').Select(i => i.Split('|')[0]));
    }
}
