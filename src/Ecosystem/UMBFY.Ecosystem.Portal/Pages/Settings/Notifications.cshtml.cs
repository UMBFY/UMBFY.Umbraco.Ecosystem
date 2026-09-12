using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Pages.Settings;

[Authorize]
public class NotificationsModel : PageModel
{
    private readonly IPortalApiClient _api;

    public NotificationsModel(IPortalApiClient api) => _api = api;

    [BindProperty]
    public List<NotificationPreferenceDto> Preferences { get; set; } = [];

    public string? StatusMessage { get; private set; }

    public string? ErrorMessage { get; private set; }

    public bool HasError => !string.IsNullOrWhiteSpace(ErrorMessage);

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        try
        {
            Preferences = (await _api.GetNotificationPreferencesAsync(cancellationToken).ConfigureAwait(false)).ToList();
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        try
        {
            Preferences = (await _api
                    .UpdateNotificationPreferencesAsync(Preferences, cancellationToken)
                    .ConfigureAwait(false))
                .ToList();
            StatusMessage = "Preferences saved.";
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
            try
            {
                Preferences = (await _api.GetNotificationPreferencesAsync(cancellationToken).ConfigureAwait(false)).ToList();
            }
            catch
            {
                // ignore reload failure
            }
        }

        return Page();
    }
}
