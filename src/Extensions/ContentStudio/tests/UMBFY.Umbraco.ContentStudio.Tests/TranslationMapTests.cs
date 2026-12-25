using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Translation;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class TranslationMapTests
{
    private const string English = "en-US";
    private const string Danish = "da-DK";
    private static readonly string Hero = Guid.NewGuid().ToString();
    private static readonly ComponentIntelligenceEntry HeroType = Element(
        Property("headline", PropertyEditorKind.ShortText), Property("photo", PropertyEditorKind.MediaPicker), Property("cssClass", PropertyEditorKind.ShortText));
    private static readonly ComponentPropertyIntelligence Grid = Property("sections", PropertyEditorKind.BlockGrid);
    private static readonly ComponentPropertyIntelligence Title = Property("title", PropertyEditorKind.ShortText);

    [Fact]
    public void OnlyReadableText_IsOffered_AndTheRestIsReported()
    {
        TranslationMap map = Map(new StoredProperty(Grid, true, Blocks(English), null));
        Assert.Equal("Hello there", Assert.Single(map.Texts).Source);
        TranslationSkipped picture = Assert.Single(map.Skipped);
        Assert.Equal(("photo", TranslationSkipReasons.Copied), (picture.Name, picture.Reason));
        Assert.Empty(map.Writes);
    }

    [Theory]
    [InlineData(English)]
    [InlineData(null)]
    public void OwnBlocks_AreCopied_AndBelongToTheNewLanguage(string? storedCulture)
    {
        var property = new StoredProperty(Grid, true, Blocks(storedCulture), null);
        JsonNode written = Written(Map(property, Accept(property, "Hej med dig")));

        Assert.Equal("Hej med dig", (string?)Value(written, "headline", Danish));
        Assert.Equal("media-reference", (string?)Value(written, "photo", Danish));
        Assert.All(written["contentData"]![0]!["values"]!.AsArray(), v => Assert.Equal(Danish, (string?)v!["culture"]));
        Assert.Equal(Danish, (string?)Assert.Single(written["expose"]!.AsArray())!["culture"]);
        Assert.Equal(JsonNode.Parse(Blocks(English))!["layout"]!.ToJsonString(), written["layout"]!.ToJsonString());
    }

    [Fact]
    public void SharedBlocks_GetTheNewLanguageNextToTheOriginal()
    {
        string stored = Blocks(English);
        var property = new StoredProperty(Grid, false, stored, stored);
        StoredWrite write = Assert.Single(Map(property, Accept(property, "Hej med dig")).Writes);

        Assert.True(write.Shared);
        JsonNode written = JsonNode.Parse((string)write.Value!)!;
        Assert.Equal("Hello there", (string?)Value(written, "headline", English));
        Assert.Equal("Hej med dig", (string?)Value(written, "headline", Danish));
        Assert.Equal([English, Danish], written["expose"]!.AsArray().Select(e => (string?)e!["culture"]));
    }

    [Fact]
    public void SharedBlocks_WithoutAnAcceptedText_StayHiddenInTheNewLanguage()
    {
        string stored = Blocks(English);
        IReadOnlyList<StoredWrite> writes = Map(new StoredProperty(Grid, false, stored, stored)).Writes;
        Assert.All(writes, w => Assert.Single(JsonNode.Parse((string)w.Value!)!["expose"]!.AsArray()));
    }

    [Fact]
    public void ATargetLanguageWithItsOwnBlocks_IsLeftAlone_UnlessReplacingIsAskedFor()
    {
        string own = Blocks(Danish, Guid.NewGuid().ToString());
        var property = new StoredProperty(Grid, true, Blocks(English), own);
        TranslationMap map = Map(property);
        Assert.Empty(map.Texts);
        Assert.Empty(map.Writes);
        Assert.Contains(map.Skipped, s => s.Reason == TranslationSkipReasons.OwnBlocks);
        Assert.Single(TranslationMap.Create(Catalogue(), [property], English, Danish, replace: true).Texts);
    }

    [Fact]
    public void ACopiedBlock_LooksLikeTheOriginal_WhateverTheOtherLanguageHadBefore()
    {
        ComponentIntelligenceEntry look = Element(Property("frame", PropertyEditorKind.ShortText));
        ComponentIntelligenceEntry card = Element(
            Property("headline", PropertyEditorKind.ShortText), Property("lead", PropertyEditorKind.LongText), Property("columns", PropertyEditorKind.Dropdown),
            Property("look", PropertyEditorKind.ShortText), Property("photo", PropertyEditorKind.MediaPicker), Property("picker", PropertyEditorKind.Unknown),
            Property("custom", PropertyEditorKind.Unknown));
        string block = Guid.NewGuid().ToString(), settings = Guid.NewGuid().ToString();
        string Stored(string words, string lead, string frame, string columns, string code, string photo, string custom) => $$"""
            {"layout":{"Umbraco.BlockGrid":[{"contentKey":"{{block}}","settingsKey":"{{settings}}","columnSpan":12}]},
             "contentData":[{"contentTypeKey":"{{card.Key}}","key":"{{block}}","values":[
               {"alias":"headline","culture":null,"segment":null,"value":"{{words}}"},
               {"alias":"lead","culture":null,"segment":null,"value":"{{lead}}"},
               {"alias":"columns","culture":null,"segment":null,"value":"{{columns}}"},
               {"alias":"look","culture":null,"segment":null,"value":"{{code}}"},
               {"alias":"photo","culture":null,"segment":null,"value":"{{photo}}"},
               {"alias":"picker","culture":null,"segment":null,"value":"{{code}}"},
               {"alias":"custom","culture":null,"segment":null,"value":"{{custom}}"}]}],
             "settingsData":[{"contentTypeKey":"{{look.Key}}","key":"{{settings}}","values":[
               {"alias":"frame","culture":null,"segment":null,"value":"{{frame}}"}]}],
             "expose":[{"contentKey":"{{block}}","culture":null,"segment":null}]}
            """;
        ComponentIntelligenceCatalogue catalogue = Catalogue(look, card);
        string english = Stored("Hello there", "Read this too", "Wide and dark", "3", "split-left", "english-photo", "Own words");
        var property = new StoredProperty(Grid, true, english, Stored("Hej", "", "Narrow", "1", "stacked-top", "dansk-foto", "Egne ord"));

        TranslationMap found = Create([]);
        Assert.Equal(["Hello there", "Read this too"], found.Texts.Select(t => t.Source));
        JsonNode written = Written(Create(new() { [found.Texts[0].Id] = "Hej med dig" }));
        JsonNode original = JsonNode.Parse(english)!;
        Assert.Equal("Wide and dark", (string?)Assert.Single(written["settingsData"]![0]!["values"]!.AsArray())!["value"]);
        Assert.True(JsonNode.DeepEquals(original["layout"], written["layout"]));

        // The words and the picture are the language's own. A text that is not translated yet shows the original one.
        Assert.Equal(
            ["Hej med dig", "Read this too", "3", "split-left", "dansk-foto", "split-left", "Egne ord"],
            written["contentData"]![0]!["values"]!.AsArray().Select(v => (string?)v!["value"]));

        TranslationMap Create(Dictionary<string, string> accepted) =>
            TranslationMap.Create(catalogue, [property], English, Danish, replace: false, translations: accepted);
    }

    [Theory]
    [InlineData("look", "split-left", false)]
    [InlineData("imageRatio", "wide", false)]
    [InlineData("closesOn", "2026-12-31T10:00:00", false)]
    [InlineData("buttonLabel", "e-mail", true)]
    [InlineData("title", "Welcome", true)]
    public void AChoiceTypedAsText_IsNotTranslated(string alias, string value, bool offered) =>
        Assert.Equal(offered, Map(new StoredProperty(Property(alias, PropertyEditorKind.ShortText), true, value, null)).Texts.Count == 1);

    [Fact]
    public void ExistingTranslation_IsKept_WhenItIsNotAccepted()
    {
        TranslationMap map = Map(new StoredProperty(Title, true, "Our services", "Vores ydelser"));
        Assert.Equal("Vores ydelser", Assert.Single(map.Texts).Existing);
        Assert.Empty(map.Writes);
    }

    [Theory]
    [InlineData("https://example.com/a")]
    [InlineData("info@example.com")]
    [InlineData("/contact")]
    [InlineData("12 345")]
    public void AddressesAndNumbers_AreCopied(string value)
    {
        TranslationMap map = Map(new StoredProperty(Title, true, value, null));
        Assert.Empty(map.Texts);
        Assert.Equal(value, Assert.Single(map.Writes).Value);
    }

    [Fact]
    public void SharedText_IsReported_AndNeverWritten()
    {
        TranslationMap map = Map(new StoredProperty(Title, false, "Our services", "Our services"));
        Assert.Empty(map.Texts);
        Assert.Empty(map.Writes);
        Assert.Equal(TranslationSkipReasons.Shared, Assert.Single(map.Skipped).Reason);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("{\"contentData\":5}")]
    [InlineData("[]")]
    public void UnknownBlockFormat_IsNeverRewritten(string stored)
    {
        TranslationMap map = Map(new StoredProperty(Grid, true, stored, null));
        Assert.Empty(map.Writes);
        Assert.Equal(TranslationSkipReasons.Unreadable, Assert.Single(map.Skipped).Reason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BetterText_ReplacesOnlyTheTextOfItsOwnLanguage(bool varies)
    {
        JsonNode both = JsonNode.Parse(Blocks(English))!;
        both["contentData"]![0]!["values"]!.AsArray().Add(JsonNode.Parse(
            """{"alias":"headline","culture":"da-DK","segment":null,"value":"Hej"}"""));
        string stored = both.ToJsonString();
        var property = new StoredProperty(Grid, varies, stored, stored);

        TranslationText found = Assert.Single(Improve(property).Texts);
        Assert.Equal(("Hello there", string.Empty, false), (found.Source, found.Existing, found.Shared));
        Assert.Empty(Improve(property).Writes);

        TranslationMap map = Improve(property, new() { [found.Id] = "Welcome" });
        Assert.Equal(!varies, Assert.Single(map.Writes).Shared);
        both["contentData"]![0]!["values"]![0]!["value"] = "Welcome";
        Assert.True(JsonNode.DeepEquals(both, Written(map)));
    }

    [Fact]
    public void BetterText_ForEveryLanguage_IsMarked_AndAltTextAndPatternsAreLeftAlone()
    {
        Assert.True(Assert.Single(Improve(new StoredProperty(Title, false, "Our services", "Our services")).Texts).Shared);
        Assert.True(Assert.Single(Improve(new StoredProperty(Grid, false, Blocks(null), Blocks(null))).Texts).Shared);
        Assert.Empty(Improve(new StoredProperty(Property("photoAlt", PropertyEditorKind.ShortText), true, "A red bike", null)).Texts);
        Assert.Empty(Improve(new StoredProperty(Property("slogan", PropertyEditorKind.ShortText, pattern: "^[A-Z ]+$"), true, "OUR SERVICES", null)).Texts);

        // A page without languages has one text and no marker.
        TranslationText plain = Assert.Single(TranslationMap.Create(
            Catalogue(), [new StoredProperty(Grid, false, Blocks(null), Blocks(null))], string.Empty, string.Empty, replace: true).Texts);
        Assert.False(plain.Shared);
    }

    [Fact]
    public void LinkWords_AreTranslated_AndTheAddressStays()
    {
        const string stored = """[{"name":"Read our prices","url":"/prices","udi":null},{"name":"https://a.example","url":"https://a.example"}]""";
        var property = new StoredProperty(Property("links", PropertyEditorKind.MultiUrlPicker), true, stored, null);
        Assert.Equal("links#0", Assert.Single(Map(property).Texts).Id);
        JsonNode written = Written(Map(property, Accept(property, "Se priser")));
        Assert.Equal(("Se priser", "/prices"), ((string?)written[0]!["name"], (string?)written[0]!["url"]));
        Assert.Equal("https://a.example", (string?)written[1]!["name"]);

        // A language that already has links keeps where they lead.
        var translated = property with { Target = """[{"name":"Priser","url":"/priser"},{"name":"B","url":"/b"}]""" };
        Assert.Empty(Map(translated).Writes);
        Assert.Equal("Priser", Map(translated).Texts[0].Existing);
        Assert.Equal("/priser", (string?)Written(Map(translated, Accept(translated, "Se priser")))[0]!["url"]);
    }

    [Fact]
    public void Lists_KeepOneTextPerLine()
    {
        ComponentPropertyIntelligence list = Property("benefits", PropertyEditorKind.Unsupported, "Umbraco.MultipleTextstring");
        var property = new StoredProperty(list, true, "Fast\nCheap\n24", null);
        TranslationText text = Assert.Single(Map(property).Texts);
        Assert.Equal(TranslationText.LinesKind, text.Kind);
        Assert.Equal(["Fast", "Cheap"], TranslationPrompt.Template(text).Parts.Where(p => p.HasWords).Select(p => p.Text));
        Assert.Equal("Hurtig\nBillig", Assert.Single(Map(property, Accept(property, "Hurtig\nBillig")).Writes).Value);
    }

    [Fact]
    public void ASingleBlock_IsReadLikeAnyOtherBlock()
    {
        ComponentPropertyIntelligence single = Property("hero", PropertyEditorKind.Unsupported, "Umbraco.SingleBlock");
        var property = new StoredProperty(single, true, Blocks(English), null);
        Assert.Equal("Hello there", Assert.Single(Map(property).Texts).Source);
        Assert.Equal("Hej", (string?)Value(Written(Map(property, Accept(property, "Hej"))), "headline", Danish));
    }

    [Fact]
    public void VeryLongPage_StaysWithinTheNumberOfItemsAProposalMayHave()
    {
        TranslationText[] texts =
        [
            .. Enumerable.Range(0, 200).Select(i => new TranslationText
            {
                Id = $"{i}", GroupId = $"{i}", GroupName = "b", Name = "n", Kind = PropertyEditorKind.ShortText, Source = "a", Translation = "b",
            }),
        ];
        var items = TranslationJobExecutor.Items(English, texts);
        Assert.InRange(items.Count, 1, 64);
        Assert.Equal(texts.Select(t => t.Id), TranslationSource.ReadGroups(items).SelectMany(g => g.Texts).Select(t => t.Id));
    }

    [Fact]
    public void AFieldIsLeftAlone_AsThePersonDecided()
    {
        StoredProperty Of(string? use) => new(Title with { Use = use, HelpText = "At most six words" }, true, "Our services", null);
        Assert.Equal("At most six words", Assert.Single(Map(Of(null)).Texts).Help);

        // "You fill it": not improved, but part of a translation. "Never change it": copied as it is.
        Assert.Single(Map(Of(BlockFieldFiller.You)).Texts);
        Assert.Empty(Improve(Of(BlockFieldFiller.You)).Texts);
        Assert.Empty(Improve(Of(BlockFieldFiller.Never)).Texts);
        TranslationMap never = Map(Of(BlockFieldFiller.Never));
        Assert.Empty(never.Texts);
        Assert.Empty(never.Skipped);
        ComponentPropertyIntelligence code = Property("cssClass", PropertyEditorKind.ShortText);
        Assert.Empty(Map(new StoredProperty(code, true, "Our services", null)).Texts);
        Assert.Single(Map(new StoredProperty(code with { Use = BlockFieldFiller.Ai }, true, "Our services", null)).Texts);
    }

    private static TranslationMap Map(StoredProperty property, IReadOnlyDictionary<string, string>? accepted = null) =>
        TranslationMap.Create(Catalogue(), [property], English, Danish, replace: false, translations: accepted);

    private static TranslationMap Improve(StoredProperty property, Dictionary<string, string>? accepted = null) =>
        TranslationMap.Create(Catalogue(), [property], English, English, replace: true, translations: accepted);

    private static Dictionary<string, string> Accept(StoredProperty property, string text) =>
        Map(property).Texts.ToDictionary(t => t.Id, _ => text);

    private static JsonNode Written(TranslationMap map) => JsonNode.Parse((string)Assert.Single(map.Writes).Value!)!;

    private static JsonNode? Value(JsonNode blocks, string alias, string culture) => blocks["contentData"]![0]!["values"]!.AsArray()
        .Single(v => (string?)v!["alias"] == alias && (string?)v["culture"] == culture)!["value"];

    private static string Blocks(string? culture, string? key = null)
    {
        key ??= Hero;
        return JsonSerializer.Serialize(new
        {
            layout = new Dictionary<string, object> { ["Umbraco.BlockGrid"] = new[] { new { contentKey = key, columnSpan = 6 } } },
            contentData = new[]
            {
                new
                {
                    contentTypeKey = HeroType.Key,
                    key,
                    values = new[] { Entry("headline", "Hello there"), Entry("photo", "media-reference"), Entry("cssClass", "wide row") },
                },
            },
            settingsData = Array.Empty<object>(),
            expose = new[] { new { contentKey = key, culture, segment = (string?)null } },
        });

        object Entry(string alias, string value) => new { alias, culture, segment = (string?)null, value };
    }

    private static ComponentPropertyIntelligence Property(string alias, string kind, string? editor = null, string? pattern = null) => new()
    {
        Key = Guid.NewGuid(), Alias = alias, Name = alias, DataTypeKey = Guid.NewGuid(), PropertyEditorAlias = editor ?? kind, Kind = kind, ValidationRegExp = pattern,
        Supported = true, Mandatory = false, GenerationClass = "test", Variations = "Culture",
    };

    private static ComponentIntelligenceEntry Element(params ComponentPropertyIntelligence[] properties) => new()
    {
        Key = Guid.NewGuid(),
        Alias = "hero",
        Name = "Hero",
        IsElement = true,
        Variations = "Culture",
        Properties = properties,
        Purpose = new ComponentPurposeSuggestion { PurposeId = "p", DisplayName = "p", Explanation = "p", Confidence = 0, MatchStrength = "none" },
        GenerationReadiness = GenerationReadiness.Ready,
        Readiness = new ComponentGenerationReadiness
        {
            Overall = GenerationReadiness.Ready,
            TextGeneration = GenerationReadiness.Ready,
            MandatoryProperties = GenerationReadiness.Ready,
            Settings = GenerationReadiness.NotApplicable,
            References = GenerationReadiness.NotApplicable,
            NestedComposition = GenerationReadiness.NotApplicable,
            ValidationConstraints = GenerationReadiness.Ready,
            PlacementCompatibility = GenerationReadiness.Ready,
        },
    };

    private static ComponentIntelligenceCatalogue Catalogue(params ComponentIntelligenceEntry[] more) => new()
    {
        SchemaFingerprint = "f",
        GeneratedUtc = DateTimeOffset.UtcNow,
        ElementTypes = [HeroType, .. more],
        BlockEditors = [],
        Coverage = new ComponentIntelligenceCoverage
        {
            DocumentTypeCount = 0, ElementTypeCount = 0, BlockEditorCount = 0, ReadyCount = 0, PartialCount = 0, NotReadyCount = 0,
        },
    };
}
