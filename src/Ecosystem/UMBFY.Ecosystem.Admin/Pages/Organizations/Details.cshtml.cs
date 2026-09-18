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

    public bool ShowOperationsRetryLink { get; private set; }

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

            Diagnosis = BuildDiagnosis(Detail, out bool showRetry);
            ShowOperationsRetryLink = showRetry;
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    private static string BuildDiagnosis(AdminOrganizationDetailDto d, out bool showOperationsRetry)
    {
        showOperationsRetry = false;

        if (d.Subscriptions.Any(s => s.Status is "PastDue" or "Suspended"))
        {
            showOperationsRetry = true;
            return "Payment problem on one or more subscriptions. Recover via billing/dunning Operations — do not invent raw status setters.";
        }

        if (d.Onboarding is { HasRegisteredInstallation: false } || d.Installations.Count == 0)
        {
            return "No installation connected yet. Customer should install UMBFY Hub and use Connect UMBFY Account.";
        }

        bool hasActiveCommerce = d.Onboarding is { HasActiveEntitlement: true }
            || d.Subscriptions.Any(s => s.Status is "Active" or "Trialing" or "Grace");

        if (hasActiveCommerce && d.Onboarding is { HasAssignment: true } && d.Licenses.Count == 0)
        {
            showOperationsRetry = true;
            return "Assignment Active / License issuance Failed. Resolution: Retry license issuance from Operations outbox.";
        }

        if (hasActiveCommerce && (d.Onboarding is { HasAssignment: false } || d.Licenses.Count == 0))
        {
            return "Subscription Active / Entitlement Active / Installation Connected / Assignment Missing. Resolution: Assign an available site license from Portal Activate.";
        }

        if (d.Licenses.Any(l => l.Status is "Suspended" or "Expired" or "Revoked"))
        {
            showOperationsRetry = true;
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
