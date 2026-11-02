using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Support;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public DetailsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    public AdminSupportDetailDto? Detail { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostStatusAsync(string status, CancellationToken cancellationToken)
    {
        try
        {
            await _api.SetSupportStatusAsync(Id, status, cancellationToken).ConfigureAwait(false);
            Message = "Status updated.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAssignAsync(Guid operatorId, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AssignSupportAsync(Id, operatorId, cancellationToken).ConfigureAwait(false);
            Message = "Assigned.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostNoteAsync(string body, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AddNoteAsync("SupportSubmission", Id.ToString("D"), body, cancellationToken).ConfigureAwait(false);
            Message = "Note added.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostPublicReplyAsync(string body, CancellationToken cancellationToken)
    {
        try
        {
            await _api.AddSupportPublicReplyAsync(Id, body, cancellationToken).ConfigureAwait(false);
            Message = "Public reply sent.";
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
            Detail = await _api.GetSupportAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Detail is null && ErrorMessage is null)
            {
                ErrorMessage = "Support submission not found.";
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
