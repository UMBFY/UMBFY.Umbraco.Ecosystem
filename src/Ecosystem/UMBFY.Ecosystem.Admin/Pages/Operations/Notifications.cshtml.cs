using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Operations;

public class NotificationsModel : PageModel
{
    private readonly IAdminApiClient _api;

    public NotificationsModel(IAdminApiClient api) => _api = api;

    [BindProperty(SupportsGet = true)]
    public string? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? EventType { get; set; }

    public IReadOnlyList<AdminNotificationListItemDto> Items { get; private set; } = [];

    public int Total { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        await LoadAsync(cancellationToken).ConfigureAwait(false);

    public async Task<IActionResult> OnPostRetryAsync(Guid eventId, CancellationToken cancellationToken)
    {
        try
        {
            await _api.RetryNotificationAsync(eventId, cancellationToken).ConfigureAwait(false);
            Message = "Retry queued.";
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
            AdminPagedResultDto<AdminNotificationListItemDto>? page = await _api
                .ListNotificationsAsync(Status, EventType, 0, 100, cancellationToken)
                .ConfigureAwait(false);
            Items = page?.Items ?? [];
            Total = page?.Total ?? 0;
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
