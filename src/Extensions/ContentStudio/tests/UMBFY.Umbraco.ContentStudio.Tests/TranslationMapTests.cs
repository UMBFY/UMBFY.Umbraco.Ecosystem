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

    private static TranslationMap Map(StoredProperty property, IReadOnlyDictionary<string, string>? accepted = null) =>
        TranslationMap.Create(Catalogue(), [property], English, Danish, replace: false, translations: accepted);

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

    private static ComponentPropertyIntelligence Property(string alias, string kind) => new()
    {
        Key = Guid.NewGuid(), Alias = alias, Name = alias, DataTypeKey = Guid.NewGuid(), PropertyEditorAlias = kind, Kind = kind,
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

    private static ComponentIntelligenceCatalogue Catalogue() => new()
    {
        SchemaFingerprint = "f",
        GeneratedUtc = DateTimeOffset.UtcNow,
        ElementTypes = [HeroType],
        BlockEditors = [],
        Coverage = new ComponentIntelligenceCoverage
        {
            DocumentTypeCount = 0, ElementTypeCount = 0, BlockEditorCount = 0, ReadyCount = 0, PartialCount = 0, NotReadyCount = 0,
        },
    };
}
