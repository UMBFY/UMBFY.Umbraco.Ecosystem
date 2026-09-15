using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Operations;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;

    public IndexModel(IAdminApiClient api) => _api = api;

    public IReadOnlyList<AdminOperationJobDto> Jobs { get; private set; } = [];

    public AdminDatabaseStatusDto? DatabaseStatus { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostRetryOutboxAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _api.RetryOutboxAsync(cancellationToken).ConfigureAwait(false);
            Message = "Outbox retry requested.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostRetryReconciliationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _api.RetryReconciliationAsync(cancellationToken).ConfigureAwait(false);
            Message = "Reconciliation retry requested.";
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
            Jobs = await _api.ListJobsAsync(cancellationToken).ConfigureAwait(false);
            DatabaseStatus = await _api.GetDatabaseStatusAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
