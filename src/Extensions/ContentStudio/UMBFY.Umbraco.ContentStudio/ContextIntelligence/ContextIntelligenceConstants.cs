namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public static class ContextIntelligenceConstants
{
    public const string AssemblyPolicyVersion = "content-studio-context-intelligence-v1";

    /// <summary>Character budget for business profile + brand + selected knowledge (excluding page fields).</summary>
    public const int MaxBusinessIntelligenceChars = 12_000;

    /// <summary>Combined cap for all BI untrusted segments (aligned with discovery).</summary>
    public const int MaxTotalBusinessSegmentsChars = 24_000;
}

public static class GenerationObjectives
{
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

    public static readonly string[] All =
    [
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

    public static bool IsKnown(string? objective) =>
        !string.IsNullOrWhiteSpace(objective)
        && All.Contains(objective.Trim(), StringComparer.OrdinalIgnoreCase);

    public static string Normalize(string? objective) =>
        IsKnown(objective) ? objective!.Trim().ToLowerInvariant() : ImproveExisting;
}