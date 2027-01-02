using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Catalog;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Products;

/// <summary>
/// Puts one sellable thing on the shelf from a single form.
/// </summary>
/// <remarks>
/// The step-by-step screens follow the data model rather than the job: create a product, activate
/// it, add a plan, add a price, activate the plan, publish the price — each step refusing until the
/// one before it is done, and the last one failing outright without a payment provider. This asks
/// only for what cannot be derived, and the API applies the ordering in one unit of work.
/// </remarks>
public class NewModel : PageModel
{
    private readonly IAdminApiClient _api;
    private readonly AdminSession _session;

    public NewModel(IAdminApiClient api, AdminSession session)
    {
        _api = api;
        _session = session;
    }

    public bool CanCreate => _session.CanMutateFinance;

    public AdminQuickSetupResultDto? Created { get; private set; }

    public string? ErrorMessage { get; private set; }

    /// <summary>
    /// The packages a product can license, newest information first from the feed sync.
    /// </summary>
    /// <remarks>
    /// Chosen, not typed. The package id has to equal exactly what an installation reports about
    /// itself, and a product built on a near-miss matches nothing for ever without saying why.
    /// </remarks>
    public IReadOnlyList<AdminCatalogPackageDto> Packages { get; private set; } = [];

    [BindProperty]
    public string ProductName { get; set; } = string.Empty;

    [BindProperty]
    public string? PackageId { get; set; }

    /// <summary>Used only when the picker's "not listed" option is chosen.</summary>
    [BindProperty]
    public string? PackageIdManual { get; set; }

    /// <summary>The value the picker stands for when the package is not on the feed.</summary>
    public const string ManualPackageSentinel = "__other__";

    /// <summary>What was actually chosen: the picked id, or the typed one behind "not listed".</summary>
    private string? ResolvedPackageId =>
        string.Equals(PackageId, ManualPackageSentinel, StringComparison.Ordinal)
            ? PackageIdManual
            : PackageId;

    [BindProperty]
    public string? Description { get; set; }

    [BindProperty]
    public string PlanName { get; set; } = "Pro";

    [BindProperty]
    public int InstallationLimit { get; set; } = 1;

    /// <summary>"online" or "invoiced" — the only two things an operator has to decide here.</summary>
    [BindProperty]
    public string SellingMode { get; set; } = "invoiced";

    /// <summary>Major units, as an operator thinks of money. Converted to minor units on submit.</summary>
    [BindProperty]
    public decimal Amount { get; set; }

    [BindProperty]
    public string Currency { get; set; } = "GBP";

    [BindProperty]
    public string BillingInterval { get; set; } = "Monthly";

    [BindProperty]
    public int TrialDays { get; set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadPackagesAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    private async Task LoadPackagesAsync(CancellationToken cancellationToken)
    {
        try
        {
            Packages = await _api.ListCatalogPackagesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException)
        {
            // The picker is a convenience. If the list cannot be read the form still works, because
            // the field falls back to being typed.
            Packages = [];
        }
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!CanCreate)
        {
            return Forbid();
        }

        bool invoiced = !string.Equals(SellingMode, "online", StringComparison.OrdinalIgnoreCase);

        if (string.IsNullOrWhiteSpace(ProductName) || string.IsNullOrWhiteSpace(PlanName))
        {
            ErrorMessage = "Give the product and the plan a name.";
            await LoadPackagesAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        if (string.Equals(PackageId, ManualPackageSentinel, StringComparison.Ordinal)
            && string.IsNullOrWhiteSpace(PackageIdManual))
        {
            ErrorMessage = "Type the package id, or choose one from the list.";
            await LoadPackagesAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        if (!invoiced && Amount <= 0)
        {
            ErrorMessage = "Enter a price above zero, or choose \"Invoiced or internal\".";
            await LoadPackagesAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            Created = await _api
                .QuickSetupProductAsync(
                    new AdminQuickSetupProductRequest
                    {
                        ProductName = ProductName.Trim(),
                        PackageId = string.IsNullOrWhiteSpace(ResolvedPackageId) ? null : ResolvedPackageId.Trim(),
                        Description = string.IsNullOrWhiteSpace(Description) ? null : Description.Trim(),
                        PlanName = PlanName.Trim(),
                        InstallationLimit = InstallationLimit,
                        InvoicedOrInternal = invoiced,
                        // Minor units are the storage unit everywhere below this screen; the operator
                        // types pounds. Rounding away from zero matches how a price list is written.
                        AmountMinor = invoiced ? 0 : (long)decimal.Round(Amount * 100m, 0, MidpointRounding.AwayFromZero),
                        Currency = invoiced ? null : Currency.Trim(),
                        BillingInterval = invoiced ? null : BillingInterval.Trim(),
                        TrialDays = TrialDays,
                        // This form creates a whole-package paid plan; Inqivo represents Pro
                        // with explicit keys, not the legacy unrestricted null value.
                        Capabilities = PackageCapabilityCatalog.RequiresExplicitCapabilities(ResolvedPackageId)
                            ? PackageCapabilityCatalog.For(ResolvedPackageId).Where(c => !c.Core).Select(c => c.Key).ToArray()
                            : null,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadPackagesAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }
}
