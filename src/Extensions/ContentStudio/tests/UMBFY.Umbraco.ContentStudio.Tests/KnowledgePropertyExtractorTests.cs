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
        Func<Guid, string, PropertyCapability?>? resolve = null) =>
        new()
        {
            ContentKey = Guid.Parse("99999999-9999-9999-9999-999999999999"),
            ContentTypeKey = Guid.Parse("88888888-8888-8888-8888-888888888888"),
            PropertyAlias = "prop",
            EditorKind = kind,
            RawValue = raw,
            Culture = "en-US",
            SourceRevision = "1",
            SemanticRole = role,
            MaxTextLength = maxLength,
            MaxBlockNestingDepth = 6,
            MaxBlockItemsPerProperty = 100,
            ResolveElementProperty = resolve ?? ((_, _) => null),
        };

    private static PropertyCapability Cap(string alias, string kind) =>
        new()
        {
            Alias = alias,
            Name = alias,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = "Umbraco.TextBox",
            Kind = kind,
            Supported = true,
        };
}
