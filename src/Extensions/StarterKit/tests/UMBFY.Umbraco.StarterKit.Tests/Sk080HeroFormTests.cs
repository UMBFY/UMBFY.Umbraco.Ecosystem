using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.80: Hero › Split with Form — a Contact Form or Newsletter Signup beside the copy.</summary>
public sealed class Sk080HeroFormTests
{
    private const string Form = "<section class=\"umbfy-block umbfy-component--contact-form\"><form data-umbfy-contact-form></form></section>";
    private static readonly FoundationMarkupRenderer Renderer = new();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static async Task<HeroRenderModel> Hero(HeroContent content, string variant)
    {
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(content, variant, "site:default");
        return hero;
    }

    private static BlockListModel List(params IPublishedElement[] items) =>
        new([.. items.Select(i => new BlockListItem(i.Key, i, Guid.Empty, null!))]);

    [Fact]
    public void Registry_OffersSplitWithForm_WithStartAlignedCopy()
    {
        Assert.Contains(new HeroComponent().SupportedVariants, v => v.Id == "split-form" && v.Name == "Split with Form");
        Assert.False(HeroComponent.CentersText("split-form"));
    }

    [Fact]
    public async Task Form_GoesInASurfaceCard_AfterTheCopy_InsteadOfTheMedia()
    {
        HeroRenderModel hero = await Hero(new HeroContent(
            "Book a demo", SupportingText: "No card needed.", MediaUrl: "/media/app.png", MediaKind: MediaSourceKind.Image,
            HeadingLevel: 1, FormHtml: Form), "split-form");
        string html = Renderer.RenderHero(hero);

        Assert.Contains("<div class=\"umbfy-hero__form umbfy-scheme umbfy-scheme--surface\">" + Form + "</div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-hero__media", html, StringComparison.Ordinal);
        int support = html.IndexOf("umbfy-hero__support", StringComparison.Ordinal);
        Assert.True(support > html.IndexOf("Book a demo", StringComparison.Ordinal) && support < html.IndexOf("umbfy-hero__form", StringComparison.Ordinal),
            "the supporting line stays with the copy, above the form");
    }

    [Fact]
    public async Task WithoutAForm_TheMediaShows_AsInASplitHero()
    {
        string html = Renderer.RenderHero(await Hero(new HeroContent(
            "Book a demo", MediaUrl: "/media/app.png", MediaKind: MediaSourceKind.Image, HeadingLevel: 1), "split-form"));

        Assert.Contains("umbfy-hero__media", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-hero__form", html, StringComparison.Ordinal);
    }

    [Fact]
    public void EmbeddedBlocks_AreTheHeroForm_Only()
    {
        IPublishedElement contact = Fake.Element(SiteBuilderAliases.ContactFormBlock);
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent, (SiteBuilderAliases.HeroForm, List(contact)));
        IPublishedElement other = Fake.Element(ComponentSchemaAliases.FeatureGridContent, (SiteBuilderAliases.HeroForm, List(contact)));

        Assert.Equal([SiteBuilderAliases.HeroForm], EmbeddedBlocks.Of(hero).Select(s => s.Slot));
        Assert.Same(contact, EmbeddedBlocks.Find(hero, contact.Key));
        Assert.Empty(EmbeddedBlocks.Of(other));
        Assert.Null(EmbeddedBlocks.Find(hero, Guid.NewGuid()));
        Assert.Empty(EmbeddedBlocks.Of(Fake.Element(ComponentSchemaAliases.HeroContent)));
    }

    [Theory]
    [InlineData("split-form", true)]
    [InlineData("Split with Form", true)]
    [InlineData("split-left", false)]
    [InlineData(null, false)]
    public void TheHeroFormRenders_OnlyUnderSplitWithForm(string? variant, bool renders)
    {
        IPublishedElement contact = Fake.Element(SiteBuilderAliases.ContactFormBlock);
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent, (SiteBuilderAliases.HeroForm, List(contact)));
        IPublishedElement settings = Fake.Element(ComponentSchemaAliases.HeroSettings, ("variant", variant is null ? null : new[] { variant }));

        Assert.Equal(renders, EmbeddedBlocks.ToRender(hero, settings).Any());
        // A posted form is still found whatever the style (it may have been rendered before the style changed).
        Assert.Same(contact, EmbeddedBlocks.Find(hero, contact.Key));
    }

    [Fact]
    public void FormEndpoints_FindAFormInsideAHero_InTheGridAndInAreas()
    {
        IPublishedElement contact = Fake.Element(SiteBuilderAliases.ContactFormBlock);
        IPublishedElement hero = Fake.Element(ComponentSchemaAliases.HeroContent, (SiteBuilderAliases.HeroForm, List(contact)));
        BlockGridItem top = new(hero.Key, hero, Guid.Empty, null!);
        Assert.Same(contact, ContactFormSubmissionHandler.FindInGrid([top], contact.Key));

        IPublishedElement section = Fake.Element("umbfySection");
        BlockGridItem parent = new(section.Key, section, Guid.Empty, null!)
        {
            Areas = [new BlockGridArea([top], "main", 1, 12)],
        };
        Assert.Same(contact, ContactFormSubmissionHandler.FindInGrid([parent], contact.Key));
        Assert.Null(ContactFormSubmissionHandler.FindInGrid([parent], Guid.NewGuid()));
    }

    [Fact]
    public void Stylesheet_StacksTheCardUntilTheHeroHasRoom_AndFlattensTheEmbeddedBlock()
    {
        Assert.Contains("container: umbfy-hero / inline-size;", Css, StringComparison.Ordinal);
        Assert.Contains("@container umbfy-hero (min-width: 50rem)", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-hero__form > .umbfy-block {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-hero__form .umbfy-newsletter__fields { grid-template-columns: repeat(auto-fit, minmax(min(100%, 12rem), 1fr)); }", Css, StringComparison.Ordinal);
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
