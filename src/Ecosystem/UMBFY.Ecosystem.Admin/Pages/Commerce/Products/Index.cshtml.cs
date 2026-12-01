using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Products;

public class IndexModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public IndexModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public IReadOnlyList<AdminProductSummaryDto> Products { get; private set; } = [];

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    [BindProperty]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    public string Code { get; set; } = string.Empty;

    [BindProperty]
    public string Sku { get; set; } = string.Empty;

    [BindProperty]
    public string? Description { get; set; }

    [BindProperty]
    public string? PackageId { get; set; }

    [BindProperty]
    public int SortOrder { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostCreateAsync(CancellationToken cancellationToken)
    {
        if (!_session.CanMutateFinance)
        {
            ErrorMessage = "Finance role required to create products.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            AdminProductDetailDto? created = await _api.CreateProductAsync(
                    new CreateAdminProductRequest
                    {
                        Name = Name.Trim(),
                        Code = Code.Trim(),
                        Sku = Sku.Trim(),
                        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                        PackageId = string.IsNullOrWhiteSpace(PackageId) ? null : PackageId.Trim(),
                        SortOrder = SortOrder,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (created is not null)
            {
                return RedirectToPage("./Details", new { id = created.Id });
            }

            Message = "Product created.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostSyncPackagesAsync(CancellationToken cancellationToken)
    {
        if (!_session.CanMutateFinance)
        {
            ErrorMessage = "Finance role required.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            AdminPackageSyncResultDto? result = await _api.SyncPackagesAsync(cancellationToken)
                .ConfigureAwait(false);
            Message = result is null
                ? "Sync finished."
                : $"Found {result.Discovered} package(s) on the feed: {result.PackagesAdded} new, "
                    + $"{result.PackagesUpdated} updated.";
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
            Products = await _api.ListProductsAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }
}
