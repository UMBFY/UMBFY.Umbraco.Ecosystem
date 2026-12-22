using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;
using Rendering = UMBFY.Umbraco.StarterKit.Components.Rendering;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.14/15 + SK-UX-HEADING-01: Heading editor value shape and Content-tab adoption.</summary>
public sealed class HeadingEditorTests
{
    [Fact]
    public void HeadingValue_NormalizesJson_AndKeepsLegacyPlainText()
    {
        string json = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            text = "  Hello  ",
            element = "H3",
        });

        HeadingValue fromJson = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
        Assert.Equal("Hello", fromJson.Text);
        Assert.Equal("h3", fromJson.Element);
        Assert.Equal(3, fromJson.Level);

        HeadingValue fromPlain = HeadingValue.Read(
            Fake.Element("hero", ("heading", "Plain title"), ("headingLevel", "1")),
            "heading",
            "headingLevel");
        Assert.Equal("Plain title", fromPlain.Text);
        Assert.Equal("h1", fromPlain.Element);
    }

    [Fact]
    public void HeadingValue_ReadsEyebrowChrome_AndFallsBackToLegacyEyebrow()
    {
        string json = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            text = "Title",
            element = "h2",
            eyebrow = "Studio",
            eyebrowPosition = "bottom",
            eyebrowAlign = "center",
            weight = "l",
            line = "top",
            lineWidth = "s",
        });

        HeadingValue rich = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
        Assert.Equal("Studio", rich.Eyebrow);
        Assert.Equal("bottom", rich.EyebrowPosition);
        Assert.Equal("center", rich.EyebrowAlign);
        Assert.Equal("l", rich.Weight);
        Assert.Equal("top", rich.Line);
        Assert.Equal("s", rich.LineWidth);
        Assert.Contains("weight-l", rich.WeightClass, StringComparison.Ordinal);
        Assert.Contains("line-width-s", rich.LineWidthClass, StringComparison.Ordinal);
        Assert.True(rich.ShowsEyebrow);
    }

    [Fact]
    public void HeadingValue_EyebrowNone_HidesEyebrow_AndClearsEyebrowLines()
    {
        string json = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            text = "Title",
            element = "h1",
            eyebrow = "Hidden",
            eyebrowPosition = "none",
            line = "eyebrow-top",
            lineWidth = "l",
            weight = "d",
        });

        HeadingValue value = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
        Assert.Equal("none", value.EyebrowPosition);
        Assert.True(value.HasEyebrow);
        Assert.False(value.ShowsEyebrow);
        Assert.Equal("none", value.EffectiveLine);
        Assert.Equal(string.Empty, value.LineClass);
        Assert.Equal(string.Empty, value.LineWidthClass);
        Assert.Contains("weight-d", value.WeightClass, StringComparison.Ordinal);
        Assert.Equal(1, value.Level);
    }

    [Fact]
    public void HeadingValue_InvalidAndEmpty_DegradeSafely()
    {
        string junk = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            text = "",
            element = "div",
            eyebrowPosition = "sideways",
            weight = "xxl",
            line = "diagonal",
            lineWidth = "full",
            eyebrowAlign = "justify",
        });

        HeadingValue value = HeadingValue.Read(Fake.Element("hero", ("heading", junk)), "heading");
        Assert.Equal("", value.Text);
        Assert.Equal("h2", value.Element);
        Assert.Equal("top", value.EyebrowPosition);
        Assert.Equal("m", value.Weight);
        Assert.Equal("none", value.Line);
        Assert.Equal("m", value.LineWidth);
        Assert.Equal("start", value.EyebrowAlign);
        Assert.Equal("none", value.EffectiveLine);

        HeadingValue empty = HeadingValue.Read(Fake.Element("hero"), "heading");
        Assert.Equal("", empty.Text);
        Assert.False(empty.ShowsEyebrow);
    }

    [Fact]
    public void HeadingValue_LineWidths_AndAlignmentClasses()
    {
        foreach ((string width, string expected) in new[] { ("s", "line-width-s"), ("m", "line-width-m"), ("l", "line-width-l") })
        {
            string json = JsonSerializer.Serialize(new
            {
                text = "A",
                element = "p",
                line = "bottom",
                lineWidth = width,
                eyebrowAlign = "end",
            });
            HeadingValue v = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
            Assert.Equal("p", v.Element);
            Assert.Equal(0, v.Level);
            Assert.Equal("bottom", v.EffectiveLine);
            Assert.Contains(expected, v.LineWidthClass, StringComparison.Ordinal);
            Assert.Contains("align-end", v.AlignClass, StringComparison.Ordinal);
            Assert.Contains("eyebrow--end", v.EyebrowAlignClass, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void HeadingValue_LabelExpression_UsesUfmTextAccess()
    {
        // Heximal (UFM) rejects optional chaining / typeof — keep a parseable expression only.
        Assert.Equal("${heading.text ? heading.text : heading.length ? heading : 'Untitled'}", HeadingValue.LabelExpression);
        Assert.DoesNotContain("?.", HeadingValue.LabelExpression, StringComparison.Ordinal);
        Assert.DoesNotContain("typeof", HeadingValue.LabelExpression, StringComparison.Ordinal);
    }

    [Fact]
    public void HeadingMarkup_RenderIntro_ShowsEyebrowChrome_ForSharedComposition()
    {
        HeadingValue heading = new(
            "Features",
            "h2",
            Eyebrow: "Product",
            EyebrowPosition: "top",
            EyebrowAlign: "center",
            Weight: "l",
            Line: "bottom",
            LineWidth: "s");

        string html = Rendering.HeadingMarkup.RenderIntro(
            heading,
            new Rendering.HeadingMarkup.Options(LeadHtml: "Ship faster", LeadIsEncoded: false));

        Assert.Contains("umbfy-section-header", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-eyebrow", html, StringComparison.Ordinal);
        Assert.Contains("Product", html, StringComparison.Ordinal);
        Assert.Contains("Features", html, StringComparison.Ordinal);
        Assert.Contains("Ship faster", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--weight-l", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--line-bottom", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--line-width-s", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-heading--align-center", html, StringComparison.Ordinal);
        // Eyebrow before title when position is top.
        Assert.True(
            html.IndexOf("Product", StringComparison.Ordinal) < html.IndexOf("Features", StringComparison.Ordinal));
    }

    [Fact]
    public void HeadingMarkup_RenderChrome_HidesEyebrowWhenPositionNone()
    {
        HeadingValue heading = new("Title", "h1", Eyebrow: "Hidden", EyebrowPosition: "none");
        string html = Rendering.HeadingMarkup.RenderChrome(heading);
        Assert.Contains("Title", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Hidden", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-eyebrow", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_AdoptsHeadingEditorAndContentButtons_OnConstantTab()
    {
        Assert.Equal("starter-kit-component-schema-v27", ComponentSchemaAliases.SchemaInstallerVersion);

        Type installer = typeof(StarterKitComponentSchemaInstaller);
        FieldInfo headings = installer.GetField("HeadingEditorElements", BindingFlags.NonPublic | BindingFlags.Static)!;
        FieldInfo buttons = installer.GetField("ButtonContentElements", BindingFlags.NonPublic | BindingFlags.Static)!;
        FieldInfo layouts = installer.GetField("ContentTabLayouts", BindingFlags.NonPublic | BindingFlags.Static)!;

        Guid[] headingKeys = (Guid[])headings.GetValue(null)!;
        Guid[] buttonKeys = (Guid[])buttons.GetValue(null)!;
        (Guid Element, string[] ContentOrder)[] tabs = ((Guid Element, string[] ContentOrder)[])layouts.GetValue(null)!;

        Assert.Contains(ComponentSchemaAliases.HeroContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.CtaBannerContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.TeamContentKey, headingKeys);
        Assert.Contains(ComponentSchemaAliases.FeatureGridContentKey, buttonKeys);
        Assert.Contains(ComponentSchemaAliases.TextSectionContentKey, buttonKeys);

        (Guid Element, string[] ContentOrder) cta = Assert.Single(tabs, t => t.Element == ComponentSchemaAliases.CtaBannerContentKey);
        Assert.Equal(["heading", "description", "media", "mediaAlt", "buttons"], cta.ContentOrder);
        Assert.True(Array.IndexOf(cta.ContentOrder, "heading") < Array.IndexOf(cta.ContentOrder, "buttons"));
        Assert.DoesNotContain("eyebrow", cta.ContentOrder);

        (Guid Element, string[] ContentOrder) hero = Assert.Single(tabs, t => t.Element == ComponentSchemaAliases.HeroContentKey);
        // 0.80: the embedded form (Split with Form) comes last.
        Assert.Equal(["heading", "description", "supportingText", "mediaSource", "buttons", "form"], hero.ContentOrder);
        Assert.DoesNotContain("eyebrow", hero.ContentOrder);

        (Guid Element, string[] ContentOrder) feature = Assert.Single(tabs, t => t.Element == ComponentSchemaAliases.FeatureGridContentKey);
        Assert.Equal(["heading", "description", "columns", "buttons"], feature.ContentOrder);
        Assert.DoesNotContain("eyebrow", feature.ContentOrder);
    }

    [Fact]
    public void MediaSourceValue_ResolvesKinds_AndLegacyFallback()
    {
        string yt = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            kind = "youtube",
            url = "https://www.youtube.com/watch?v=dQw4w9WgXcQ",
            alt = "Demo",
        });

        MediaSourceValue fromJson = MediaSourceValue.Read(Fake.Element("hero", ("mediaSource", yt)), "mediaSource");
        Assert.Equal(MediaSourceKind.YouTube, fromJson.Kind);
        Assert.False(string.IsNullOrWhiteSpace(fromJson.EmbedUrl));
        Assert.Contains("youtube", fromJson.EmbedUrl!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("/embed/", fromJson.EmbedUrl!, StringComparison.OrdinalIgnoreCase);
        Assert.False(string.IsNullOrWhiteSpace(fromJson.ThumbnailUrl));
        Assert.Contains("ytimg.com", fromJson.ThumbnailUrl!, StringComparison.OrdinalIgnoreCase);

        MediaSourceValue withPoster = fromJson.ResolveUrls(new StubMedia());
        Assert.Equal(fromJson.ThumbnailUrl, withPoster.PosterUrl);

        string keyed = JsonSerializer.Serialize(new
        {
            schemaVersion = StarterKitSchemaVersions.PropertyEditorValue,
            kind = "image",
            mediaKey = "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
            alt = "Studio",
        });
        MediaSourceValue fromKey = MediaSourceValue.Read(Fake.Element("hero", ("mediaSource", keyed)), "mediaSource")
            .ResolveUrls(new StubMedia());
        Assert.Equal(MediaSourceKind.Image, fromKey.Kind);
        Assert.Equal("/media/stub.jpg", fromKey.Url);

        MediaSourceValue image = MediaSourceValue.FromLegacy("/media/hero.svg", "Alt", videoUrl: null);
        Assert.Equal(MediaSourceKind.Image, image.Kind);
        Assert.Equal("/media/hero.svg", image.Url);

        MediaSourceValue file = MediaSourceValue.FromLegacy(null, "Clip", "/media/clip.mp4");
        Assert.Equal(MediaSourceKind.Video, file.Kind);
        Assert.Equal("/media/clip.mp4", file.Url);

        Assert.Equal(MediaSourceKind.None, MediaSourceValue.Read(Fake.Element("hero"), "mediaSource").Kind);
    }

    private sealed class StubMedia : IUmbfyMediaResolver
    {
        public UmbfyImage? Image(IPublishedElement? element, string alias, string? altOverride = null) => null;
        public IReadOnlyList<UmbfyImage> Images(IPublishedElement? element, string alias) => [];
        public string? UrlForKey(Guid mediaKey) => mediaKey == Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee") ? "/media/stub.jpg" : null;
    }
}
