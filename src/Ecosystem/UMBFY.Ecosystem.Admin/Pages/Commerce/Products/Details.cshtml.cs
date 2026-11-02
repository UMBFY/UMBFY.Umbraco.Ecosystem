using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Products;

public class DetailsModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public DetailsModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    [BindProperty(SupportsGet = true)]
    public Guid Id { get; set; }

    [BindProperty(SupportsGet = true)]
    public string Tab { get; set; } = "overview";

    public AdminProductDetailDto? Item { get; private set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    [BindProperty]
    public string Name { get; set; } = string.Empty;

    [BindProperty]
    public string? Description { get; set; }

    [BindProperty]
    public string? PackageId { get; set; }

    [BindProperty]
    public string? DocumentationUrl { get; set; }

    [BindProperty]
    public string? IconUrl { get; set; }

    [BindProperty]
    public int SortOrder { get; set; }

    [BindProperty]
    public string PlanName { get; set; } = string.Empty;

    [BindProperty]
    public string PlanCode { get; set; } = string.Empty;

    [BindProperty]
    public string? PlanDescription { get; set; }

    [BindProperty]
    public string BillingType { get; set; } = "Subscription";

    [BindProperty]
    public string BillingInterval { get; set; } = "Monthly";

    [BindProperty]
    public int TrialDays { get; set; }

    [BindProperty]
    public int InstallationLimit { get; set; } = 1;

    [BindProperty]
    public string EntitlementType { get; set; } = string.Empty;

    [BindProperty]
    public bool RequiresManualProvisioning { get; set; }

    [BindProperty]
    public string? FeaturesText { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
        if (Item is not null)
        {
            BindProductFields(Item);
        }
    }

    public async Task<IActionResult> OnPostUpdateAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            Item = await _api.UpdateProductAsync(
                    Id,
                    new UpdateAdminProductRequest
                    {
                        Name = Name.Trim(),
                        Description = NullIfBlank(Description),
                        PackageId = NullIfBlank(PackageId),
                        DocumentationUrl = NullIfBlank(DocumentationUrl),
                        IconUrl = NullIfBlank(IconUrl),
                        SortOrder = SortOrder,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            Message = "Product updated.";
            Tab = "overview";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            await LoadAsync(cancellationToken).ConfigureAwait(false);
        }

        return Page();
    }

    public async Task<IActionResult> OnPostActivateAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.ActivateProductAsync(Id, cancellationToken).ConfigureAwait(false);
            Message = "Product activated.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostRetireAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.RetireProductAsync(Id, cancellationToken).ConfigureAwait(false);
            Message = "Product retired.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAddPlanAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            AdminPlanDetailDto? plan = await _api.CreatePlanAsync(
                    Id,
                    new CreateAdminPlanRequest
                    {
                        Name = PlanName.Trim(),
                        Code = PlanCode.Trim(),
                        Description = NullIfBlank(PlanDescription),
                        BillingType = BillingType.Trim(),
                        BillingInterval = NullIfBlank(BillingInterval),
                        TrialDays = TrialDays,
                        InstallationLimit = InstallationLimit,
                        EntitlementType = string.IsNullOrWhiteSpace(EntitlementType)
                            ? PlanCode.Trim()
                            : EntitlementType.Trim(),
                        RequiresManualProvisioning = RequiresManualProvisioning,
                        Features = ParseFeatures(FeaturesText),
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (plan is not null)
            {
                return RedirectToPage("/Commerce/Plans/Details", new { id = plan.Id });
            }

            Message = "Plan created.";
            Tab = "plans";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
            Tab = "plans";
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private bool EnsureFinance()
    {
        if (_session.CanMutateFinance)
        {
            return true;
        }

        ErrorMessage = "Finance role required for this action.";
        return false;
    }

    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            Item = await _api.GetProductAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Item is null)
            {
                ErrorMessage ??= "Product not found.";
            }
            else
            {
                BindProductFields(Item);
            }
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }

    private void BindProductFields(AdminProductDetailDto item)
    {
        Name = item.Name;
        Description = item.Description;
        PackageId = item.PackageId;
        DocumentationUrl = item.DocumentationUrl;
        IconUrl = item.IconUrl;
        SortOrder = item.SortOrder;
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static IReadOnlyList<string> ParseFeatures(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return [];
        }

        return text
            .Split(['\n', '\r', ',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
    }
}
