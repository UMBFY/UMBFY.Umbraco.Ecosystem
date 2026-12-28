using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Rules;

public interface IContentHealthRule
{
    string RuleId { get; }

    string RuleVersion { get; }

    string Category { get; }

    string Severity { get; }

    ContentHealthFinding Evaluate(ContentAssessmentContext context);
}

public sealed class ContentAssessmentContext
{
    public required Guid ContentKey { get; init; }

    public required string ContentName { get; init; }

    public required string DocumentTypeAlias { get; init; }

    public required string AssessmentScope { get; init; }

    public string? Culture { get; init; }

    /// <summary>Site root for persistent mapping resolution; <see cref="Guid.Empty"/> = installation default.</summary>
    public Guid SiteRootKey { get; init; }

    public required string SchemaFingerprint { get; init; }

    public required Discovery.Models.ContentTypeProfile DocumentType { get; init; }

    public required Semantics.SemanticPropertyResolver Semantics { get; init; }

    public Semantics.SemanticPropertyMapping ResolveRole(string role) =>
        Semantics.Resolve(DocumentType, role, SiteRootKey, Culture);

    public required Func<string, object?> GetPropertyValue { get; init; }

    public required Func<string, bool> IsPropertyReadable { get; init; }

    public required IReadOnlyDictionary<string, int> SiblingSeoTitleCounts { get; init; }

    public required IReadOnlyDictionary<string, int> SiblingSeoDescriptionCounts { get; init; }

    public int BlockInspectionDepthLimit { get; init; } = 4;

    public int MaxBlockNodes { get; init; } = 200;
}
