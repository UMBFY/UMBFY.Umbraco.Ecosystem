using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Knowledge;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class KnowledgePropertyExtractorTests
{
    [Fact]
    public void ShortText_ExtractsPlainValue()
    {
        var extractor = new ShortTextKnowledgePropertyExtractor();
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.ShortText,
            "Hello world",
            SemanticRole.PageHeading));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal("Hello world", fragment.Text);
        Assert.Equal(KnowledgeItemExtractionStatus.Extracted, fragment.Status);
        Assert.Equal(SemanticRole.PageHeading, fragment.SemanticRole);
    }

    [Fact]
    public void LongText_TruncatesAtMaxLength()
    {
        var extractor = new LongTextKnowledgePropertyExtractor();
        string longText = new string('a', 50);
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.LongText,
            longText,
            maxLength: 20));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal(20, fragment.Text.Length);
        Assert.Equal(KnowledgeItemExtractionStatus.Truncated, fragment.Status);
    }

    [Fact]
    public void RichText_StoresPlainText_NotHtml()
    {
        var extractor = new RichTextKnowledgePropertyExtractor();
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.RichText,
            "<p>Hello <strong>world</strong></p>"));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal("Hello world", fragment.Text);
        Assert.DoesNotContain('<', fragment.Text);
        Assert.Equal(KnowledgeItemExtractionStatus.Extracted, fragment.Status);
    }

    [Fact]
    public void RichText_RejectsDangerousMarkup()
    {
        var extractor = new RichTextKnowledgePropertyExtractor();
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.RichText,
            "<p>Hi</p><script>alert(1)</script>"));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal(KnowledgeItemExtractionStatus.SkippedUnsupported, fragment.Status);
        Assert.Equal(string.Empty, fragment.Text);
    }

    [Fact]
    public void MultiUrlPicker_FormatsNameAndUrl()
    {
        var extractor = new MultiUrlPickerKnowledgePropertyExtractor();
        string json = """[{"name":"Home","url":"/"},{"name":"Docs","url":"https://example.com/docs"}]""";
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.MultiUrlPicker,
            json));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Contains("Home (/)", fragment.Text);
        Assert.Contains("Docs (https://example.com/docs)", fragment.Text);
    }

    [Fact]
    public void BlockGrid_ExtractsNestedContentData_WithElementKey()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid elementKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        Guid elementTypeKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string json = $$"""
            {
              "layout": { "Umbraco.BlockGrid": [] },
              "contentData": [
                {
                  "udi": "umb://element/{{elementKey:D}}",
                  "contentTypeKey": "{{elementTypeKey:D}}",
                  "headline": "Block heading",
                  "bodyText": "<p>Safe body</p>"
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockGrid,
            json,
            resolve: (typeKey, alias) =>
            {
                if (typeKey != elementTypeKey)
                    return null;
                return alias switch
                {
                    "headline" => Cap("headline", PropertyEditorKind.ShortText),
                    "bodyText" => Cap("bodyText", PropertyEditorKind.RichText),
                    _ => null,
                };
            });

        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(ctx);
        Assert.Contains(result, f => f.Text == "Block heading" && f.BlockElementKey == elementKey);
        Assert.Contains(result, f => f.Text == "Safe body" && f.BlockElementKey == elementKey);
    }

    [Fact]
    public void BlockGrid_ExtractsUmbraco15ValuesArray_WithMarkupRichText()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid elementKey = Guid.Parse("36cc101e-5719-4f1c-9d70-903b7828c6b7");
        Guid elementTypeKey = Guid.Parse("a1000001-0005-4000-8000-000000000001");
        string json = $$"""
            {
              "layout": { "Umbraco.BlockGrid": [] },
              "contentData": [
                {
                  "contentTypeKey": "{{elementTypeKey:D}}",
                  "key": "{{elementKey:D}}",
                  "values": [
                    {
                      "editorAlias": "Umbraco.Plain.Json",
                      "alias": "heading",
                      "value": "Knowledge seed heading [[M396:K:EXTRACTED]]"
                    },
                    {
                      "editorAlias": "Umbraco.RichText",
                      "alias": "body",
                      "value": {
                        "markup": "<p>Populated Block Grid body. [[M396:K:EXTRACTED]]</p>",
                        "blocks": { "layout": {}, "contentData": [], "settingsData": [], "expose": [] }
                      }
                    }
                  ]
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockGrid,
            json,
            resolve: (typeKey, alias) =>
            {
                if (typeKey != elementTypeKey)
                    return null;
                return alias switch
                {
                    "heading" => Cap("heading", PropertyEditorKind.ShortText),
                    "body" => Cap("body", PropertyEditorKind.RichText),
                    _ => null,
                };
            });

        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(ctx);
        Assert.Contains(
            result,
            f => f.Text.Contains("[[M396:K:EXTRACTED]]", StringComparison.Ordinal)
                && f.PropertyAlias.EndsWith("/heading", StringComparison.Ordinal)
                && f.BlockElementKey == elementKey);
        Assert.Contains(
            result,
            f => f.Text.Contains("[[M396:K:EXTRACTED]]", StringComparison.Ordinal)
                && f.PropertyAlias.EndsWith("/body", StringComparison.Ordinal)
                && f.BlockElementKey == elementKey
                && !f.Text.Contains('<', StringComparison.Ordinal));
    }

    [Fact]
    public void RichText_UnwrapsUmbracoMarkupJson()
    {
        var extractor = new RichTextKnowledgePropertyExtractor();
        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(Context(
            PropertyEditorKind.RichText,
            """{"markup":"<p>Hello <strong>markup</strong></p>","blocks":{"contentData":[]}}"""));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal("Hello markup", fragment.Text);
        Assert.Equal(KnowledgeItemExtractionStatus.Extracted, fragment.Status);
    }

    [Fact]
    public void BlockGrid_ValuesArray_SkipsUnrelatedCultureAndSegment()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid elementKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        Guid elementTypeKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string json = $$"""
            {
              "contentData": [
                {
                  "contentTypeKey": "{{elementTypeKey:D}}",
                  "key": "{{elementKey:D}}",
                  "values": [
                    { "alias": "title", "culture": null, "segment": null, "value": "Invariant title" },
                    { "alias": "title", "culture": "en-US", "segment": null, "value": "English title" },
                    { "alias": "title", "culture": "da-DK", "segment": null, "value": "Dansk titel" },
                    { "alias": "title", "culture": "en-US", "segment": "amp", "value": "AMP title" },
                    { "alias": "body", "culture": "en-US", "segment": null, "value": "<p>English body</p>" },
                    { "alias": "body", "culture": "da-DK", "segment": null, "value": "<p>Dansk body</p>" }
                  ]
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockGrid,
            json,
            culture: "en-US",
            resolve: (typeKey, alias) =>
            {
                if (typeKey != elementTypeKey)
                    return null;
                return alias switch
                {
                    "title" => Cap("title", PropertyEditorKind.ShortText, variations: "Culture"),
                    "body" => Cap("body", PropertyEditorKind.RichText, variations: "Culture"),
                    _ => null,
                };
            });

        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(ctx);
        // Culture-variant properties must not contribute both invariant and culture-coded values.
        Assert.DoesNotContain(result, f => f.Text == "Invariant title");
        Assert.Contains(result, f => f.Text == "English title");
        Assert.Contains(result, f => f.Text == "English body");
        Assert.DoesNotContain(result, f => f.Text.Contains("Dansk", StringComparison.Ordinal));
        Assert.DoesNotContain(result, f => f.Text.Contains("AMP", StringComparison.Ordinal));
    }

    [Fact]
    public void BlockGrid_ValuesArray_InvariantProperty_IgnoresCultureCodedEntries()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid elementKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        Guid elementTypeKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string json = $$"""
            {
              "contentData": [
                {
                  "contentTypeKey": "{{elementTypeKey:D}}",
                  "key": "{{elementKey:D}}",
                  "values": [
                    { "alias": "eyebrow", "culture": null, "segment": null, "value": "Shared eyebrow" },
                    { "alias": "eyebrow", "culture": "en-US", "segment": null, "value": "Should not extract" },
                    { "alias": "eyebrow", "culture": "da-DK", "segment": null, "value": "Skal ikke" }
                  ]
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockGrid,
            json,
            culture: "en-US",
            resolve: (typeKey, alias) =>
                typeKey == elementTypeKey && alias == "eyebrow"
                    ? Cap("eyebrow", PropertyEditorKind.ShortText, variations: "Nothing")
                    : null);

        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(ctx);
        Assert.Contains(result, f => f.Text == "Shared eyebrow");
        Assert.DoesNotContain(result, f => f.Text == "Should not extract");
        Assert.DoesNotContain(result, f => f.Text == "Skal ikke");
    }

    [Fact]
    public void BlockGrid_ValuesArray_SegmentRequest_IncludesOnlyMatchingSegment()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid elementTypeKey = Guid.Parse("11111111-2222-3333-4444-555555555555");
        string json = $$"""
            {
              "contentData": [
                {
                  "contentTypeKey": "{{elementTypeKey:D}}",
                  "key": "aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee",
                  "values": [
                    { "alias": "title", "culture": "en-US", "segment": null, "value": "Default segment" },
                    { "alias": "title", "culture": "en-US", "segment": "amp", "value": "AMP segment" }
                  ]
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockGrid,
            json,
            culture: "en-US",
            segment: "amp",
            resolve: (typeKey, alias) =>
                typeKey == elementTypeKey && alias == "title"
                    ? Cap("title", PropertyEditorKind.ShortText, variations: "Culture,Segment")
                    : null);

        IReadOnlyList<KnowledgeExtractedFragment> result = extractor.Extract(ctx);
        Assert.Contains(result, f => f.Text == "AMP segment");
        Assert.DoesNotContain(result, f => f.Text == "Default segment");
    }

    [Fact]
    public void BlockGrid_NestedBlocks_RespectDepthAndMalformedJson()
    {
        var extractor = new BlockKnowledgePropertyExtractor();
        Guid outerKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
        Guid innerKey = Guid.Parse("bbbbbbbb-cccc-dddd-eeee-ffffffffffff");
        Guid outerType = Guid.Parse("11111111-2222-3333-4444-555555555555");
        Guid innerType = Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa");
        string json = $$"""
            {
              "contentData": [
                {
                  "key": "{{outerKey:D}}",
                  "contentTypeKey": "{{outerType:D}}",
                  "title": "Outer",
                  "nested": {
                    "contentData": [
                      {
                        "key": "{{innerKey:D}}",
                        "contentTypeKey": "{{innerType:D}}",
                        "title": "Inner"
                      }
                    ]
                  }
                }
              ]
            }
            """;

        var ctx = Context(
            PropertyEditorKind.BlockList,
            json,
            resolve: (typeKey, alias) =>
            {
                if (typeKey == outerType && alias == "nested")
                    return Cap("nested", PropertyEditorKind.BlockList);
                if ((typeKey == outerType || typeKey == innerType) && alias == "title")
                    return Cap("title", PropertyEditorKind.ShortText);
                return null;
            });

        IReadOnlyList<KnowledgeExtractedFragment> nested = extractor.Extract(ctx);
        Assert.Contains(nested, f => f.Text == "Outer");
        Assert.Contains(nested, f => f.Text == "Inner");

        IReadOnlyList<KnowledgeExtractedFragment> malformed = extractor.Extract(
            Context(PropertyEditorKind.BlockGrid, "{not-json"));
        Assert.Contains(malformed, f => f.Status == KnowledgeItemExtractionStatus.Failed);
        Assert.All(malformed, f => Assert.Equal(string.Empty, f.Text));
    }

    [Fact]
    public void Router_SkipsUnknownEditors()
    {
        var router = new KnowledgePropertyExtractionRouter(
        [
            new ShortTextKnowledgePropertyExtractor(),
            new LongTextKnowledgePropertyExtractor(),
            new RichTextKnowledgePropertyExtractor(),
            new MultiUrlPickerKnowledgePropertyExtractor(),
            new BlockKnowledgePropertyExtractor(),
        ]);

        IReadOnlyList<KnowledgeExtractedFragment> result = router.Extract(Context(
            PropertyEditorKind.MediaPicker,
            "umb://media/…"));

        KnowledgeExtractedFragment fragment = Assert.Single(result);
        Assert.Equal(KnowledgeItemExtractionStatus.SkippedUnsupported, fragment.Status);
    }

    [Fact]
    public void Fingerprint_IsStableForOrderedInputs()
    {
        string a = KnowledgeFingerprint.ComputeItem(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "en-US",
            "12",
            "title",
            Guid.Empty,
            "Hello");
        string b = KnowledgeFingerprint.ComputeItem(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "en-US",
            "12",
            "title",
            Guid.Empty,
            "Hello");
        string c = KnowledgeFingerprint.ComputeItem(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            "en-US",
            "13",
            "title",
            Guid.Empty,
            "Hello");

        Assert.Equal(a, b);
        Assert.NotEqual(a, c);
        Assert.Equal(64, a.Length);
    }

    private static KnowledgePropertyExtractionContext Context(
        string kind,
        string? raw,
        string? role = null,
        int maxLength = 20_000,
        Func<Guid, string, PropertyCapability?>? resolve = null,
        string culture = "en-US",
        string? segment = null) =>
        new()
        {
            ContentKey = Guid.Parse("99999999-9999-9999-9999-999999999999"),
            ContentTypeKey = Guid.Parse("88888888-8888-8888-8888-888888888888"),
            PropertyAlias = "prop",
            EditorKind = kind,
            RawValue = raw,
            Culture = culture,
            Segment = segment,
            SourceRevision = "1",
            SemanticRole = role,
            MaxTextLength = maxLength,
            MaxBlockNestingDepth = 6,
            MaxBlockItemsPerProperty = 100,
            ResolveElementProperty = resolve ?? ((_, _) => null),
        };

    private static PropertyCapability Cap(string alias, string kind, string? variations = null) =>
        new()
        {
            Alias = alias,
            Name = alias,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = "Umbraco.TextBox",
            Kind = kind,
            Supported = true,
            Variations = variations,
        };
}
