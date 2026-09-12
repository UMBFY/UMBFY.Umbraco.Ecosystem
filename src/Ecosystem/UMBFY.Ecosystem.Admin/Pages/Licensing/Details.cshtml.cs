using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Licensing;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminLicenseSummaryDto? Item { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) => await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostRevokeAsync(string reason, CancellationToken cancellationToken)
    {
        try
        {
            await _api.RevokeLicenseAsync(Id, reason, cancellationToken).ConfigureAwait(false);
            Message = "License revoked.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostSuspendAsync(string reason, CancellationToken cancellationToken)
    {
        try
        {
            await _api.SuspendLicenseAsync(Id, reason, cancellationToken).ConfigureAwait(false);
            Message = "License suspended.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostResumeAsync(string reason, CancellationToken cancellationToken)
    {
        try
        {
            await _api.ResumeLicenseAsync(Id, reason, cancellationToken).ConfigureAwait(false);
            Message = "License resumed.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            Item = await _api.GetLicenseAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Item is null && ErrorMessage is null)
            {
                ErrorMessage = "License not found.";
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
