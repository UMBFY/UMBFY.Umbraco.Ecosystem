using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.78: the legacy section eyebrow moves into the heading, so the "Eyebrow (legacy)" field can go.</summary>
public sealed class Sk078LegacyEyebrowTests
{
    private static readonly string Hero = ComponentSchemaAliases.HeroContentKey.ToString();
    private static readonly string Features = ComponentSchemaAliases.FeatureGridContentKey.ToString();

    private static string Block(string key, params (string Alias, JsonNode? Value, string? Culture)[] values) =>
        new JsonObject
        {
            ["layout"] = new JsonObject(),
            ["contentData"] = new JsonArray(new JsonObject
            {
                ["contentTypeKey"] = key,
                ["key"] = "b0000000-0000-4000-8000-000000000001",
                ["values"] = new JsonArray(values.Select(v => (JsonNode)new JsonObject
                {
                    ["alias"] = v.Alias,
                    ["culture"] = v.Culture,
                    ["segment"] = null,
                    ["value"] = v.Value,
                }).ToArray()),
            }),
            ["settingsData"] = new JsonArray(),
        }.ToJsonString();

    private static JsonArray Values(string json) => (JsonArray)JsonNode.Parse(json)!["contentData"]![0]!["values"]!;

    private static JsonNode? Value(JsonArray values, string alias, string? culture = null) =>
        values.OfType<JsonObject>().FirstOrDefault(e => (string?)e["alias"] == alias && (string?)e["culture"] == culture)?["value"];

    [Fact]
    public void HeadingObject_WithoutEyebrow_TakesTheLegacyOne()
    {
        string json = Block(Features, ("heading", new JsonObject { ["text"] = "Why us", ["element"] = "h3" }, null), ("eyebrow", "Benefits", null));

        JsonArray values = Values(LegacyEyebrow.MoveIntoHeadings(json)!);

        JsonObject heading = (JsonObject)Value(values, "heading")!;
        Assert.Equal("Why us", (string?)heading["text"]);
        Assert.Equal("h3", (string?)heading["element"]);
        Assert.Equal("Benefits", (string?)heading["eyebrow"]);
        Assert.Null(Value(values, "eyebrow"));
    }

    [Fact]
    public void HeadingEyebrow_Wins_AsTheRendererShowedIt()
    {
        string json = Block(Features, ("heading", new JsonObject { ["text"] = "Why us", ["eyebrow"] = "Shown" }, null), ("eyebrow", "Hidden", null));

        JsonArray values = Values(LegacyEyebrow.MoveIntoHeadings(json)!);

        Assert.Equal("Shown", (string?)Value(values, "heading")!["eyebrow"]);
        Assert.DoesNotContain(values.OfType<JsonObject>(), e => (string?)e["alias"] == "eyebrow");
    }

    [Theory]
    [InlineData("2", "h2")]
    [InlineData("h3", "h3")]
    [InlineData("p", "p")]
    [InlineData(null, null)]
    [InlineData("7", null)]
    public void PlainTextHeading_BecomesTheEditorValue_KeepingTheLegacyLevel(string? level, string? element)
    {
        List<(string, JsonNode?, string?)> values = [("heading", "  Build faster  ", null), ("eyebrow", "New", null)];
        if (level is not null)
        {
            values.Add(("headingLevel", level, null));
        }

        JsonObject heading = (JsonObject)Value(Values(LegacyEyebrow.MoveIntoHeadings(Block(Hero, values.ToArray()))!), "heading")!;

        Assert.Equal("Build faster", (string?)heading["text"]);
        Assert.Equal("New", (string?)heading["eyebrow"]);
        Assert.Equal(element, (string?)heading["element"]);
    }

    [Fact]
    public void HeadingStoredAsJsonText_StaysJsonText()
    {
        string json = Block(Hero, ("heading", "{\"text\":\"Hi\",\"element\":\"h1\"}", null), ("eyebrow", "Hello", null));

        JsonNode heading = Value(Values(LegacyEyebrow.MoveIntoHeadings(json)!), "heading")!;

        JsonObject parsed = (JsonObject)JsonNode.Parse(heading.GetValue<string>())!;
        Assert.Equal("Hi", (string?)parsed["text"]);
        Assert.Equal("Hello", (string?)parsed["eyebrow"]);
    }

    [Fact]
    public void MissingHeading_IsCreatedWithTheEyebrow()
    {
        JsonObject heading = (JsonObject)Value(Values(LegacyEyebrow.MoveIntoHeadings(Block(Features, ("eyebrow", "Only eyebrow", null)))!), "heading")!;

        Assert.Equal(string.Empty, (string?)heading["text"]);
        Assert.Equal("Only eyebrow", (string?)heading["eyebrow"]);
    }

    [Fact]
    public void EachLanguage_MovesIntoItsOwnHeading()
    {
        string json = Block(Features,
            ("heading", new JsonObject { ["text"] = "Hello" }, "en-US"),
            ("heading", new JsonObject { ["text"] = "Hallo" }, "da-DK"),
            ("eyebrow", "News", "en-US"),
            ("eyebrow", "Nyheder", "da-DK"));

        JsonArray values = Values(LegacyEyebrow.MoveIntoHeadings(json)!);

        Assert.Equal("News", (string?)Value(values, "heading", "en-US")!["eyebrow"]);
        Assert.Equal("Nyheder", (string?)Value(values, "heading", "da-DK")!["eyebrow"]);
    }

    [Fact]
    public void LegacyBlockFormat_AndNestedJsonText_AreMoved()
    {
        string inner = new JsonObject
        {
            ["contentData"] = new JsonArray(new JsonObject
            {
                ["contentTypeKey"] = Hero,
                ["udi"] = "umb://element/b0000000000040008000000000000001",
                ["heading"] = "Old hero",
                ["headingLevel"] = "2",
                ["eyebrow"] = "Legacy",
            }),
        }.ToJsonString();
        string json = new JsonObject { ["items"] = inner }.ToJsonString();

        Assert.True(LegacyEyebrow.Holds(json));
        string moved = LegacyEyebrow.MoveIntoHeadings(json)!;

        JsonObject block = (JsonObject)JsonNode.Parse(JsonNode.Parse(moved)!["items"]!.GetValue<string>())!["contentData"]![0]!;
        Assert.Null(block["eyebrow"]);
        Assert.Equal("Legacy", (string?)block["heading"]!["eyebrow"]);
        Assert.Equal("h2", (string?)block["heading"]!["element"]);
        Assert.False(LegacyEyebrow.Holds(moved));
    }

    [Fact]
    public void OtherBlocks_EmptyEyebrows_AndMovedValues_AreLeftAlone()
    {
        // Card items keep their own eyebrow field.
        string card = Block(ComponentSchemaAliases.CardItemKey.ToString(), ("eyebrow", "Tag", null));
        string empty = Block(Hero, ("heading", new JsonObject { ["text"] = "Hi" }, null), ("eyebrow", "  ", null));

        Assert.Null(LegacyEyebrow.MoveIntoHeadings(card));
        Assert.Null(LegacyEyebrow.MoveIntoHeadings(empty));
        Assert.False(LegacyEyebrow.Holds(empty));
        Assert.Null(LegacyEyebrow.MoveIntoHeadings("not json " + Hero + " eyebrow"));
        Assert.Null(LegacyEyebrow.MoveIntoHeadings(null));

        string once = LegacyEyebrow.MoveIntoHeadings(Block(Hero, ("eyebrow", "Once", null)))!;
        Assert.Null(LegacyEyebrow.MoveIntoHeadings(once));
    }
}
