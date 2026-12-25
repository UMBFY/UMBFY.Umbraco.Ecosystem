namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>Supported AI Studio operations (maps to ScopeKind + role filters). Only what the backend supports.</summary>
public static class GenerationWorkspaceOperations
{
    public const string Generate = "generate";
    public const string Improve = "improve";
    public const string Seo = "seo";
    public const string Social = "social";
    public const string HealthRemediate = "health-remediate";

    public const string GenerateNewText = "generate-new-text";
    public const string ImproveExisting = "improve-existing";
    public const string RewriteBrandVoice = "rewrite-brand-voice";
    public const string ImproveSeoTitle = "improve-seo-title";
    public const string ImproveSeoDescription = "improve-seo-description";
    public const string ImproveHeadings = "improve-headings";
    public const string GenerateCta = "generate-cta";
    public const string Simplify = "simplify";
    public const string ImproveReadability = "improve-readability";
    public const string AdaptAudience = "adapt-audience";

    public static IReadOnlyList<string> All { get; } =
    [
        Generate,
        Improve,
        Seo,
        Social,
        HealthRemediate,
        GenerateNewText,
        ImproveExisting,
        RewriteBrandVoice,
        ImproveSeoTitle,
        ImproveSeoDescription,
        ImproveHeadings,
        GenerateCta,
        Simplify,
        ImproveReadability,
        AdaptAudience,
    ];

    public static bool IsSupported(string? operation) =>
        !string.IsNullOrWhiteSpace(operation)
        && All.Contains(operation.Trim(), StringComparer.OrdinalIgnoreCase);

    public static string ToScopeKind(string operation)
    {
        string normalized = operation.Trim().ToLowerInvariant();
        return normalized is Generate or GenerateNewText ? "Create" : "Improve";
    }

    public static string ToGenerationObjective(string operation) =>
        operation.Trim().ToLowerInvariant() switch
        {
            Generate => ContextIntelligence.GenerationObjectives.GenerateNewText,
            Improve => ContextIntelligence.GenerationObjectives.ImproveExisting,
            Seo => ContextIntelligence.GenerationObjectives.ImproveExisting,
            Social => ContextIntelligence.GenerationObjectives.ImproveExisting,
            HealthRemediate => ContextIntelligence.GenerationObjectives.ImproveExisting,
            GenerateNewText => ContextIntelligence.GenerationObjectives.GenerateNewText,
            ImproveExisting => ContextIntelligence.GenerationObjectives.ImproveExisting,
            RewriteBrandVoice => ContextIntelligence.GenerationObjectives.RewriteBrandVoice,
            ImproveSeoTitle => ContextIntelligence.GenerationObjectives.ImproveSeoTitle,
            ImproveSeoDescription => ContextIntelligence.GenerationObjectives.ImproveSeoDescription,
            ImproveHeadings => ContextIntelligence.GenerationObjectives.ImproveHeadings,
            GenerateCta => ContextIntelligence.GenerationObjectives.GenerateCta,
            Simplify => ContextIntelligence.GenerationObjectives.Simplify,
            ImproveReadability => ContextIntelligence.GenerationObjectives.ImproveReadability,
            AdaptAudience => ContextIntelligence.GenerationObjectives.AdaptAudience,
            _ => ContextIntelligence.GenerationObjectives.ImproveExisting,
        };

    public static IReadOnlyList<string> RolesFor(string operation) =>
        operation.Trim().ToLowerInvariant() switch
        {
            Seo => [Health.Models.SemanticRole.SeoTitle, Health.Models.SemanticRole.SeoDescription],
            ImproveSeoTitle => [Health.Models.SemanticRole.SeoTitle],
            ImproveSeoDescription => [Health.Models.SemanticRole.SeoDescription],
            ImproveHeadings => [Health.Models.SemanticRole.PageHeading, Health.Models.SemanticRole.SupportingHeading],
            GenerateCta => [Health.Models.SemanticRole.MainContent, Health.Models.SemanticRole.PageHeading],
            Social => [Health.Models.SemanticRole.SocialTitle, Health.Models.SemanticRole.SocialDescription],
            HealthRemediate =>
            [
                Health.Models.SemanticRole.PageHeading,
                Health.Models.SemanticRole.MainContent,
                Health.Models.SemanticRole.SeoTitle,
                Health.Models.SemanticRole.SeoDescription,
            ],
            _ => GenerationSupportedRoles.TextRoles,
        };
}

public sealed class GenerationReadinessView
{
    public required Guid ContentKey { get; init; }
    public required Guid SiteRootKey { get; init; }
    public required string Culture { get; init; }
    public required bool Ready { get; init; }
    public required bool DocumentSaved { get; init; }
    public required bool CanBrowse { get; init; }
    public required bool CanUpdate { get; init; }
    public required bool JobsEnabled { get; init; }
    public required bool ProviderInstalled { get; init; }
    public required bool ConnectionAvailable { get; init; }
    public required bool CredentialConfigured { get; init; }
    public required bool ConsentRecorded { get; init; }
    public required bool KeyRingHealthy { get; init; }
    public required bool HasWriteEligibleMappings { get; init; }
    public required string ContentVersionId { get; init; }
    public required string SchemaFingerprint { get; init; }
    public required int MappingRevision { get; init; }
    public required IReadOnlyList<GenerationReadinessIssue> Issues { get; init; }
    public required IReadOnlyList<string> SupportedOperations { get; init; }
}

public sealed class GenerationReadinessIssue
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    /// <summary>Optional deep-link hint: settings-ai, settings-mappings, content-save.</summary>
    public string? Remedy { get; init; }
}

public sealed class GenerationPlanPreviewRequest
{
    public Guid SiteRootKey { get; set; }
    public Guid ContentKey { get; set; }
    public string? Culture { get; set; }
    public string Operation { get; set; } = GenerationWorkspaceOperations.Improve;
    public IReadOnlyList<string>? RequestedRoles { get; set; }
}

public sealed class GenerationPlanPreviewView
{
    public required string Operation { get; init; }
    public required string ScopeKind { get; init; }
    public required Guid ContentKey { get; init; }
    public required string ContentTypeAlias { get; init; }
    public required string Culture { get; init; }
    public required string ContentVersionId { get; init; }
    public DateTime? ContentUpdateUtc { get; init; }
    public required string SchemaFingerprint { get; init; }
    public required int MappingRevision { get; init; }
    public required IReadOnlyList<GenerationPlanPreviewItem> Items { get; init; }
    public required IReadOnlyList<GenerationUnsupportedTarget> Unsupported { get; init; }
}

public sealed class GenerationPlanPreviewItem
{
    public required string Role { get; init; }
    public required Guid PropertyTypeKey { get; init; }
    public required string PropertyAlias { get; init; }
    public required string Label { get; init; }
    public required string EditorKind { get; init; }
    public required string BindingFingerprint { get; init; }
    public required bool Mandatory { get; init; }
    public int? MaxChars { get; init; }
    public string? CurrentValuePreview { get; init; }
    public required bool Supported { get; init; }
}
