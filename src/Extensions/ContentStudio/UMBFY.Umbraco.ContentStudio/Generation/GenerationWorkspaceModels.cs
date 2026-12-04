namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>Supported AI Studio operations (maps to ScopeKind + role filters). Only what the backend supports.</summary>
public static class GenerationWorkspaceOperations
{
    public const string Generate = "generate";
    public const string Improve = "improve";
    public const string Seo = "seo";
    public const string Social = "social";
    public const string HealthRemediate = "health-remediate";

    public static IReadOnlyList<string> All { get; } =
    [
        Generate,
        Improve,
        Seo,
        Social,
        HealthRemediate,
    ];

    public static bool IsSupported(string? operation) =>
        !string.IsNullOrWhiteSpace(operation)
        && All.Contains(operation.Trim(), StringComparer.OrdinalIgnoreCase);

    public static string ToScopeKind(string operation) =>
        string.Equals(operation, Generate, StringComparison.OrdinalIgnoreCase) ? "Create" : "Improve";

    public static IReadOnlyList<string> RolesFor(string operation) =>
        operation.Trim().ToLowerInvariant() switch
        {
            Seo => [Health.Models.SemanticRole.SeoTitle, Health.Models.SemanticRole.SeoDescription],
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
