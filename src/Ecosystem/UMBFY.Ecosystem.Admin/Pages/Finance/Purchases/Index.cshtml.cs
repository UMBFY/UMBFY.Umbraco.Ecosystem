using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Finance.Purchases;

public sealed class IndexModel(IAdminApiClient api) : PageModel
{
    public const int PageSize = 50;
    public int Skip { get; private set; }
    public PurchasePageDto Purchases { get; private set; } = new();
    public string? ErrorMessage { get; private set; }

    public async Task OnGetAsync(int? skip, CancellationToken cancellationToken)
    {
        Skip = Math.Clamp(skip ?? 0, 0, 10000);
        try
        {
            PurchasePageDto? result = await api.ListFinancePurchasesAsync(Skip, PageSize, cancellationToken)
                .ConfigureAwait(false);
            if (result is null)
            {
                ErrorMessage = "Purchase history is unavailable.";
            }
            else
            {
                Purchases = result;
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }
    }
}
