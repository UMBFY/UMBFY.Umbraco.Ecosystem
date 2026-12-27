using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.84: Testimonials — figure / blockquote / figcaption, eight styles, carousel buttons.</summary>
public sealed class Sk084TestimonialsTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static TestimonialItem Item(int n, string? avatar = "/media/ana.jpg") =>
        new($"Quote {n}", $"Ana {n}", "CTO", "Acme", avatar, "/media/acme.svg", Rating: 4);

    private static string Render(string variant, int items = 3, string? avatar = "/media/ana.jpg") =>
        Renderer.RenderTestimonials(new(
            new TestimonialsContent("What clients say", [.. Enumerable.Range(1, items).Select(i => Item(i, avatar))]),
            variant,
            "site:default",
            "umbfy-block umbfy-component--testimonials umbfy-component--variant-" + variant));

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    [Fact]
    public void ATestimonial_IsAFigure_TheQuoteAloneInTheBlockquote_TheAuthorInTheFigcaption()
    {
        string html = Render("grid", items: 1);

        Assert.Contains("<li class=\"umbfy-testimonial\"><figure class=\"umbfy-testimonial__figure\"><div class=\"umbfy-testimonial__body\">", html, StringComparison.Ordinal);
        Assert.Contains("<blockquote class=\"umbfy-testimonial__quote\"><p>Quote 1</p></blockquote>", html, StringComparison.Ordinal);
        Assert.Contains("<figcaption class=\"umbfy-testimonial__author\"><img class=\"umbfy-testimonial__avatar\"", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-testimonial__who\"><cite class=\"umbfy-testimonial__name\">Ana 1</cite><span class=\"umbfy-testimonial__role\">CTO, Acme</span></div>", html, StringComparison.Ordinal);
        Assert.Contains("<img class=\"umbfy-testimonial__logo\" src=\"/media/acme.svg\" alt=\"\"", html, StringComparison.Ordinal);

        // The logo leads the card; the rating precedes the quote, outside the blockquote (it is not part of what was said).
        Assert.True(At(html, "umbfy-testimonial__logo") < At(html, "umbfy-testimonial__rating"));
        Assert.True(At(html, "umbfy-testimonial__rating") < At(html, "<blockquote"));
        Assert.Contains("aria-label=\"Rated 4 out of 5\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<footer>", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("grid")]
    [InlineData("single")]
    [InlineData("highlighted")]
    [InlineData("featured-card")]
    [InlineData("carousel")]
    [InlineData("masonry")]
    [InlineData("split")]
    [InlineData("minimal")]
    public void EachStyle_MarksItsList(string variant) =>
        Assert.Contains($"<ul class=\"umbfy-testimonials__list umbfy-testimonials__list--{variant}\"", Render(variant), StringComparison.Ordinal);

    [Fact]
    public void PhotoSpotlight_ShowsTheAvatarLarge_InsteadOfTheSmallOne()
    {
        string html = Render("split", items: 1);

        Assert.Contains("<li class=\"umbfy-testimonial umbfy-testimonial--photo\">", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-testimonial__photo\"><img src=\"/media/ana.jpg\" alt=\"\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-testimonial__avatar", html, StringComparison.Ordinal);

        string noPhoto = Render("split", items: 1, avatar: null);
        Assert.DoesNotContain("umbfy-testimonial__photo", noPhoto, StringComparison.Ordinal);
        Assert.DoesNotContain("--photo", noPhoto, StringComparison.Ordinal);
    }

    [Fact]
    public void Carousel_GetsHiddenPreviousNextButtons_RevealedByScript()
    {
        string html = Render("carousel");

        Assert.Contains("<div class=\"umbfy-carousel\" data-umbfy-carousel><ul class=\"umbfy-testimonials__list umbfy-testimonials__list--carousel\" tabindex=\"0\"", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-carousel__controls\" hidden><button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-prev aria-label=\"Previous: Testimonials\">", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-carousel-next aria-label=\"Next: Testimonials\"", html, StringComparison.Ordinal);

        // One quote: nothing to scroll, no buttons.
        Assert.DoesNotContain("data-umbfy-carousel", Render("carousel", items: 1), StringComparison.Ordinal);
    }

    [Fact]
    public void CarouselScript_IsShipped_LoadedOnPages_AndListedAsARequiredAsset()
    {
        string script = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-carousel.js"));
        Assert.Contains("[data-umbfy-carousel]", script, StringComparison.Ordinal);
        Assert.Contains("prefers-reduced-motion", script, StringComparison.Ordinal);

        // 0.105: loaded through umbfy-enhance.js, which UmbfyScripts writes on every page, on a page with a carousel.
        string helpers = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs"));
        Assert.Contains("umbfy-enhance.js", helpers, StringComparison.Ordinal);
        string loader = File.ReadAllText(Path.Combine(Root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-enhance.js"));
        Assert.Contains("[\"umbfy-carousel.js\", \"[data-umbfy-carousel]\"]", loader, StringComparison.Ordinal);
        string fixture = File.ReadAllText(Path.Combine(Root, "tests/StarterKit/CleanHost/Fixtures/expected-installed.json"));
        Assert.Contains("App_Plugins/UMBFY.StarterKit/umbfy-carousel.js", fixture, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Wall of Quotes", "masonry")]
    [InlineData("Photo Spotlight", "split")]
    [InlineData("Single Quote", "single")]
    [InlineData("FEATURED-CARD", "featured-card")]
    [InlineData(null, "grid")]
    [InlineData("retired", "grid")]
    public void StyleNames_AndUnknownStyles_Resolve(string? stored, string expected) =>
        Assert.Equal(expected, TestimonialsLayout.Normalize(stored));

    [Fact]
    public void Registry_ListsEveryStyle_GridFirst()
    {
        Assert.Equal(TestimonialsLayout.Variants, TestimonialsComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("grid", TestimonialsComponent.Instance.DefaultVariantId);
        Assert.All(TestimonialsComponent.Instance.SupportedVariants, v => Assert.True(v.Description.Length > 20, v.Id));
    }

    [Fact]
    public void Stylesheet_StylesTheNewMarkup_AndReadsOnDarkSections()
    {
        Assert.Contains(".umbfy-testimonial__author { margin-top: auto; display: flex; align-items: center;", Css, StringComparison.Ordinal);
        Assert.Contains(":is(.umbfy-on-dark, .umbfy-has-bg-image) .umbfy-testimonial:not(.umbfy-scheme, .umbfy-has-bg, [class*=\"umbfy-cd--preset-\"]) > .umbfy-testimonial__figure {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-testimonials__list--masonry { display: block; columns: 18rem 3;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-carousel__controls[hidden] { display: none; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-testimonial blockquote {", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-testimonial footer", Css, StringComparison.Ordinal);
    }

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
