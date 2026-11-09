using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.81: CTA Banner — one layout per style, alignment that moves copy and buttons together, image alt text.</summary>
public sealed class Sk081CtaBannerTests
{
    private const string Image = "/media/cta.jpg";
    private static readonly UmbfyLinkResolver Links = new();
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), Links);
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static UmbfyButtonGroup Buttons() =>
        new ButtonGroupResolver(Links, new PropertyEditorValueValidator()).Resolve(
            [new UmbfyButtonInput(new UmbfyLinkInput("Start free", Url: "/signup/"), ButtonStyleValue.Primary())],
            ButtonGroupAppearance.CtaDefaults);

    private static string Render(string variant, string? media = Image, string? alt = "Dashboard", string css = "umbfy-block umbfy-component--cta-banner") =>
        Renderer.RenderCtaBanner(new(
            new CtaBannerContent("Ready to launch?", Description: "Start in minutes.", MediaUrl: media, MediaAlt: alt, Buttons: Buttons()),
            variant,
            "site:default",
            css));

    [Theory]
    [InlineData("centered", "center", true, false)]
    [InlineData("split", "start", true, false)]
    [InlineData("horizontal", "start", false, false)]
    [InlineData("compact", "start", false, false)]
    [InlineData("full-background", "center", false, true)]
    public void EachStyle_PlacesTheImage_AndAlignsTheCopy(string variant, string align, bool mediaColumn, bool backdrop)
    {
        string html = Render(variant);

        string media = mediaColumn || backdrop ? "has-media" : "no-media";
        Assert.Contains($"umbfy-cta-banner--{variant} umbfy-cta-banner--{media}", html, StringComparison.Ordinal);
        Assert.Contains($"<div class=\"umbfy-cta-banner__inner umbfy-text-{align}\"><div class=\"umbfy-cta-banner__content\">", html, StringComparison.Ordinal);
        Assert.Equal(mediaColumn, html.Contains("<div class=\"umbfy-cta-banner__media\"><img src=\"/media/cta.jpg\" alt=\"Dashboard\"", StringComparison.Ordinal));
        Assert.Equal(backdrop, html.Contains("<div class=\"umbfy-cta-banner__backdrop\" aria-hidden=\"true\"><img src=\"/media/cta.jpg\" alt=\"\"", StringComparison.Ordinal));
        Assert.Equal(backdrop, html.Contains("umbfy-on-dark", StringComparison.Ordinal));
        Assert.Equal(1, Count(html, "Start free"));
    }

    [Fact]
    public void ButtonsLiveInTheContentColumn_AfterTheCopy()
    {
        string html = Render("split");
        int content = html.IndexOf("umbfy-cta-banner__content", StringComparison.Ordinal);
        int actions = html.IndexOf("umbfy-cta-banner__actions", StringComparison.Ordinal);
        int media = html.IndexOf("umbfy-cta-banner__media", StringComparison.Ordinal);

        Assert.True(content < html.IndexOf("Ready to launch?", StringComparison.Ordinal));
        Assert.True(html.IndexOf("Start in minutes.", StringComparison.Ordinal) < actions && actions < media);
    }

    [Theory]
    [InlineData("centered", "umbfy-text-start", "start")]
    [InlineData("centered", "umbfy-text-end", "end")]
    [InlineData("split", "umbfy-text-center", "center")]
    public void TheAlignmentSetting_MovesTheCopyAndTheButtons(string variant, string alignClass, string align)
    {
        string html = Render(variant, css: "umbfy-block umbfy-component--cta-banner " + alignClass);

        Assert.Contains($"umbfy-cta-banner__inner umbfy-text-{align}\"", html, StringComparison.Ordinal);
        Assert.Contains($"umbfy-btn-group--align-{align}", html, StringComparison.Ordinal);
    }

    [Fact]
    public void SplitWithoutAnImage_IsCentered()
    {
        string html = Render("split", media: null);

        Assert.Contains("umbfy-cta-banner--split umbfy-cta-banner--no-media", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-cta-banner__inner umbfy-text-center", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
    }

    [Fact]
    public void FullBackgroundWithoutAnImage_IsAPlainBand()
    {
        string html = Render("full-background", media: null);

        Assert.DoesNotContain("umbfy-cta-banner__backdrop", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-on-dark", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Full Background", "full-background")]
    [InlineData("HORIZONTAL", "horizontal")]
    [InlineData(null, "centered")]
    [InlineData("retired-style", "centered")]
    public void StyleNames_AndUnknownStyles_Resolve(string? stored, string expected) =>
        Assert.Equal(expected, CtaBannerLayout.Normalize(stored));

    [Fact]
    public void AnImageWithoutAltText_IsMarkedDecorative()
    {
        Assert.Contains("<img src=\"/media/cta.jpg\" alt=\"\"", Render("centered", alt: null), StringComparison.Ordinal);
    }

    [Fact]
    public void Stylesheet_KeepsTheSpacingPresets_AndLaysOutEachStyle()
    {
        // Compact / Full Background change the section space, never --umbfy-block-pad (set by the Spacing presets).
        Assert.Contains(".umbfy-cta-banner--compact { --umbfy-section-space:", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-cta-banner--full-background { --umbfy-section-space:", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("cta-banner.umbfy-component--variant-compact { --umbfy-block-pad", Css, StringComparison.Ordinal);
        // Alignment comes from the section's umbfy-text-* class on __inner, not a forced centre.
        Assert.DoesNotContain(".umbfy-component--cta-banner .umbfy-btn-group { justify-content: center; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain(".umbfy-component--cta-banner .umbfy-section-header { margin-inline: auto; }", Css, StringComparison.Ordinal);
        Assert.Contains("@container umbfy-cta (min-width: 48rem)", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-cta-banner__backdrop::after", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void Registry_DescribesWhatEachStyleDoesWithTheImage()
    {
        Dictionary<string, string> styles = CtaBannerComponent.Instance.SupportedVariants.ToDictionary(v => v.Id, v => v.Description);

        Assert.Equal(["centered", "horizontal", "split", "full-background", "compact"], styles.Keys);
        Assert.Contains("No image", styles["horizontal"], StringComparison.Ordinal);
        Assert.Contains("No image", styles["compact"], StringComparison.Ordinal);
        Assert.Contains("overlay", styles["full-background"], StringComparison.Ordinal);
    }

    private static int Count(string html, string text) =>
        (html.Length - html.Replace(text, string.Empty, StringComparison.Ordinal).Length) / text.Length;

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
