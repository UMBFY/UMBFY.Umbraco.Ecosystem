using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.92: Image Gallery and Video Embed — styles, lightbox, image shape, video files and the rules behind them.</summary>
public sealed class Sk092MediaTests
{
    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());
    private static readonly string Root = FindRoot();
    private static readonly string Css = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css");

    private static string Classes(string component, string variant) => "umbfy-block umbfy-component--" + component + " umbfy-component--variant-" + variant;

    private static readonly UmbfyButtonGroup Buttons = new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator())
        .Resolve([new UmbfyButtonInput(new UmbfyLinkInput("Book a demo", Url: "/demo/"))]);

    // ------------------------------------------------------------------ Gallery

    private static readonly GalleryItem[] Images =
    [
        new("/media/a.jpg", "Harbour at dawn", "The harbour", Width: 1600, Height: 1067),
        new("/media/b.jpg", "Boats"),
        new("/media/c.jpg"),
        new("/media/d.jpg"),
        new("/media/e.jpg"),
        new("/media/f.jpg"),
        new("/media/g.jpg"),
    ];

    private static string Gallery(string variant, bool lightbox = false, string shape = "auto", IReadOnlyList<GalleryItem>? items = null) =>
        Renderer.RenderGallery(new(new ImageGalleryContent("Our work", items ?? Images, "Recent projects.", lightbox, Buttons: Buttons, ImageShape: shape),
            variant, "site:default", Classes("image-gallery", variant), InstanceId: "g1"));

    [Theory]
    [InlineData("Masonry-like", "masonry")]
    [InlineData("Featured Image", "featured")]
    [InlineData("Featured First", "featured")]
    [InlineData("slider", "carousel")]
    [InlineData("Mosaic", "mosaic")]
    [InlineData("nonsense", "grid")]
    [InlineData(null, "grid")]
    public void Gallery_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, GalleryLayout.Normalize(value));

    [Fact]
    public void Gallery_ImageShape_SetsTheRatio_ExceptWhereTilesHaveTheirOwnShape()
    {
        Assert.Equal("16 / 9", GalleryLayout.Ratio("grid", "16-9"));
        Assert.Equal("1 / 1", GalleryLayout.Ratio("carousel", "1-1"));
        Assert.Null(GalleryLayout.Ratio("grid", "auto"));
        Assert.Null(GalleryLayout.Ratio("grid", "7-5"));
        Assert.Null(GalleryLayout.Ratio("masonry", "16-9"));
        Assert.Null(GalleryLayout.Ratio("mosaic", "1-1"));

        Assert.Contains("style=\"--umbfy-gallery-ratio:3 / 4\"", Gallery("grid", shape: "3-4"), StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-gallery-ratio", Gallery("grid"), StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-gallery-ratio", Gallery("masonry", shape: "16-9"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("grid")]
    [InlineData("masonry")]
    [InlineData("featured")]
    [InlineData("carousel")]
    [InlineData("mosaic")]
    public void Gallery_EveryStyle_RendersItsList_IntroAndButtons(string variant)
    {
        string html = Gallery(variant);
        Assert.Contains("umbfy-gallery__list umbfy-gallery__list--" + variant, html, StringComparison.Ordinal);
        Assert.Contains("Recent projects.", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/demo/\"", html, StringComparison.Ordinal);
        Assert.Equal(Images.Length, html.Split("class=\"umbfy-gallery__item").Length - 1);
    }

    [Fact]
    public void Gallery_LeadTiles_FeaturedFirstAndTheFirstOfEachMosaicGroup()
    {
        Assert.Equal(1, Gallery("featured").Split("umbfy-gallery__item--lead").Length - 1);
        Assert.Equal(2, Gallery("mosaic").Split("umbfy-gallery__item--lead").Length - 1); // tiles 1 and 6 of 7
        Assert.DoesNotContain("umbfy-gallery__item--lead", Gallery("grid"), StringComparison.Ordinal);
        Assert.True(GalleryLayout.IsLead("mosaic", 5));
        Assert.False(GalleryLayout.IsLead("mosaic", 3));
        Assert.False(GalleryLayout.UsesColumns("mosaic")); // its own four columns, so every group tiles exactly
        Assert.True(GalleryLayout.UsesColumns("masonry"));
    }

    [Fact]
    public void Gallery_UsesTheImagesRealSize_AndResponsiveSources()
    {
        string html = Gallery("grid");
        Assert.Contains("width=\"1600\" height=\"1067\"", html, StringComparison.Ordinal);
        Assert.Contains("width=\"1200\" height=\"900\"", html, StringComparison.Ordinal); // unknown size: a 4:3 placeholder
        Assert.Contains("srcset=\"/media/a.jpg?width=480 480w", html, StringComparison.Ordinal);
        Assert.Contains("alt=\"\"", html, StringComparison.Ordinal); // no alt text: decorative, never the file name
        Assert.Contains("<figcaption class=\"umbfy-gallery__caption\">The harbour</figcaption>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Gallery_Lightbox_LinksToALargeVersion_AndWorksWithoutJavaScript()
    {
        Assert.DoesNotContain("data-umbfy-lightbox", Gallery("grid"), StringComparison.Ordinal);

        string html = Gallery("grid", lightbox: true);
        Assert.Contains("<ul class=\"umbfy-gallery__list umbfy-gallery__list--grid\" data-umbfy-lightbox>", html, StringComparison.Ordinal);
        // Resized for the screen (never the camera original) when the image can be resized.
        Assert.Contains("<a class=\"umbfy-gallery__zoom\" href=\"/media/a.jpg?width=1920\" data-umbfy-lightbox-item>", html, StringComparison.Ordinal);
        Assert.Contains("(view larger)", html, StringComparison.Ordinal);
        Assert.DoesNotContain("target=\"_blank\"", html, StringComparison.Ordinal);

        // An image that cannot be resized (e.g. SVG) links to itself.
        string svg = Gallery("grid", lightbox: true, items: [new GalleryItem("/media/logo.svg", "Logo")]);
        Assert.Contains("href=\"/media/logo.svg\" data-umbfy-lightbox-item", svg, StringComparison.Ordinal);
    }

    [Fact]
    public void Gallery_Carousel_HasButtons_OnlyWithMoreThanOneImage()
    {
        string html = Gallery("carousel");
        Assert.Contains("<div class=\"umbfy-carousel\" data-umbfy-carousel>", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Previous: Images\"", html, StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Next: Images\"", html, StringComparison.Ordinal);
        Assert.Contains("tabindex=\"0\" aria-label=\"Images (scroll sideways)\"", html, StringComparison.Ordinal);

        Assert.DoesNotContain("data-umbfy-carousel", Gallery("carousel", items: [Images[0]]), StringComparison.Ordinal);
    }

    [Fact]
    public void LightboxScript_IsShipped_LoadedOnPages_AndAccessible()
    {
        string script = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-lightbox.js");
        foreach (string part in new[] { "[data-umbfy-lightbox]", "showModal", "ArrowRight", "pointerup", "opener?.focus()", "e.metaKey", "aria-label" })
        {
            Assert.Contains(part, script, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("innerHTML", script, StringComparison.Ordinal); // captions are text, never markup
        Assert.Contains("umbfy-lightbox.js", (Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs") + Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-enhance.js")), StringComparison.Ordinal);
        Assert.Contains("App_Plugins/UMBFY.StarterKit/umbfy-lightbox.js", Read("tests/StarterKit/CleanHost/Fixtures/expected-installed.json"), StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ Video

    private static string Video(string variant, VideoEmbedContent content) =>
        Renderer.RenderVideo(new(content, variant, "site:default", Classes("video-embed", variant), InstanceId: "v1"));

    private static readonly VideoEmbedContent YouTube = new(
        "Product tour", ApprovedVideoProvider.YouTube, "https://www.youtube-nocookie.com/embed/abc123", "/media/cover.jpg",
        Description: "Two minutes.", Buttons: Buttons);

    private static readonly VideoEmbedContent File = new(
        "", ApprovedVideoProvider.None, PosterUrl: "/media/cover.jpg", VideoUrl: "/media/tour.webm", Title: "Factory tour");

    [Theory]
    [InlineData("Full Width", "responsive")]
    [InlineData("Centred", "contained")]
    [InlineData("Text Beside", "split")]
    [InlineData("Video First", "split-reverse")]
    [InlineData("nonsense", "responsive")]
    [InlineData(null, "responsive")]
    public void Video_NormalizesIdsAndNames(string? value, string expected) => Assert.Equal(expected, VideoLayout.Normalize(value));

    [Fact]
    public void Video_File_PlaysInTheNativePlayer_DownloadingNothingBeforePlay()
    {
        string html = Video("responsive", File);
        Assert.Contains("<div class=\"umbfy-video umbfy-video--file\" style=\"aspect-ratio:16/9\"><video controls playsinline preload=\"none\" poster=\"/media/cover.jpg\" aria-label=\"Factory tour\"><source src=\"/media/tour.webm\" type=\"video/webm\"></video></div>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<iframe", html, StringComparison.Ordinal);
        Assert.DoesNotContain("autoplay", html, StringComparison.Ordinal);

        // No poster: the first frame shows (metadata only).
        Assert.Contains("preload=\"metadata\"", Video("responsive", File with { PosterUrl = null }), StringComparison.Ordinal);
    }

    [Fact]
    public void Video_PlayerTitle_FallsBackToHeading_ThenVideo()
    {
        Assert.Contains("title=\"Product tour\"", Video("responsive", YouTube), StringComparison.Ordinal);
        Assert.Contains("title=\"Video\"", Video("responsive", YouTube with { Heading = "" }), StringComparison.Ordinal);
        Assert.Contains("aria-label=\"Video\"", Video("responsive", File with { Title = null }), StringComparison.Ordinal);
    }

    [Fact]
    public void Video_DescriptionAndButtons_UnderTheHeading_OrBesideThePlayer()
    {
        string wide = Video("responsive", YouTube);
        Assert.Contains("Two minutes.", wide, StringComparison.Ordinal);
        Assert.Contains("href=\"/demo/\"", wide, StringComparison.Ordinal);
        Assert.True(wide.IndexOf("umbfy-video-embed__media", StringComparison.Ordinal) < wide.IndexOf("href=\"/demo/\"", StringComparison.Ordinal));
        Assert.DoesNotContain("umbfy-video-embed__split", wide, StringComparison.Ordinal);

        foreach (string variant in new[] { "split", "split-reverse" })
        {
            string split = Video(variant, YouTube);
            Assert.Contains("<div class=\"umbfy-video-embed__split umbfy-video-embed__split--" + variant + "\"><div class=\"umbfy-video-embed__intro\">", split, StringComparison.Ordinal);
            // Text first in the markup (read first), the player beside it; Video First only swaps them visually.
            Assert.True(split.IndexOf("href=\"/demo/\"", StringComparison.Ordinal) < split.IndexOf("<iframe", StringComparison.Ordinal));
        }

        Assert.Contains("umbfy-video-embed__media--contained", Video("contained", YouTube), StringComparison.Ordinal);
    }

    [Fact]
    public void Video_WithoutAPlayableSource_SaysSo_InPreview()
    {
        VideoEmbedContent none = new("Tour", ApprovedVideoProvider.None);
        Assert.False(none.HasVideo);
        Assert.Contains("Video unavailable.", Video("responsive", none), StringComparison.Ordinal);
        Assert.False(new VideoEmbedContent("Tour", ApprovedVideoProvider.YouTube).HasVideo); // provider without an embed URL
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", MediaSourceKind.YouTube)]
    [InlineData("https://youtu.be/dQw4w9WgXcQ", MediaSourceKind.YouTube)]
    [InlineData("https://vimeo.com/76979871", MediaSourceKind.Vimeo)]
    [InlineData("/media/abc/tour.mp4", MediaSourceKind.Video)]
    [InlineData("https://cdn.example.com/clip.webm?v=2", MediaSourceKind.Video)]
    [InlineData("http://cdn.example.com/clip.mp4", MediaSourceKind.None)] // not https
    [InlineData("//cdn.example.com/clip.mp4", MediaSourceKind.None)] // protocol-relative
    [InlineData("javascript:alert(1)//.mp4", MediaSourceKind.None)]
    [InlineData("https://example.com/page", MediaSourceKind.None)]
    [InlineData("", MediaSourceKind.None)]
    [InlineData(null, MediaSourceKind.None)]
    public void VideoSource_ReadsALinkTypedBefore092(string? url, MediaSourceKind expected)
    {
        MediaSourceValue value = MediaSourceValue.FromUrl(url);
        Assert.Equal(expected, value.Kind);
        if (expected is MediaSourceKind.YouTube or MediaSourceKind.Vimeo)
        {
            Assert.NotNull(value.EmbedUrl);
        }
    }

    [Fact]
    public void VideoFile_TypeFollowsTheExtension()
    {
        Assert.True(MediaSourceValue.IsVideoFile("/media/a.MP4?x=1#t"));
        Assert.False(MediaSourceValue.IsVideoFile("/media/a.mov"));
        Assert.Equal("video/webm", MediaSourceValue.VideoMimeType("/media/a.webm?v=1"));
        Assert.Equal("video/mp4", MediaSourceValue.VideoMimeType("/media/a.mp4"));
    }

    // ------------------------------------------------------------------ Schema, editor, CSS, picker

    [Fact]
    public void Schema_AddsTheNewFieldsAdditively_MovesTheLinkToVideoSource_AndGridLayout()
    {
        string media = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Media.cs");
        foreach (string part in new[]
                 {
                     "Prop(\"buttons\", \"Buttons\", buttonGroup", "Prop(\"imageShape\", \"Image Shape\", shape", "SiteBuilderAliases.AspectRatioDataTypeKey",
                     "SiteBuilderAliases.VideoSourceDataTypeKey", "[\"kinds\"] = \"video,youtube,vimeo\"", "[\"poster\"] = false",
                     "RepointPropertyAsync(ComponentSchemaAliases.VideoEmbedContentKey, \"sourceUrl\", source, [dts.TextBox.Key]",
                     "FullWidthProp(\"description\", \"Description\", dts.Description",
                 })
        {
            Assert.Contains(part, media, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("RemoveProperty", media, StringComparison.Ordinal);
        string design = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Design.cs");
        Assert.Contains("ComponentSchemaAliases.ImageGallerySettingsKey", design.Split("private static readonly Guid[] GridSettingsKeys =")[1].Split(';')[0], StringComparison.Ordinal);
        Assert.Contains("EnsureMediaFieldsAsync(dts, buttonGroup", design, StringComparison.Ordinal);
        Assert.DoesNotContain("VideoEmbedSettingsKey", design.Split("NoIntroSettingsKeys =")[1].Split(';')[0], StringComparison.Ordinal);
    }

    [Fact]
    public void Editor_LimitsTheKinds_HidesThePoster_AndReadsAPlainLink()
    {
        string editor = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/media-source.element.ts");
        foreach (string part in new[] { "getValueByAlias<unknown>(\"kinds\")", "getValueByAlias<unknown>(\"poster\") !== false", "typeof raw === \"string\"", "function fromLink", "Currently linked" })
        {
            Assert.Contains(part, editor, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Css_HasEveryStyle_TheLightbox_AndGridLayout()
    {
        foreach (string rule in new[]
                 {
                     ".umbfy-gallery__list--masonry", ".umbfy-gallery__list--featured > .umbfy-gallery__item--lead", ".umbfy-gallery__list--mosaic",
                     ".umbfy-gallery__list--carousel", "aspect-ratio: var(--umbfy-gallery-ratio, 4 / 3)", ".umbfy-grid--fixed .umbfy-gallery__list--masonry",
                     ".umbfy-gallery__list:is(.umbfy-gallery__list--grid, .umbfy-gallery__list--featured)", ".umbfy-gallery__item--lead:nth-child(10n + 6)",
                     ".umbfy-lightbox[open]", ".umbfy-lightbox__button[hidden]", "html.umbfy-lightbox-open",
                     ".umbfy-video video", ".umbfy-video-embed__split--split-reverse > .umbfy-video-embed__media", ".umbfy-video-embed__media--contained",
                 })
        {
            Assert.Contains(rule, Css, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("umbfy-component--variant-masonry .umbfy-gallery__list", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void Picker_DrawsEveryStyle()
    {
        string variants = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/shared/variants.ts");
        string picker = Read("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/variant-picker.element.ts");
        foreach (string layout in new[] { "gallery-grid", "gallery-masonry", "gallery-featured", "gallery-carousel", "gallery-mosaic", "video-wide", "video-centred", "video-text", "video-first" })
        {
            Assert.Contains('"' + layout + '"', variants, StringComparison.Ordinal);
            // Its own drawing, or (Full Width) the family's base drawing.
            Assert.True(
                picker.Contains("data-layout=\"" + layout + "\"", StringComparison.Ordinal) ||
                picker.Contains("data-layout^=\"" + layout.Split('-')[0] + "-\"", StringComparison.Ordinal),
                layout);
        }
    }

    [Fact]
    public void Registry_ListsTheNewStyles()
    {
        Assert.Equal(GalleryLayout.Variants, ImageGalleryComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal(VideoLayout.Variants, VideoEmbedComponent.Instance.SupportedVariants.Select(v => v.Id));
    }

    private static string Read(string relative) => System.IO.File.ReadAllText(Path.Combine(Root, relative));

    private static string FindRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !System.IO.File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
