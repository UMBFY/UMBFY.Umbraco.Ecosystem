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

    /// <summary>
    /// Resolves the edition to apply, falling back to the plan name when the licence carries no
    /// explicit edition.
    ///
    /// This fallback is load-bearing rather than defensive. The Hub licence context copies
    /// <c>PlanName</c> and <c>Capabilities</c> from the portal but never populates
    /// <c>Edition</c>, so reading <c>Edition</c> alone resolves every connected, paid licence to
    /// Free - the customer pays and receives nothing. Environment Manager already normalizes the
    /// same way; this keeps the two packages consistent.
    ///
    /// An unrecognised value still resolves to Free: never invent paid access.
    /// </summary>
    public static string NormalizeEdition(string? edition, string? planName)
    {
        string? candidate = string.IsNullOrWhiteSpace(edition) ? planName : edition;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return EditionFree;
        }

        string trimmed = candidate.Trim();

        // Exact edition, however it is cased.
        string? exact = MatchEdition(trimmed);
        if (exact is not null)
        {
            return exact;
        }

        // A plan name that ends in an edition, e.g. "Content Guard Professional".
        //
        // Matched on the final whitespace-separated word rather than as a substring: a substring
        // test would turn "professional-trial" into full Professional, and "Promo" or "Project"
        // into Professional as well. An unrecognised qualifier must stay Free.
        int lastSpace = trimmed.LastIndexOf(' ');
        if (lastSpace >= 0)
        {
            string? tail = MatchEdition(trimmed[(lastSpace + 1)..]);
            if (tail is not null)
            {
                return tail;
            }
        }

        // Unknown: never invent paid access.
        return EditionFree;
    }

    private static string? MatchEdition(string value) => value switch
    {
        var v when v.Equals(EditionEnterprise, StringComparison.OrdinalIgnoreCase) => EditionEnterprise,
        var v when v.Equals(EditionAgency, StringComparison.OrdinalIgnoreCase) => EditionAgency,
        var v when v.Equals(EditionProfessional, StringComparison.OrdinalIgnoreCase) => EditionProfessional,
        var v when v.Equals(EditionFree, StringComparison.OrdinalIgnoreCase) => EditionFree,
        _ => null,
    };

    public static bool IsFreeCapability(string capability) => Free.Contains(capability);

    private static HashSet<string> Union(IEnumerable<string> left, IEnumerable<string> right)
    {
        var result = new HashSet<string>(left, StringComparer.Ordinal);
        result.UnionWith(right);
        return result;
    }
}
