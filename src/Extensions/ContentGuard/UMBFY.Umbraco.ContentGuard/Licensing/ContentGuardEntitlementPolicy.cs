namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>
/// Versioned commercial entitlement matrix for Content Guard. Mirrors the shape of
/// <c>EnvironmentManagerEntitlementPolicy</c> so both packages behave the same way.
///
/// Free covers the features an evaluator needs to see the value — knowing where
/// something is used, and being warned before deleting it. Paid covers enforcement
/// and the site-wide views.
/// </summary>
public static class ContentGuardEntitlementPolicy
{
    public const string Version = ContentGuardCapabilities.PolicyVersion;

    public const string EditionFree = "Free";
    public const string EditionProfessional = "Professional";
    public const string EditionAgency = "Agency";
    public const string EditionEnterprise = "Enterprise";

    private static readonly HashSet<string> Free =
    [
        ContentGuardCapabilities.WhereUsed,
        ContentGuardCapabilities.SafeDeleteWarn,
    ];

    private static readonly HashSet<string> Professional = Union(
        Free,
        [
            ContentGuardCapabilities.SafeDeleteEnforce,
            ContentGuardCapabilities.PublishGuard,
            ContentGuardCapabilities.ContentHealth,
            ContentGuardCapabilities.Impact,
        ]);

    private static readonly HashSet<string> Agency = Union(
        Professional,
        [
            ContentGuardCapabilities.MultilingualValidation,
            ContentGuardCapabilities.CustomReferenceProviders,
            ContentGuardCapabilities.Reporting,
        ]);

    // No Content Guard capability is Enterprise-only today; the edition is accepted
    // so an Enterprise licence is never treated as unknown (which would mean Free).
    private static readonly HashSet<string> Enterprise = Agency;

    public static IReadOnlySet<string> CapabilitiesForEdition(string? edition)
    {
        if (string.IsNullOrWhiteSpace(edition))
        {
            return Free;
        }

        return edition.Trim() switch
        {
            var e when e.Equals(EditionEnterprise, StringComparison.OrdinalIgnoreCase) => Enterprise,
            var e when e.Equals(EditionAgency, StringComparison.OrdinalIgnoreCase) => Agency,
            var e when e.Equals(EditionProfessional, StringComparison.OrdinalIgnoreCase) => Professional,
            var e when e.Equals(EditionFree, StringComparison.OrdinalIgnoreCase) => Free,
            // Unknown edition: never invent paid access.
            _ => Free,
        };
    }

    public static bool IsFreeCapability(string capability) => Free.Contains(capability);

    private static HashSet<string> Union(IEnumerable<string> left, IEnumerable<string> right)
    {
        var result = new HashSet<string>(left, StringComparer.Ordinal);
        result.UnionWith(right);
        return result;
    }
}
