using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Licensing;

/// <summary>Issues signed, offline licence keys (domain-bound) and lists the keys issued so far.</summary>
public class KeysModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public KeysModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public AdminLicenceKeysDto? PageData { get; private set; }

    public AdminIssuedLicenceKeyDto? JustIssued { get; private set; }

    public string? ErrorMessage { get; private set; }

    [BindProperty]
    public Guid PlanId { get; set; }

    [BindProperty]
    public string? CustomerName { get; set; }

    /// <summary>Production domains, one per line.</summary>
    [BindProperty]
    public string? Domains { get; set; }

    /// <summary>Staging hosts, one per line.</summary>
    [BindProperty]
    public string? NonProductionHosts { get; set; }

    [BindProperty]
    public DateTime ExpiresOn { get; set; } = DateTime.UtcNow.Date.AddYears(1);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostIssueAsync(CancellationToken cancellationToken)
    {
        if (!_session.CanMutateFinance)
        {
            ErrorMessage = "Finance role required to issue licence keys.";
        }
        else
        {
            try
            {
                JustIssued = await _api.IssueLicenceKeyAsync(
                        new IssueAdminLicenceKeyRequest
                        {
                            PlanId = PlanId,
                            CustomerName = CustomerName,
                            Domains = SplitLines(Domains),
                            NonProductionHosts = SplitLines(NonProductionHosts),
                            ExpiresUtc = new DateTimeOffset(DateTime.SpecifyKind(ExpiresOn.Date, DateTimeKind.Utc)),
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (AdminApiException ex)
            {
                ErrorMessage = ex.Message;
            }
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private static string[] SplitLines(string? value) =>
        (value ?? string.Empty).Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            PageData = await _api.GetLicenceKeysAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }
}
