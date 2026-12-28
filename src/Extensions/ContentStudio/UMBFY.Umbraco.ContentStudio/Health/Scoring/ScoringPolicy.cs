using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Scoring;

/// <summary>
/// Provisional M2 scoring policy. Owner approval of thresholds and weights is still required before treating
/// scores as a production capability (issue #366 / ADR-0018).
/// </summary>
public static class ScoringPolicy
{
    public const string Version = "content-health-v1-provisional";

    /// <summary>Minimum ratio of applicable scored rules that must evaluate as Pass or Fail.</summary>
    public const double MinimumCoverageRatio = 0.35;

    /// <summary>Below this overall score a page is counted as needing improvement (provisional).</summary>
    public const double ImprovementThreshold = 80d;

    public const double CriticalPriorityFloor = 0; // any critical finding → high priority

    public static IReadOnlyDictionary<string, double> CategoryWeights { get; } =
        new Dictionary<string, double>(StringComparer.Ordinal)
        {
            [ContentHealthCategory.ContentQuality] = 0.30,
            [ContentHealthCategory.SeoReadiness] = 0.30,
            [ContentHealthCategory.AccessibilityMedia] = 0.20,
            [ContentHealthCategory.StructureTrust] = 0.20,
        };

    public static double SeoTitleAdvisoryMinChars { get; } = 15;
    public static double SeoTitleAdvisoryMaxChars { get; } = 70;
    public static double SeoDescriptionAdvisoryMinChars { get; } = 50;
    public static double SeoDescriptionAdvisoryMaxChars { get; } = 170;

    /// <summary>Main-content word-count advisory for long-form page types only.</summary>
    public static int ThinContentAdvisoryWordFloor { get; } = 40;

    public static IReadOnlySet<string> UtilityDocumentTypeHints { get; } =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "contact", "thankyou", "thank-you", "404", "error", "redirect", "search", "sitemap", "robots",
        };
}
