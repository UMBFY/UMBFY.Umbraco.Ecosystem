using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.78: kit fields named after retired properties (eyebrow, headingLevel, media, mediaAlt, mediaUrl, videoUrl) import
/// into the current Heading and Media Source instead of being skipped on a fresh install.
/// </summary>
public sealed class Sk078KitLegacyFieldsTests
{
    private static readonly Guid HeroKey = Guid.NewGuid();
    private static readonly Guid TextImageKey = Guid.NewGuid();
    private static readonly Guid HeroImage = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly BlueprintProperty Grid = new(
        "blocks",
        BlueprintValueConverter.BlockGrid,
        [HeroKey, TextImageKey],
        new Dictionary<Guid, BlueprintGridBlock>
        {
            [HeroKey] = new(HeroKey, null, new Dictionary<string, Guid>()),
            [TextImageKey] = new(TextImageKey, null, new Dictionary<string, Guid>()),
        });

    private static (JsonObject Block, BlueprintReferences Refs) Import(string blockJson)
    {
        BlueprintReferences refs = new("Acme", new DateTime(2026, 10, 1));
        refs.Media["hero"] = HeroImage;
        JsonObject grid = new BlueprintValueConverter(new Schema(), refs).BuildGrid(Grid, new JsonArray(JsonNode.Parse(blockJson)));
        return ((JsonObject)grid["contentData"]![0]!, refs);
    }

    private static JsonNode? Value(JsonObject block, string alias) =>
        ((JsonArray)block["values"]!).OfType<JsonObject>().FirstOrDefault(v => (string?)v["alias"] == alias)?["value"];

    [Fact]
    public void Eyebrow_MovesIntoAPlainTextHeading_WithTheLegacyLevel()
    {
        (JsonObject hero, BlueprintReferences refs) = Import("""
            { "type": "hero", "heading": "Welcome to {{siteName}}", "eyebrow": "New for {{siteName}}", "headingLevel": "2" }
            """);

        Assert.Empty(refs.Warnings);
        JsonObject heading = (JsonObject)Value(hero, "heading")!;
        Assert.Equal("Welcome to Acme", (string?)heading["text"]);
        Assert.Equal("New for Acme", (string?)heading["eyebrow"]);
        Assert.Equal("h2", (string?)heading["element"]);
        Assert.Null(Value(hero, "eyebrow"));
    }

    [Fact]
    public void HeadingObject_KeepsItsOwnEyebrow()
    {
        (JsonObject hero, _) = Import("""
            { "type": "hero", "heading": { "text": "Hi", "eyebrow": "Own" }, "eyebrow": "Legacy" }
            """);

        Assert.Equal("Own", (string?)Value(hero, "heading")!["eyebrow"]);
    }

    [Fact]
    public void Media_BecomesTheMediaSource_WithItsAlt()
    {
        (JsonObject hero, BlueprintReferences refs) = Import("""
            { "type": "hero", "heading": "Hi", "media": "$media:hero", "mediaAlt": "The dashboard" }
            """);

        Assert.Empty(refs.Warnings);
        JsonObject source = (JsonObject)Value(hero, "mediaSource")!;
        Assert.Equal("image", (string?)source["kind"]);
        Assert.Equal(HeroImage.ToString(), (string?)source["mediaKey"]);
        Assert.Equal("The dashboard", (string?)source["alt"]);
        Assert.Null(Value(hero, "media"));
        Assert.Null(Value(hero, "mediaAlt"));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=aqz-KE-bpKQ", "youtube")]
    [InlineData("https://vimeo.com/76979871", "vimeo")]
    [InlineData("/media/loop.mp4", "video")]
    public void VideoUrl_BecomesAVideoSource_WithThePosterImage(string url, string kind)
    {
        (JsonObject hero, _) = Import($$"""
            { "type": "hero", "heading": "Hi", "videoUrl": "{{url}}", "media": "$media:hero" }
            """);

        JsonObject source = (JsonObject)Value(hero, "mediaSource")!;
        Assert.Equal(kind, (string?)source["kind"]);
        Assert.Equal(url, (string?)source["url"]);
        Assert.Equal(HeroImage.ToString(), (string?)source["posterKey"]);
    }

    [Fact]
    public void ASectionThatStillHasTheFields_KeepsThem()
    {
        (JsonObject block, BlueprintReferences refs) = Import("""
            { "type": "textImage", "heading": "Hi", "eyebrow": "Still here", "media": "$media:hero", "mediaAlt": "Photo" }
            """);

        Assert.Empty(refs.Warnings);
        Assert.Equal("Still here", (string?)Value(block, "eyebrow"));
        Assert.Equal("Hi", (string?)Value(block, "heading"));
        Assert.Equal(HeroImage.ToString(), (string?)Value(block, "media")![0]!["mediaKey"]);
        Assert.Equal("Photo", (string?)Value(block, "mediaAlt"));
    }

    [Fact]
    public void UnknownMedia_IsReported_AndNoSourceIsWritten()
    {
        (JsonObject hero, BlueprintReferences refs) = Import("""
            { "type": "hero", "heading": "Hi", "media": "$media:missing" }
            """);

        Assert.Contains("Unknown media '$media:missing'.", refs.Warnings);
        Assert.Null(Value(hero, "mediaSource"));
    }

    private sealed class Schema : IBlueprintSchema
    {
        private readonly BlueprintContentType[] _types =
        [
            // Current Hero: the Heading editor owns the eyebrow and Media Source replaced the old media fields.
            new(HeroKey, "umbfyHero", Props(P("heading", BlueprintValueConverter.PlainJson), P("mediaSource", BlueprintValueConverter.PlainJson))),
            // A section that still has its own eyebrow and media fields.
            new(TextImageKey, "umbfyContentMedia", Props(
                P("heading", "Umbraco.TextBox"), P("eyebrow", "Umbraco.TextBox"), P("media", BlueprintValueConverter.MediaPicker), P("mediaAlt", "Umbraco.TextBox"))),
        ];

        public BlueprintContentType? Get(string alias) => _types.FirstOrDefault(t => t.Alias == alias);

        public BlueprintContentType? Get(Guid key) => _types.FirstOrDefault(t => t.Key == key);

        private static BlueprintProperty P(string alias, string editor) => new(alias, editor, [], new Dictionary<Guid, BlueprintGridBlock>());

        private static IReadOnlyDictionary<string, BlueprintProperty> Props(params BlueprintProperty[] props) =>
            props.ToDictionary(p => p.Alias, StringComparer.Ordinal);
    }
}
