using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.83: Content + Media — nine layouts, the heading beside its text, and video in the media's place.</summary>
public sealed class Sk083ContentMediaTests
{
    private const string Image = "/media/team.jpg";
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

    private static string Render(string variant, ContentMediaContent? content = null, string css = "") =>
        Renderer.RenderContentMedia(new(
            content ?? new ContentMediaContent("Built for teams", RichTextHtml: "<p>Plan together.</p>", MediaUrl: Image, MediaAlt: "Team at work"),
            variant,
            "site:default",
            ("umbfy-block umbfy-component--content-media " + css).Trim()));

    private static int At(string html, string marker) => html.IndexOf(marker, StringComparison.Ordinal);

    [Theory]
    [InlineData("image-right", "columns", false)]
    [InlineData("image-left", "columns", true)]
    [InlineData("image-top", "stacked", true)]
    [InlineData("image-bottom", "stacked", false)]
    [InlineData("overlapping", "overlap", true)]
    [InlineData("contained", "columns", false)]
    [InlineData("split-screen-right", "split-screen", false)]
    [InlineData("split-screen-left", "split-screen", true)]
    [InlineData("background", "background", true)]
    public void EachStyle_HasItsLayout_AndTheHeadingSitsInTheCopy(string variant, string mode, bool mediaFirst)
    {
        string html = Render(variant);

        Assert.Contains(variant == mode ? $"umbfy-content-media--{variant} " : $"umbfy-content-media--{variant} umbfy-content-media--{mode}", html, StringComparison.Ordinal);
        Assert.Single(html.Split($"umbfy-content-media--{mode} ")[1..]);
        Assert.Equal(mediaFirst, html.Contains("umbfy-content-media--media-first", StringComparison.Ordinal));
        Assert.Contains("umbfy-content-media--has-media", html, StringComparison.Ordinal);

        // The heading is inside the copy, never above the whole grid.
        int copy = At(html, "umbfy-content-media__copy");
        Assert.True(copy > 0 && copy < At(html, "Built for teams") && At(html, "Built for teams") < At(html, "Plan together."));

        if (variant == "background")
        {
            Assert.Contains("<div class=\"umbfy-content-media__backdrop\" aria-hidden=\"true\"><img src=\"/media/team.jpg\" alt=\"\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("umbfy-content-media__media", html, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains("alt=\"Team at work\"", html, StringComparison.Ordinal);
            // Reading order follows the style; Split Screen media always leads (it opens the section on phones).
            int media = At(html, "umbfy-content-media__media");
            Assert.Equal(mediaFirst || mode == "split-screen", media < copy);
        }
    }

    [Theory]
    [InlineData("overlapping", true)]
    [InlineData("background", true)]
    [InlineData("image-right", false)]
    public void CopyOverMedia_IsACardOnTheSurfaceScheme(string variant, bool card) =>
        Assert.Equal(card, Render(variant).Contains("umbfy-content-media__copy umbfy-content-media__card umbfy-scheme umbfy-scheme--surface", StringComparison.Ordinal));

    [Fact]
    public void SplitScreenMedia_SitsOutsideTheContainer_SoItCanReachTheScreenEdge()
    {
        string html = Render("split-screen-left");
        Assert.True(At(html, "umbfy-content-media__media") < At(html, "umbfy-container"));
    }

