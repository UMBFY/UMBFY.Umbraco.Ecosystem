using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Billing;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public IndexModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public AdminPaymentProviderStatusDto? StripeStatus { get; private set; }

    public AdminPaymentProviderStatusDto? TestStatus { get; private set; }

    public IReadOnlyList<AdminPaymentEventDto> Events { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostTestAsync(string provider, CancellationToken cancellationToken)
    {
        if (!_session.CanMutateFinance)
        {
            ErrorMessage = "Finance role required to test payment providers.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            AdminPaymentProviderTestResultDto? result = await _api
                .TestPaymentProviderAsync(provider, cancellationToken)
                .ConfigureAwait(false);
            Message = result is null
                ? $"Test requested for {provider}."
                : $"{result.Provider}: {result.Result}{(string.IsNullOrWhiteSpace(result.Detail) ? "" : $" — {result.Detail}")}";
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
            StripeStatus = await _api.GetPaymentProviderStatusAsync("Stripe", cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= $"Stripe status: {ex.Message}";
        }

        try
        {
            TestStatus = await _api.GetPaymentProviderStatusAsync("Test", cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= $"Test status: {ex.Message}";
        }

        try
        {
            Events = await _api.ListPaymentEventsAsync(50, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }
}
