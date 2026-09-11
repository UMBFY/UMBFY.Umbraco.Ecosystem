using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Licenses;

[Authorize]
public class IndexModel : PortalPageModel
{
    private readonly ILicenseClient _licenses;

    public IndexModel(PortalSession session, IOrganizationClient organizations, ILicenseClient licenses)
        : base(session, organizations)
    {
        _licenses = licenses;
    }

    [BindProperty(SupportsGet = true)]
    public string Filter { get; set; } = "All";

    public IReadOnlyList<PortalLicenseDto> Licenses { get; private set; } = [];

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
            IReadOnlyList<PortalLicenseDto> all = await _licenses.ListAsync(OrganizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            Licenses = FilterLicenses(all, Filter);
            return Page();
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }
    }

    private static string NormalizeFilter(string? filter) =>
        filter?.Trim().ToLowerInvariant() switch
        {
            "active" => "Active",
            "trial" => "Trial",
            "expiring" => "Expiring",
            "expired" => "Expired",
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
                "Expiring" => string.Equals(human, "ExpiringSoon", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(human, "Expiring", StringComparison.OrdinalIgnoreCase),
                "Expired" => string.Equals(human, "Expired", StringComparison.OrdinalIgnoreCase),
                _ => true,
            };
        }).ToList();
    }
}
