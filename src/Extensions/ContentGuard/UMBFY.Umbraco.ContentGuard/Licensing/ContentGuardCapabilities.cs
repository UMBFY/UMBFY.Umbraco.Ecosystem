namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Commercial capability keys for Content Guard.
///
/// Capability-based by design: business logic asks for a capability, never for an
/// edition name, so the commercial matrix can change without touching features.
/// </summary>
public static class ContentGuardCapabilities
{
    public const string PolicyVersion = "content-guard-entitlements-v1";

    /// <summary>See inbound references for an item. Free — this is the feature people evaluate on.</summary>
    public const string WhereUsed = "ContentGuard.WhereUsed";

    /// <summary>Warn on deleting a referenced item. Free: it only surfaces findings, it never refuses.</summary>
    public const string SafeDeleteWarn = "ContentGuard.SafeDelete.Warn";

    /// <summary>Require confirmation for, or block, the deletion of a referenced item.</summary>
    public const string SafeDeleteEnforce = "ContentGuard.SafeDelete.Enforce";

    /// <summary>Validate dependencies before publishing.</summary>
    public const string PublishGuard = "ContentGuard.PublishGuard";

    /// <summary>Site-wide dependency integrity dashboard.</summary>
    public const string ContentHealth = "ContentGuard.ContentHealth";

    /// <summary>Inbound/outbound impact analysis with risk classification.</summary>
    public const string Impact = "ContentGuard.Impact";

    /// <summary>Validate dependency integrity across cultures and fallback rules.</summary>
    public const string MultilingualValidation = "ContentGuard.MultilingualValidation";

    /// <summary>Scanners registered by the host for custom or third-party property editors.</summary>
    public const string CustomReferenceProviders = "ContentGuard.CustomReferenceProviders";

    /// <summary>Export findings and health data.</summary>
    public const string Reporting = "ContentGuard.Reporting";

    public static IReadOnlyList<string> All { get; } =
    [
        WhereUsed,
        SafeDeleteWarn,
        SafeDeleteEnforce,
        PublishGuard,
        ContentHealth,
        Impact,
        MultilingualValidation,
        CustomReferenceProviders,
        Reporting,
    ];
}
