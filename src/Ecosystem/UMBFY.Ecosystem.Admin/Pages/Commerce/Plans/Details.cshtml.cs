using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using UMBFY.Ecosystem.Admin.Clients;
using UMBFY.Ecosystem.Admin.Security;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Admin.Pages.Commerce.Plans;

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

    public AdminPlanDetailDto? Item { get; private set; }

    /// <summary>What this plan includes, and what else it could. Null when it could not be read.</summary>
    public AdminPlanBundleDto? Bundle { get; private set; }

    [BindProperty]
    public Guid IncludedPlanId { get; set; }

    public string? ErrorMessage { get; private set; }

    public string? Message { get; private set; }

    [BindProperty]
    public string Currency { get; set; } = "GBP";

    /// <summary>
    /// The price as an operator writes it: 49.00, not 4900. Converted to minor units on submit,
    /// which is what everything below this screen stores.
    /// </summary>
    [BindProperty]
    public decimal Amount { get; set; }

    [BindProperty]
    public string BillingInterval { get; set; } = "Monthly";

    [BindProperty]
    public string? ConfirmText { get; set; }

    [BindProperty]
    public Guid PriceId { get; set; }

    /// <summary>"all" (the whole package) or "selected" (only the ticked features).</summary>
    [BindProperty]
    public string CapabilityMode { get; set; } = "all";

    [BindProperty]
    public List<string> SelectedCapabilities { get; set; } = [];

    /// <summary>Feature keys, one per line, for products whose package publishes no catalogue.</summary>
    [BindProperty]
    public string? CapabilityText { get; set; }

    /// <summary>One "key = number" per line.</summary>
    [BindProperty]
    public string? AllowancesText { get; set; }

    [BindProperty]
    public string PlanName { get; set; } = string.Empty;

    [BindProperty]
    public string? PlanDescription { get; set; }

    [BindProperty]
    public int InstallationLimit { get; set; }

    [BindProperty]
    public string? FeaturesText { get; set; }

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        await LoadAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<IActionResult> OnPostActivateAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.ActivatePlanAsync(Id, cancellationToken).ConfigureAwait(false);
            Message = "Plan activated.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostEditAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            AdminPlanDetailDto? plan = await _api.GetPlanAsync(Id, cancellationToken).ConfigureAwait(false);
            if (plan is null)
            {
                return NotFound();
            }

            bool isFree = string.Equals(plan.BillingType, "Free", StringComparison.OrdinalIgnoreCase);
            if (!isFree && InstallationLimit < 1)
            {
                ErrorMessage = "A plan must cover at least 1 site.";
            }
            else
            {
                await _api.UpdatePlanAsync(
                        Id,
                        new UpdateAdminPlanRequest
                        {
                            Name = PlanName,
                            Description = PlanDescription,
                            InstallationLimit = isFree ? plan.InstallationLimit : InstallationLimit,
                            Features = (FeaturesText ?? string.Empty)
                                .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
                            // Not on this form, so unchanged.
                            TrialDays = plan.TrialDays,
                            EntitlementType = plan.EntitlementType,
                            RequiresManualProvisioning = plan.RequiresManualProvisioning,
                        },
                        cancellationToken)
                    .ConfigureAwait(false);
                Message = "Plan saved.";
            }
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
            await _api.RetirePlanAsync(Id, cancellationToken).ConfigureAwait(false);
            Message = "Plan retired.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAddPriceAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.CreatePriceAsync(
                    Id,
                    new CreateAdminPriceRequest
                    {
                        Currency = Currency.Trim(),
                        AmountMinor = (long)decimal.Round(Amount * 100m, 0, MidpointRounding.AwayFromZero),
                        BillingInterval = BillingInterval.Trim(),
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            Message = "Price created as draft.";
            Amount = 0;
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostPublishPriceAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        if (!string.Equals(ConfirmText?.Trim(), "PUBLISH", StringComparison.Ordinal))
        {
            ErrorMessage = "Type PUBLISH to confirm publishing this price.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            AdminPriceSummaryDto? price = await _api.PublishPriceAsync(PriceId, cancellationToken).ConfigureAwait(false);
            Message = price is null
                ? "Price published."
                : $"Price published ({price.Status}, sync {price.SyncStatus}).";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostRetirePriceAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        if (!string.Equals(ConfirmText?.Trim(), "RETIRE", StringComparison.Ordinal))
        {
            ErrorMessage = "Type RETIRE to confirm retiring this price.";
            await LoadAsync(cancellationToken).ConfigureAwait(false);
            return Page();
        }

        try
        {
            await _api.RetirePriceAsync(PriceId, cancellationToken).ConfigureAwait(false);
            Message = "Price retired.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostSyncPriceAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            AdminPriceSummaryDto? price = await _api.SyncPriceAsync(PriceId, cancellationToken).ConfigureAwait(false);
            Message = price is null
                ? "Price synced."
                : $"Price sync {price.SyncStatus}{(string.IsNullOrWhiteSpace(price.ProviderPriceReference) ? "" : $" · {price.ProviderPriceReference}")}.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostCapabilitiesAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        bool restrict = string.Equals(CapabilityMode, "selected", StringComparison.Ordinal);
        IEnumerable<string> keys = CapabilityText is null
            ? SelectedCapabilities
            : CapabilityText.Split(['\n', '\r', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            await _api.UpdatePlanCapabilitiesAsync(
                    Id,
                    new UpdateAdminPlanCapabilitiesRequest { Restrict = restrict, Capabilities = keys.ToArray() },
                    cancellationToken)
                .ConfigureAwait(false);
            Message = restrict ? "Plan features saved." : "The plan now includes every feature of the product.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostAllowancesAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        List<AdminPlanAllowanceDto> allowances = [];
        foreach (string line in (AllowancesText ?? string.Empty)
                     .Split(['\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length != 2
                || !int.TryParse(parts[1], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int limit))
            {
                ErrorMessage = $"'{line}' is not a limit. Write a key, an equals sign and a number, like content-studio.pages = 5.";
                await LoadAsync(cancellationToken).ConfigureAwait(false);
                return Page();
            }

            allowances.Add(new AdminPlanAllowanceDto { Key = parts[0], Limit = limit });
        }

        try
        {
            await _api.UpdatePlanAllowancesAsync(
                    Id,
                    new UpdateAdminPlanAllowancesRequest { Allowances = allowances },
                    cancellationToken)
                .ConfigureAwait(false);
            Message = allowances.Count == 0 ? "This plan has no limits." : "Limits saved.";
            AllowancesText = null;
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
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

    public async Task<IActionResult> OnPostAddBundleItemAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.AddBundleItemAsync(Id, IncludedPlanId, cancellationToken).ConfigureAwait(false);
            Message = "Added to the bundle.";
        }
        catch (AdminApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        await LoadAsync(cancellationToken).ConfigureAwait(false);
        return Page();
    }

    public async Task<IActionResult> OnPostRemoveBundleItemAsync(CancellationToken cancellationToken)
    {
        if (!EnsureFinance())
        {
            return Page();
        }

        try
        {
            await _api.RemoveBundleItemAsync(Id, IncludedPlanId, cancellationToken).ConfigureAwait(false);
            Message = "Removed from the bundle. Customers who already bought it keep what it gave them.";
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
            Item = await _api.GetPlanAsync(Id, cancellationToken).ConfigureAwait(false);
            if (Item is null)
            {
                ErrorMessage ??= "Plan not found.";
            }

            Bundle = await _api.GetPlanBundleAsync(Id, cancellationToken).ConfigureAwait(false);
        }
        catch (AdminApiException ex)
        {
            ErrorMessage ??= ex.Message;
        }
    }
}
