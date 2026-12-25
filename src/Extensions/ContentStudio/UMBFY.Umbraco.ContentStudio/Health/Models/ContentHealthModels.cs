namespace UMBFY.Umbraco.ContentStudio.Health.Models;

/// <summary>Stable category ids used by the provisional M2 scoring policy.</summary>
public static class ContentHealthCategory
{
    public const string ContentQuality = "contentQuality";
    public const string SeoReadiness = "seoReadiness";
    public const string AccessibilityMedia = "accessibilityMedia";
    public const string StructureTrust = "structureTrust";
}

public static class ContentHealthSeverity
{
    public const string Info = "info";
    public const string Advisory = "advisory";
    public const string Warning = "warning";
    public const string Critical = "critical";
}

/// <summary>Rule evaluation outcome. Only Pass/Fail contribute to weighted scores.</summary>
public static class ContentHealthEvaluationStatus
{
    public const string Pass = "pass";
    public const string Fail = "fail";
    public const string NotApplicable = "notApplicable";
    public const string Unknown = "unknown";
    public const string PermissionRestricted = "permissionRestricted";
    public const string EvaluationError = "evaluationError";
}

public static class ContentAssessmentScope
{
    public const string Draft = "draft";
    public const string Published = "published";
}

public static class SemanticMappingConfidence
{
    public const string Explicit = "explicit";
    /// <summary>Persisted intentional absence of a property for this role (not the same as unmapped).</summary>
    public const string ExplicitNone = "explicitNone";
    public const string Suggested = "suggested";
    public const string Unmapped = "unmapped";
    /// <summary>Two composition-level mappings conflict; not resolved arbitrarily.</summary>
    public const string Ambiguous = "ambiguous";
    /// <summary>
    /// Mapping a person made on a composition, used by every type that has the composition.
    /// </summary>
    public const string CompositionInherited = "compositionInherited";

    /// <summary>
    /// No stored decision, and exactly one property clearly fits the role. Resolved from the live schema on every read,
    /// never stored, and always replaced by a stored decision.
    /// </summary>
    public const string Automatic = "automatic";
}

/// <summary>
/// Deterministic suggestion strength categories. Never statistical percentages.
/// </summary>
public static class SemanticSuggestionStrength
{
    public const string Strong = "strong";
    public const string Moderate = "moderate";
    public const string Weak = "weak";
    public const string Ambiguous = "ambiguous";
}

/// <summary>Append-only semantic role ids. Never reuse or repurpose an id.</summary>
public static class SemanticRole
{
    public const string PageHeading = "pageHeading";
    public const string SupportingHeading = "supportingHeading";
    public const string MainContent = "mainContent";
    public const string SeoTitle = "seoTitle";
    public const string SeoDescription = "seoDescription";
    public const string CanonicalUrl = "canonicalUrl";
    public const string Robots = "robots";
    public const string SocialImage = "socialImage";
    public const string SocialTitle = "socialTitle";
    public const string SocialDescription = "socialDescription";
    public const string ImageAltText = "imageAltText";
    public const string CtaText = "ctaText";
    public const string CtaDestination = "ctaDestination";
    /// <summary>Guidance-only: purpose of a component/element type (not a property mapping).</summary>
    public const string ComponentPurpose = "componentPurpose";

    /// <summary>All known roles in stable declaration order. Append only.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        PageHeading,
        SupportingHeading,
        MainContent,
        SeoTitle,
        SeoDescription,
        CanonicalUrl,
        Robots,
        SocialImage,
        SocialTitle,
        SocialDescription,
        ImageAltText,
        CtaText,
        CtaDestination,
        ComponentPurpose,
    ];

    /// <summary>Roles that resolve to a property (excludes guidance-only <see cref="ComponentPurpose"/>).</summary>
    public static IReadOnlyList<string> PropertyRoles { get; } =
        All.Where(r => r != ComponentPurpose).ToArray();
}

public static class SemanticMappingStatus
{
    public const string Valid = "Valid";
    public const string NeedsReview = "NeedsReview";
    public const string Broken = "Broken";
    public const string Ambiguous = "Ambiguous";
}

public static class SemanticMappingDisposition
{
    public const string Property = "Property";
    public const string None = "None";
}

public static class SemanticMappingSource
{
    /// <summary>Resolved from the live schema; never stored.</summary>
    public const string Automatic = "Automatic";

