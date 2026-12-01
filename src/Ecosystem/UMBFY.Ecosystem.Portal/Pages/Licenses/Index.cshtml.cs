using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Licenses;

public class IndexModel : PortalPageModel
{
    private readonly ILicenseClient _licenses;
    private readonly ICommerceClient _commerce;
    private readonly IInstallationClient _installations;

    public IndexModel(
        PortalSession session,
        IOrganizationClient organizations,
        ILicenseClient licenses,
        ICommerceClient commerce,
        IInstallationClient installations)
        : base(session, organizations)
    {
        _licenses = licenses;
        _commerce = commerce;
        _installations = installations;
    }

    [BindProperty(SupportsGet = true)]
    public string Filter { get; set; } = "All";

    public IReadOnlyList<PortalLicenseDto> Licenses { get; private set; } = [];

    public IReadOnlyList<PortalEntitlementDto> Entitlements { get; private set; } = [];

    public IReadOnlyList<PortalInstallationDto> Installations { get; private set; } = [];

    /// <summary>
    /// The sites this entitlement could still be put on: the organization's sites, less the ones it
    /// already covers. Offering a site that is on the plan already is how you get a customer
    /// clicking Activate and seeing nothing change.
    /// </summary>
    public IReadOnlyList<PortalInstallationDto> CandidatesFor(PortalEntitlementDto entitlement)
    {
        ArgumentNullException.ThrowIfNull(entitlement);
        HashSet<Guid> assigned = entitlement.Assignments.Select(x => x.InstallationId).ToHashSet();
        return Installations.Where(x => !assigned.Contains(x.Id)).ToList();
    }

    public string? Banner { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        Filter = NormalizeFilter(Filter);

        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        if (HasError)
        {
            return Page();
        }

        try
        {
            IReadOnlyList<PortalLicenseDto> all = await _licenses
                .ListAsync(OrganizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            Licenses = FilterLicenses(all, Filter);
            Entitlements = await _commerce.ListEntitlementsAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            Installations = await _installations.ListAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            return Page();
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }
    }

    public async Task<IActionResult> OnPostAssignAsync(
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            await _commerce.AssignEntitlementAsync(OrganizationId, entitlementId, installationId, cancellationToken)
                .ConfigureAwait(false);
            Banner = "Installation assigned and license issued.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostUnassignAsync(
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            await _commerce.UnassignEntitlementAsync(OrganizationId, entitlementId, assignmentId, cancellationToken)
                .ConfigureAwait(false);
            Banner = "Assignment removed.";
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return await OnGetAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string NormalizeFilter(string? filter) =>
        filter?.Trim().ToLowerInvariant() switch
        {
            "active" => "Active",
            "trial" => "Trial",
            "grace" => "Grace",
            "expiring" => "Expiring",
            "expired" => "Expired",
            "suspended" => "Suspended",
            "revoked" => "Revoked",
            _ => "All",
        };

    private static IReadOnlyList<PortalLicenseDto> FilterLicenses(IReadOnlyList<PortalLicenseDto> all, string filter)
    {
        if (filter == "All")
        {
            return all;
        }

        return all.Where(l =>
        {
            string human = l.HumanStatus ?? string.Empty;
            return filter switch
            {
                "Active" => string.Equals(human, "Active", StringComparison.OrdinalIgnoreCase),
                "Trial" => string.Equals(human, "Trial", StringComparison.OrdinalIgnoreCase),
                "Grace" => string.Equals(human, "Grace", StringComparison.OrdinalIgnoreCase),
                "Expiring" => string.Equals(human, "ExpiringSoon", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(human, "Expiring", StringComparison.OrdinalIgnoreCase),
                "Expired" => string.Equals(human, "Expired", StringComparison.OrdinalIgnoreCase),
                "Suspended" => string.Equals(human, "Suspended", StringComparison.OrdinalIgnoreCase),
                "Revoked" => string.Equals(human, "Revoked", StringComparison.OrdinalIgnoreCase),
                _ => true,
            };
        }).ToList();
    }
}
