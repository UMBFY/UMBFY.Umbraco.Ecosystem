namespace UMBFY.Umbraco.ContentStudio.Knowledge;

/// <summary>Per-item extraction outcome stored on <c>KnowledgeItem.extractionStatus</c>.</summary>
public static class KnowledgeItemExtractionStatus
{
    public const string Extracted = "Extracted";
    public const string SkippedUnsupported = "SkippedUnsupported";
    public const string Truncated = "Truncated";
    public const string Failed = "Failed";
    /// <summary>API-only redaction marker; not persisted for successfully stored items.</summary>
    public const string Inaccessible = "Inaccessible";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Extracted,
        SkippedUnsupported,
        Truncated,
        Failed,
        Inaccessible,
    };
}

/// <summary>Knowledge extraction job states. Terminal states are final.</summary>
public static class KnowledgeExtractionJobStates
{
    public const string Queued = "Queued";
    public const string Running = "Running";
    public const string Completed = "Completed";
    public const string Failed = "Failed";
    public const string Cancelled = "Cancelled";

    public static bool IsTerminal(string state) =>
        state is Completed or Failed or Cancelled;

    public static bool IsActive(string state) =>
        state is Queued or Running;
}

/// <summary>
/// Optional knowledge category labels derived only from known <see cref="Health.Models.SemanticRole"/> values.
/// Never invent company/product roles without an existing semantic mapping.
/// </summary>
public static class KnowledgeSemanticCategories
{
    public static string? FromSemanticRole(string? role) => role switch
    {
        Health.Models.SemanticRole.SeoTitle or Health.Models.SemanticRole.SeoDescription
            or Health.Models.SemanticRole.CanonicalUrl or Health.Models.SemanticRole.Robots
            => "SEO titles",
        Health.Models.SemanticRole.SocialTitle or Health.Models.SemanticRole.SocialDescription
            or Health.Models.SemanticRole.SocialImage
            => "Social metadata",
        Health.Models.SemanticRole.MainContent => "Main page content",
        Health.Models.SemanticRole.PageHeading or Health.Models.SemanticRole.SupportingHeading
            => "Page headings",
        Health.Models.SemanticRole.CtaText or Health.Models.SemanticRole.CtaDestination
            => "Calls to action",
        Health.Models.SemanticRole.ImageAltText => "Image alt text",
        _ => null,
    };
}
