using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessAwareGenerationOutputValidatorTests
{
    [Fact]
    public void Accepts_EmptyEvidenceArray()
    {
        Guid allowed = Guid.NewGuid();
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [SemanticRole.SeoTitle] = "Business aware title",
            ["evidenceItemIds"] = Array.Empty<string>(),
        });

        GenerationValidationResult result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid> { allowed });

        Assert.True(result.Accepted);
        Assert.Equal("Business aware title", result.Values![SemanticRole.SeoTitle]);
    }

    [Fact]
    public void Accepts_ValidAuthorizedEvidence()
    {
        Guid allowed = Guid.NewGuid();
        GenerationPlan plan = Plan(
            Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70),
            Item(SemanticRole.SeoDescription, PropertyEditorKind.LongText, 160));
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [SemanticRole.SeoTitle] = "Title",
            [SemanticRole.SeoDescription] = "Description",
            ["evidenceItemIds"] = new[] { allowed.ToString("D") },
        });

        Assert.True(GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid> { allowed }).Accepted);
    }

    [Fact]
    public void Rejects_MissingEvidenceField()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string json = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            [SemanticRole.SeoTitle] = "Title",
        });

        GenerationValidationResult result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>());

        Assert.False(result.Accepted);
        Assert.Contains("evidenceItemIds", result.FailureReason, StringComparison.Ordinal);
    }

    [Fact]
    public void Rejects_InvalidEvidenceUuids()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string json = """{"seoTitle":"Title","evidenceItemIds":["not-a-uuid"]}""";

        Assert.False(GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>()).Accepted);
    }

    [Fact]
    public void Rejects_UnauthorizedEvidenceIds()
    {
        Guid allowed = Guid.NewGuid();
        Guid unauthorized = Guid.NewGuid();
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [SemanticRole.SeoTitle] = "Title",
            ["evidenceItemIds"] = new[] { unauthorized.ToString("D") },
        });

        Assert.False(GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid> { allowed }).Accepted);
    }

    [Fact]
    public void Rejects_ExcessiveEvidenceCount()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        var ids = Enumerable.Range(0, StrictStructuredOutputSchema.MaxEvidenceItemIds + 1)
            .Select(_ => Guid.NewGuid().ToString("D"))
            .ToArray();
        string json = JsonSerializer.Serialize(new Dictionary<string, object>
        {
            [SemanticRole.SeoTitle] = "Title",
            ["evidenceItemIds"] = ids,
        });

        GenerationValidationResult result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: ids.Select(Guid.Parse).ToHashSet());

        Assert.False(result.Accepted);
        Assert.Contains("maximum length", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_DuplicateJsonPropertyNames()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string json = """{"seoTitle":"A","seoTitle":"B","evidenceItemIds":[]}""";

        GenerationValidationResult result = GenerationOutputValidator.Validate(
            plan,
            json,
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>());

        Assert.False(result.Accepted);
        Assert.Contains("duplicate", result.FailureReason, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Rejects_UnexpectedFields_AndNonBusinessEvidence()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));

        Assert.False(GenerationOutputValidator.Validate(
            plan,
            """{"seoTitle":"A","extra":"no","evidenceItemIds":[]}""",
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>()).Accepted);

        Assert.False(GenerationOutputValidator.Validate(
            plan,
            """{"seoTitle":"A","evidenceItemIds":[]}""").Accepted);
    }

    [Fact]
    public void Prompt_InstructsEmptyEvidenceArrayWhenUnused()
    {
        GenerationPlan plan = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        string instructions = GenerationPromptTemplates.BuildInstructions(plan, businessAware: true);

        Assert.Contains("empty evidenceItemIds array", instructions, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("Always include evidenceItemIds", instructions, StringComparison.Ordinal);
    }

    [Fact]
    public void Preserves_PlainTextAndRichTextValidation()
    {
        GenerationPlan shortText = Plan(Item(SemanticRole.SeoTitle, PropertyEditorKind.ShortText, 70));
        Assert.False(GenerationOutputValidator.Validate(
            shortText,
            """{"seoTitle":"<b>Html</b>","evidenceItemIds":[]}""",
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>()).Accepted);

        GenerationPlan rich = Plan(Item(SemanticRole.MainContent, PropertyEditorKind.RichText, 5000));
        Assert.False(GenerationOutputValidator.Validate(
            rich,
            """{"mainContent":"<p>Hi</p><script>x</script>","evidenceItemIds":[]}""",
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>()).Accepted);

        GenerationValidationResult ok = GenerationOutputValidator.Validate(
            rich,
            """{"mainContent":"<p>Hello <strong>world</strong></p>","evidenceItemIds":[]}""",
            businessAware: true,
            allowedEvidenceItemIds: new HashSet<Guid>());
        Assert.True(ok.Accepted);
        Assert.Contains("<strong>", ok.Values![SemanticRole.MainContent], StringComparison.Ordinal);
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
            PropertyEditorAlias = kind == PropertyEditorKind.RichText ? "Umbraco.RichText" : "Umbraco.TextBox",
            BindingFingerprint = "fp",
            Mandatory = true,
            MaxChars = max,
            CurrentValue = "before",
        };
}