    public const string Explicit = "Explicit";

    /// <summary>Chosen by AI for a role that nobody had decided. A person's change turns it into <see cref="Explicit"/>.</summary>
    public const string Ai = "Ai";

    public const string PromotedSuggestion = "PromotedSuggestion";
    public const string Imported = "Imported";
}

public static class SemanticScopeKind
{
    public const string DocumentType = "DocumentType";
    public const string ElementType = "ElementType";
    public const string Composition = "Composition";
}

public sealed class ContentHealthFinding
{
    public required string RuleId { get; init; }

    public required string RuleVersion { get; init; }

    public required string Category { get; init; }

    public required string Severity { get; init; }

    public required string Status { get; init; }

    public required string Title { get; init; }

    public required string Explanation { get; init; }

    public required string Remediation { get; init; }

    public string? PropertyAlias { get; init; }

    /// <summary>The fields this is about, by the names editors see.</summary>
    public IReadOnlyList<string> FieldNames { get; set; } = [];

    public string? BlockPath { get; init; }

    public string? EvidenceSummary { get; init; }

    public double? ScoreWeight { get; init; }
}

public sealed class ContentHealthCategoryScore
{
    public required string Category { get; init; }

    public required double? Score { get; init; }

    public required int ApplicableRules { get; init; }

    public required int PassedRules { get; init; }

    public required int FailedRules { get; init; }

    public required int UnknownRules { get; init; }

    public required int NotApplicableRules { get; init; }

    public required double CoverageRatio { get; init; }
}

public sealed class ContentHealthAssessment
{
    public required Guid ContentKey { get; init; }

    public required string ContentName { get; init; }

    public required string DocumentTypeAlias { get; init; }

    public required string AssessmentScope { get; init; }

    public string? Culture { get; init; }

    public required string ScoringPolicyVersion { get; init; }

    public required string SchemaFingerprint { get; init; }

    public required DateTimeOffset AssessedUtc { get; init; }

    /// <summary>Weighted 0–100 when coverage is sufficient; otherwise null (insufficient evidence).</summary>
    public double? OverallScore { get; init; }

    public double? ContentQualityScore { get; init; }

    public double? SeoReadinessScore { get; init; }

    public double? AccessibilityMediaScore { get; init; }

    public double? StructureTrustScore { get; init; }

    public required double CoverageRatio { get; init; }

    public required bool InsufficientEvidence { get; init; }

    public required int FindingCount { get; init; }

    public required int CriticalFindingCount { get; init; }

    public required int WarningFindingCount { get; init; }

    public required string Priority { get; init; }

    public required IReadOnlyList<ContentHealthCategoryScore> CategoryScores { get; init; }

    public required IReadOnlyList<ContentHealthFinding> Findings { get; init; }
}

public sealed class ContentHealthSummary
{
    public required string ScoringPolicyVersion { get; init; }

    public required string AssessmentScope { get; init; }

    public string? Culture { get; init; }

    public required string SchemaFingerprint { get; init; }

    public required int AssessedCount { get; init; }

    public required int ScannedCount { get; init; }

    public required bool Truncated { get; init; }

    public required int PagesNeedingImprovement { get; init; }

    public required int HighPriorityFindingCount { get; init; }

    public double? AverageOverallScore { get; init; }

    public double? AverageContentQualityScore { get; init; }

    public double? AverageSeoReadinessScore { get; init; }

    public double? AverageAccessibilityMediaScore { get; init; }

    public double? AverageStructureTrustScore { get; init; }

    public required double AverageCoverageRatio { get; init; }

    public required bool InsufficientEvidence { get; init; }

    public required IReadOnlyList<ContentHealthFinding> TopFindings { get; init; }

    public required IReadOnlyList<string> RecommendedActions { get; init; }

    public required long ElapsedMilliseconds { get; init; }
}

public sealed class ContentHealthAssessmentPage
{
    public required IReadOnlyList<ContentHealthAssessment> Items { get; init; }

    public required int Total { get; init; }

    public required int Skip { get; init; }

    public required int Take { get; init; }

    public required bool Truncated { get; init; }

    public required int Scanned { get; init; }

    public required string ScoringPolicyVersion { get; init; }

    public required string AssessmentScope { get; init; }
}
