using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class StrictStructuredOutputSchemaTests
{
    [Fact]
    public void BusinessAware_SeoTitleOnly_RequiresEvidenceItemIds()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string schema = GenerationJsonSchemaBuilder.Build(plan, businessAware: true);

        Assert.True(StrictStructuredOutputSchema.Validate(schema).Accepted);
        Assert.Contains("\"evidenceItemIds\"", schema, StringComparison.Ordinal);
        Assert.Contains("\"required\"", schema, StringComparison.Ordinal);

        JsonObject root = JsonNode.Parse(schema)!.AsObject();
        var required = root["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(SemanticRole.SeoTitle, required);
        Assert.Contains("evidenceItemIds", required);
        Assert.Equal(root["properties"]!.AsObject().Count, required.Count);
    }

    [Fact]
    public void BusinessAware_SeoDescriptionOnly_RequiresEvidenceItemIds()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoDescription, PropertyEditorKind.LongText, 160));
        string schema = GenerationJsonSchemaBuilder.Build(plan, businessAware: true);

        JsonObject root = JsonNode.Parse(schema)!.AsObject();
        var required = root["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(SemanticRole.SeoDescription, required);
        Assert.Contains("evidenceItemIds", required);
    }

    [Fact]
    public void BusinessAware_MultipleTextProperties_RequireEveryPropertyIncludingEvidence()
    {
        GenerationPlan plan = Plan(
            Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70),
            Item(SemanticRole.SeoDescription, PropertyEditorKind.LongText, 160),
            Item(SemanticRole.PageHeading, PropertyEditorKind.ShortText, 80));
        string schema = GenerationJsonSchemaBuilder.Build(plan, businessAware: true);

        JsonObject root = JsonNode.Parse(schema)!.AsObject();
        var propertyNames = root["properties"]!.AsObject().Select(p => p.Key).ToHashSet(StringComparer.Ordinal);
        var required = root["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(propertyNames, required);
        Assert.Contains("evidenceItemIds", required);
        Assert.Equal(System.Text.Json.JsonValueKind.False, root["additionalProperties"]!.GetValueKind());
    }

    [Fact]
    public void WithoutBusinessContext_OmitsEvidenceItemIds()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string schema = GenerationJsonSchemaBuilder.Build(plan, businessAware: false);

        Assert.DoesNotContain("evidenceItemIds", schema, StringComparison.Ordinal);
        JsonObject root = JsonNode.Parse(schema)!.AsObject();
        var required = root["required"]!.AsArray().Select(n => n!.GetValue<string>()).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(root["properties"]!.AsObject().Count, required.Count);
        Assert.True(StrictStructuredOutputSchema.Validate(schema).Accepted);
    }

    [Fact]
    public void Validate_RejectsMissingRequiredEntry()
    {
        string schema = """
            {
              "type":"object",
              "additionalProperties":false,
              "properties":{"seoTitle":{"type":"string"},"evidenceItemIds":{"type":"array","items":{"type":"string"}}},
              "required":["seoTitle"]
            }
            """;

        StrictStructuredOutputSchema.ValidationResult result = StrictStructuredOutputSchema.Validate(schema);
        Assert.False(result.Accepted);
        Assert.Contains("evidenceItemIds", result.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Validate_RejectsUndeclaredRequiredAndMissingAdditionalProperties()
    {
        string undeclared = """
            {
              "type":"object",
              "additionalProperties":false,
              "properties":{"seoTitle":{"type":"string"}},
              "required":["seoTitle","ghost"]
            }
            """;
        Assert.False(StrictStructuredOutputSchema.Validate(undeclared).Accepted);

        string missingAdditional = """
            {
              "type":"object",
              "properties":{"seoTitle":{"type":"string"}},
              "required":["seoTitle"]
            }
            """;
        Assert.False(StrictStructuredOutputSchema.Validate(missingAdditional).Accepted);
    }

    [Fact]
    public void Validate_RecursesIntoNestedObjectsAndArrayItems()
    {
        string nested = """
            {
              "type":"object",
              "additionalProperties":false,
              "required":["suggestions"],
              "properties":{
                "suggestions":{
                  "type":"array",
                  "items":{
                    "type":"object",
                    "additionalProperties":false,
                    "properties":{"fieldPath":{"type":"string"},"reason":{"type":"string"}},
                    "required":["fieldPath"]
                  }
                }
              }
            }
            """;

        StrictStructuredOutputSchema.ValidationResult result = StrictStructuredOutputSchema.Validate(nested);
        Assert.False(result.Accepted);
        Assert.Contains("reason", result.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public void BusinessDiscoverySchema_PassesStrictContract()
    {
        string schema = BusinessDiscoveryJsonSchemaBuilder.Build(["business.company.companyName", "brand.voice.toneOfVoice"]);
        Assert.True(StrictStructuredOutputSchema.Validate(schema).Accepted);
        Assert.Contains("""["brand.voice.toneOfVoice","business.company.companyName"]""", schema, StringComparison.Ordinal);
    }

    [Fact]
    public void EnsureValidOrThrow_ThrowsOnBrokenSchema()
    {
        Assert.Throws<InvalidOperationException>(() =>
            StrictStructuredOutputSchema.EnsureValidOrThrow(
                """{"type":"object","additionalProperties":false,"properties":{"a":{"type":"string"}},"required":[]}"""));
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
