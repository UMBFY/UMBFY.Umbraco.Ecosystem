using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Organizations;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminOrganizationDetailDto? Detail { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Diagnosis { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Detail = await _api.GetOrganizationAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Detail is null)
            {
                ErrorMessage = "Organization not found.";
                return;
            }

            Diagnosis = BuildDiagnosis(Detail);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private static string BuildDiagnosis(AdminOrganizationDetailDto d)
    {
        if (d.Subscriptions.Any(s => s.Status is "PastDue" or "Suspended"))
        {
            return "Payment problem on one or more subscriptions. Recover via billing/dunning Operations — do not invent raw status setters.";
        }

        if (d.Onboarding is { HasRegisteredInstallation: false } || d.Installations.Count == 0)
        {
            return "No installation connected yet. Customer should install UMBFY Hub and register a site.";
        }

        if (d.Onboarding is { HasActiveEntitlement: true, HasAssignment: false }
            || (d.Subscriptions.Any(s => s.Status is "Active" or "Trialing") && d.Licenses.Count == 0))
        {
            return "Subscription/entitlement exists but is not activated on a site. Customer should Activate from Portal Licenses or Installation packages.";
        }

        if (d.Licenses.Any(l => l.Status is "Suspended" or "Expired" or "Revoked"))
        {
            return "One or more licenses are not usable. Check entitlement and subscription status before retrying issuance from Operations.";
        }

        if (d.Onboarding is { IsComplete: true } && d.Warnings.Count == 0)
        {
            return "Commercial chain looks healthy (organization → subscription → installation → license).";
        }

        if (d.Warnings.Count > 0)
        {
            return d.Warnings[0];
        }

        return "Review commercial chain tables below for subscription, installation, and license coverage.";
    }
}
