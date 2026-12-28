namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>
/// Versioned commercial entitlement matrix. Capability-based — do not hard-code edition checks in business logic.
/// This is a proposed commercial structure, not an approved pricing contract.
/// </summary>
public static class SiteTransferEntitlementPolicy
{
    public const string Version = SiteTransferCapabilities.PolicyVersion;

    public const string EditionFree = "Free";
    public const string EditionProfessional = "Professional";
    public const string EditionAgency = "Agency";
    public const string EditionEnterprise = "Enterprise";

    private static readonly HashSet<string> Free =
    [
        SiteTransferCapabilities.Dashboard,
        SiteTransferCapabilities.ConnectionDiagnostics,
        SiteTransferCapabilities.Snapshots,
        SiteTransferCapabilities.Compare,
        SiteTransferCapabilities.DriftBasic,
    ];

    private static readonly HashSet<string> Professional = Union(
        Free,
        [
            SiteTransferCapabilities.PromotionPlan,
            SiteTransferCapabilities.PromotionExecute,
            SiteTransferCapabilities.BootstrapExecute,
            SiteTransferCapabilities.Verification,
            SiteTransferCapabilities.RecoveryExecute,
            SiteTransferCapabilities.MultiEnvironment,
            SiteTransferCapabilities.ClusterAdvanced,
            // Limited advanced approvals — grant plan/approve request, not enterprise hooks.
            SiteTransferCapabilities.ApprovalAdvanced,
        ]);

    private static readonly HashSet<string> Agency = Union(
        Professional,
        [
            SiteTransferCapabilities.GovernanceAdvanced,
        ]);

    private static readonly HashSet<string> Enterprise = Union(
        Agency,
        [
            SiteTransferCapabilities.EnterpriseHooks,
        ]);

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

    public static bool IsFreeCapability(string capability) =>
        Free.Contains(capability);

    public static string NormalizeEdition(string? edition, string? planName)
    {
        string? candidate = string.IsNullOrWhiteSpace(edition) ? planName : edition;
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return EditionFree;
        }

        string trimmed = candidate.Trim();
        if (trimmed.Contains("Enterprise", StringComparison.OrdinalIgnoreCase))
        {
            return EditionEnterprise;
        }

        if (trimmed.Contains("Agency", StringComparison.OrdinalIgnoreCase))
        {
            return EditionAgency;
        }

        if (trimmed.Contains("Professional", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("Pro", StringComparison.OrdinalIgnoreCase))
        {
            return EditionProfessional;
        }

        if (trimmed.Contains("Free", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("Community", StringComparison.OrdinalIgnoreCase))
        {
            return EditionFree;
        }

        return EditionFree;
    }

    private static HashSet<string> Union(IEnumerable<string> left, IEnumerable<string> right)
    {
        var set = new HashSet<string>(left, StringComparer.Ordinal);
        foreach (string item in right)
        {
            set.Add(item);
        }

        return set;
    }
}
