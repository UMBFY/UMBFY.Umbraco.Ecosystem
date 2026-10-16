using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.14/15: Heading editor value shape and Content-tab adoption lists.</summary>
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
        });

        HeadingValue rich = HeadingValue.Read(Fake.Element("hero", ("heading", json)), "heading");
        Assert.Equal("Studio", rich.Eyebrow);
        Assert.Equal("bottom", rich.EyebrowPosition);
        Assert.Equal("center", rich.EyebrowAlign);
        Assert.Equal("l", rich.Weight);
        Assert.Equal("top", rich.Line);
        Assert.Contains("weight-l", rich.WeightClass, StringComparison.Ordinal);

        HeadingValue legacy = HeadingValue.Read(
            Fake.Element("hero", ("heading", "Only title"), ("eyebrow", "From field")),
            "heading",
            legacyEyebrowAlias: "eyebrow");
        Assert.Equal("From field", legacy.Eyebrow);
    }

    [Fact]
    public void Schema_AdoptsHeadingEditorAndContentButtons_OnConstantTab()
    {
        Assert.Equal("starter-kit-component-schema-v10", ComponentSchemaAliases.SchemaInstallerVersion);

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
        Assert.Equal(["heading", "description", "media", "buttons"], cta.ContentOrder);
        Assert.True(Array.IndexOf(cta.ContentOrder, "heading") < Array.IndexOf(cta.ContentOrder, "buttons"));
        Assert.DoesNotContain("eyebrow", cta.ContentOrder);

        (Guid Element, string[] ContentOrder) hero = Assert.Single(tabs, t => t.Element == ComponentSchemaAliases.HeroContentKey);
        Assert.Equal(["heading", "description", "supportingText", "mediaSource", "buttons"], hero.ContentOrder);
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
