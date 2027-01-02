using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// A page has one h1. The layout writes the page title only when the page does not open with a Hero or Hero Slider,
/// so the Hero that opens the page keeps its h1 and any other Hero gives it up (rc.6 validation found a Hero Slider
/// under a Hero rendering a second one).
/// </summary>
public sealed class OnePageHeadingTests
{
    private static readonly IPublishedElement OpeningHero = Fake.Element(ComponentSchemaAliases.HeroContent, Guid.NewGuid());
    private static readonly IPublishedElement LaterHero = Fake.Element(ComponentSchemaAliases.HeroContent, Guid.NewGuid());
    private static readonly IPublishedElement Slider = Fake.Element(ComponentSchemaAliases.HeroSliderContent, Guid.NewGuid());
    private static readonly IPublishedElement Slide = Fake.Element(ComponentSchemaAliases.HeroContent, Guid.NewGuid());

    private static IPublishedContent Page(params IPublishedElement[] blocks) =>
        Fake.Content(
            "umbfyPage",
            Guid.NewGuid(),
            (SiteBuilderAliases.BlocksProperty, new BlockGridModel([.. blocks.Select(b => new BlockGridItem(b.Key, b, Guid.Empty, null!))], null)));

    private static UmbfyBlockContext Block(IPublishedContent? page, IPublishedElement content, int embeddedIndex = 0, Guid? embeddedIn = null) =>
        new(content, null, content.Key, new UmbfyRenderContext(null!, page, "en-US", false), new Dictionary<string, string>())
        {
            EmbeddedIndex = embeddedIndex,
            EmbeddedIn = embeddedIn,
        };

    [Fact]
    public void TheHeroThatOpensThePage_KeepsTheH1()
    {
        IPublishedContent page = Page(OpeningHero, LaterHero);

        Assert.True(HeroBlockMapper.OpensPage(Block(page, OpeningHero)));
    }

    [Fact]
    public void AHeroFurtherDown_GivesItUp()
    {
        IPublishedContent page = Page(OpeningHero, LaterHero);

        Assert.False(HeroBlockMapper.OpensPage(Block(page, LaterHero)));
    }

    [Fact]
    public void TheFirstSlide_OfASliderThatOpensThePage_KeepsIt_AndTheOthersDoNot()
    {
        IPublishedContent page = Page(Slider, LaterHero);

        Assert.True(HeroBlockMapper.OpensPage(Block(page, Slide, embeddedIndex: 0, embeddedIn: Slider.Key)));
        Assert.False(HeroBlockMapper.OpensPage(Block(page, Slide, embeddedIndex: 1, embeddedIn: Slider.Key)));
        Assert.False(HeroBlockMapper.OpensPage(Block(page, LaterHero)));
    }

    [Fact]
    public void ASliderUnderAHero_HasNoH1AtAll()
    {
        IPublishedContent page = Page(OpeningHero, Slider);

        Assert.False(HeroBlockMapper.OpensPage(Block(page, Slide, embeddedIndex: 0, embeddedIn: Slider.Key)));
    }

    [Fact]
    public void AHeroInsideASection_LeavesTheH1ToThePageTitle()
    {
        IPublishedElement section = Fake.Element(ComponentSchemaAliases.TextSectionContent, Guid.NewGuid());
        IPublishedContent page = Page(section);

        Assert.False(HeroBlockMapper.OpensPage(Block(page, OpeningHero)));
    }

    [Fact]
    public void WithoutAPage_OrOnAnotherDocumentType_TheEditorsChoiceStands()
    {
        Assert.True(HeroBlockMapper.OpensPage(Block(null, LaterHero)));
        Assert.True(HeroBlockMapper.OpensPage(Block(Fake.Content("customDocType", Guid.NewGuid()), LaterHero)));
    }
}
