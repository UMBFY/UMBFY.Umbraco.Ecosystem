using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class GenerationOutputValidatorTests
{
    [Fact]
    public void Validate_AcceptsStrictSchemaMatchingOutput()
    {
        GenerationPlan plan = Plan(
            Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 80),
            Item(SemanticRole.SeoDescription, PropertyEditorKind.LongText, 160));

        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.PageHeading] = "Welcome",
            [SemanticRole.SeoDescription] = "A short description.",
        });

        GenerationValidationResult result = GenerationOutputValidator.Validate(plan, json);
        Assert.True(result.Accepted);
        Assert.Equal("Welcome", result.Values![SemanticRole.PageHeading]);
    }

    [Theory]
    [InlineData("{\"pageHeading\":\"x\",\"extra\":\"no\"}")]
    [InlineData("{\"pageHeading\":1}")]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("")]
    public void Validate_RejectsMalformedOrExtraFields(string json)
    {
        GenerationPlan plan = Plan(Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 80));
        GenerationValidationResult result = GenerationOutputValidator.Validate(plan, json);
        Assert.False(result.Accepted);
        Assert.Null(result.Values);
    }

    [Fact]
    public void Validate_RejectsOverLength()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 5));
        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.PageHeading] = "too-long",
        });
        Assert.False(GenerationOutputValidator.Validate(plan, json).Accepted);
    }

    [Fact]
    public void Validate_RejectsScriptInRichText_Whole()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.MainContent, PropertyEditorKind.RichText, 5000));
        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.MainContent] = "<p>Hi</p><script>alert(1)</script>",
        });
        Assert.False(GenerationOutputValidator.Validate(plan, json).Accepted);
    }

    [Fact]
    public void Validate_NormalisesSafeRichText()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.MainContent, PropertyEditorKind.RichText, 5000));
        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.MainContent] = "<p>Hello <strong>world</strong></p><div>stripped</div>",
        });
        GenerationValidationResult result = GenerationOutputValidator.Validate(plan, json);
        Assert.True(result.Accepted);
        Assert.Contains("<p>", result.Values![SemanticRole.MainContent]);
        Assert.DoesNotContain("<div>", result.Values[SemanticRole.MainContent]);
        Assert.Contains("stripped", result.Values[SemanticRole.MainContent]);
    }

    [Fact]
    public void Validate_RejectsHtmlInShortText()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 80));
        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.PageHeading] = "<b>Title</b>",
        });
        Assert.False(GenerationOutputValidator.Validate(plan, json).Accepted);
    }

    [Fact]
    public void JsonSchema_DisallowsAdditionalProperties()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 80));
        string schema = GenerationJsonSchemaBuilder.Build(plan);
        Assert.Contains("\"additionalProperties\":false", schema, StringComparison.Ordinal);
        Assert.Contains(SemanticRole.PageHeading, schema, StringComparison.Ordinal);
    }

    private static GenerationPlan Plan(params GenerationPlanItem[] items) =>
        new()
        {
            ContentKey = Guid.NewGuid(),
            ContentTypeKey = Guid.NewGuid(),
            ContentTypeAlias = "umbfySvcHome",
            Culture = "en",
            ContentVersionId = "1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            Items = items,
            Unsupported = [],
        };

    private static GenerationPlanItem Item(string role, string kind, int max) =>
        new()
        {
            Role = role,
            PropertyTypeKey = Guid.NewGuid(),
            PropertyAlias = role + "Prop",
            EditorKind = kind,
            PropertyEditorAlias = "Umbraco.TextBox",
            BindingFingerprint = "fp",
            Mandatory = true,
            MaxChars = max,
            CurrentValue = "before",
        };
}
