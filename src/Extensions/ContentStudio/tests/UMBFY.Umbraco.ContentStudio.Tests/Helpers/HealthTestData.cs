using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;

namespace UMBFY.Umbraco.ContentStudio.Tests.Helpers;

/// <summary>Small builders for health scoring and rule tests. Values are plain data; no Umbraco services.</summary>
internal static class HealthTestData
{
    public static PropertyCapability Property(
        string alias,
        string kind = PropertyEditorKind.ShortText,
        bool supported = true,
        bool mandatory = false) =>
        new()
        {
            Alias = alias,
            Name = alias,
            DataTypeKey = Guid.NewGuid(),
            PropertyEditorAlias = "Umbraco.TestEditor",
            Kind = kind,
            Supported = supported,
            Mandatory = mandatory,
        };

    public static ContentTypeProfile DocumentType(string alias, params PropertyCapability[] properties) =>
        new()
        {
            Key = Guid.NewGuid(),
            Alias = alias,
            Name = alias,
            IsElement = false,
            Properties = properties,
        };

    public static SemanticPropertyResolver Explicit(string documentTypeAlias, string role, string propertyAlias) =>
        new(new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
        {
            [documentTypeAlias] = new Dictionary<string, string>(StringComparer.Ordinal) { [role] = propertyAlias },
        });

    public static ContentAssessmentContext Context(
        ContentTypeProfile type,
        IReadOnlyDictionary<string, object?>? values = null,
        SemanticPropertyResolver? semantics = null,
        IReadOnlySet<string>? unreadable = null,
        IReadOnlyDictionary<string, int>? titleCounts = null,
        string contentName = "Example page",
        int maxBlockNodes = 200)
    {
        IReadOnlyDictionary<string, object?> data = values ?? new Dictionary<string, object?>();
        return new ContentAssessmentContext
        {
            ContentKey = Guid.NewGuid(),
            ContentName = contentName,
            DocumentTypeAlias = type.Alias,
            AssessmentScope = ContentAssessmentScope.Draft,
            SchemaFingerprint = "test-fingerprint",
            DocumentType = type,
            Semantics = semantics ?? new SemanticPropertyResolver(),
            GetPropertyValue = alias => data.TryGetValue(alias, out object? value) ? value : null,
            IsPropertyReadable = alias => unreadable is null || !unreadable.Contains(alias),
            SiblingSeoTitleCounts = titleCounts ?? new Dictionary<string, int>(),
            SiblingSeoDescriptionCounts = new Dictionary<string, int>(),
            MaxBlockNodes = maxBlockNodes,
        };
    }

    public static ContentHealthFinding Finding(
        string category,
        string status,
        string severity = ContentHealthSeverity.Warning,
        string ruleId = "test.rule") =>
        new()
        {
            RuleId = ruleId,
            RuleVersion = "1",
            Category = category,
            Severity = severity,
            Status = status,
            Title = "Title",
            Explanation = "Explanation",
            Remediation = "Remediation",
        };
}