    [Theory]
    [InlineData("image-right")]
    [InlineData("background")]
    [InlineData("split-screen-left")]
    public void WithoutMedia_EveryStyleIsATextSection(string variant)
    {
        string html = Render(variant, new ContentMediaContent("Text only", RichTextHtml: "<p>Body</p>"));

        Assert.Contains("umbfy-content-media--no-media", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-content-media__card", html, StringComparison.Ordinal);
    }

    [Fact]
    public void AVideoFile_PlaysWithControls_AndTheImageAsPoster()
    {
        string html = Render("image-right", new ContentMediaContent(
            "Demo", MediaUrl: Image, VideoKind: MediaSourceKind.Video, VideoUrl: "/media/demo.mp4", PosterUrl: Image));

        // 0.92: behind a poster nothing downloads until play.
        Assert.Contains("<video controls playsinline preload=\"none\" poster=\"/media/team.jpg\" aria-label=\"Demo\"><source src=\"/media/demo.mp4\" type=\"video/mp4\"></video>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("autoplay", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<img", html, StringComparison.Ordinal);
    }

    [Fact]
    public void YouTube_LoadsOnlyWhenPlayed_BehindAPoster()
    {
        string html = Render("image-left", new ContentMediaContent(
            "Tour", VideoKind: MediaSourceKind.YouTube, EmbedUrl: "https://www.youtube-nocookie.com/embed/abc123", PosterUrl: "/media/cover.jpg", MediaAlt: "Product tour"));

        Assert.Contains("<div class=\"umbfy-content-media__media umbfy-content-media__media--video\"><div class=\"umbfy-video\"><iframe src=\"https://www.youtube-nocookie.com/embed/abc123\" srcdoc=", html, StringComparison.Ordinal);
        Assert.Contains("title=\"Product tour\"", html, StringComparison.Ordinal);
        Assert.Contains("Play video: Product tour", System.Net.WebUtility.HtmlDecode(html), StringComparison.Ordinal);
        // The play button paints above the poster image (it was hidden under it, also in the Video block).
        Assert.Contains("span{position:relative;", System.Net.WebUtility.HtmlDecode(html), StringComparison.Ordinal);
    }

    [Fact]
    public void Background_ShowsAPicture_NeverPlaysAVideoBehindText()
    {
        string withVideoOnly = Render("background", new ContentMediaContent("Bg", VideoKind: MediaSourceKind.Video, VideoUrl: "/media/demo.mp4"));
        Assert.Contains("umbfy-content-media--no-media", withVideoOnly, StringComparison.Ordinal);
        Assert.DoesNotContain("<video", withVideoOnly, StringComparison.Ordinal);

        string withPoster = Render("background", new ContentMediaContent("Bg", VideoKind: MediaSourceKind.Video, VideoUrl: "/media/demo.mp4", PosterUrl: "/media/poster.jpg"));
        Assert.Contains("umbfy-content-media__backdrop", withPoster, StringComparison.Ordinal);
        Assert.DoesNotContain("<video", withPoster, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Split Screen — Image Left", "split-screen-left")]
    [InlineData("Overlapping Media", "overlapping")]
    [InlineData("Image Background", "background")]
    [InlineData("IMAGE-TOP", "image-top")]
    [InlineData(null, "image-right")]
    [InlineData("retired", "image-right")]
    public void StyleNames_AndUnknownStyles_Resolve(string? stored, string expected) =>
        Assert.Equal(expected, ContentMediaLayout.Normalize(stored));

    [Fact]
    public void Registry_ListsEveryLayout_ImageRightFirst()
    {
        Assert.Equal(ContentMediaLayout.Variants, ContentMediaComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("image-right", ContentMediaComponent.Instance.DefaultVariantId);
        Assert.All(ContentMediaComponent.Instance.SupportedVariants, v => Assert.True(v.Description.Length > 20, v.Id));
    }

    [Fact]
    public void Stylesheet_LaysOutEachMode()
    {
        Assert.Contains(".umbfy-content-media--columns.umbfy-content-media--has-media.umbfy-content-media--media-first .umbfy-content-media__grid { grid-template-columns: minmax(0, var(--umbfy-cm-media)) minmax(0, 1fr); }", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-content-media--overlap .umbfy-content-media__card { grid-column: 7 / -1;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-content-media--split-screen > .umbfy-content-media__media { position: absolute;", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-content-media__backdrop { position: absolute; inset: 0; z-index: -1; }", Css, StringComparison.Ordinal);
        // Media Width: narrow / wide set the media's share whichever side it is on (narrow was wide under Image Left).
        Assert.Contains(".umbfy-media-width-narrow .umbfy-content-media__grid { --umbfy-cm-media: .6fr; }", Css, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-component--variant-image-left .umbfy-content-media__media { order: -1; }", Css, StringComparison.Ordinal);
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
