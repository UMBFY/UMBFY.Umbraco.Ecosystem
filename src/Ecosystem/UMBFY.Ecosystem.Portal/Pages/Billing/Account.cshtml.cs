using Microsoft.AspNetCore.Mvc;
using UMBFY.Ecosystem.Portal.Clients;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Pages.Billing;

public class AccountModel : PortalPageModel
{
    private readonly IBillingClient _billing;

    public AccountModel(PortalSession session, IOrganizationClient organizations, IBillingClient billing)
        : base(session, organizations)
    {
        _billing = billing;
    }

    [BindProperty]
    public string? LegalName { get; set; }

    [BindProperty]
    public string? BillingEmail { get; set; }

    [BindProperty]
    public string? AddressLine1 { get; set; }

    [BindProperty]
    public string? AddressLine2 { get; set; }

    [BindProperty]
    public string? City { get; set; }

    [BindProperty]
    public string? Region { get; set; }

    [BindProperty]
    public string? PostalCode { get; set; }

    [BindProperty]
    public string? CountryCode { get; set; }

    [BindProperty]
    public string? TaxId { get; set; }

    [BindProperty]
    public string? TaxRegistrationType { get; set; }

    [BindProperty]
    public bool TaxExempt { get; set; }

    public string TaxVerificationStatus { get; private set; } = "Unverified";

    public string? Banner { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        if (HasError)
        {
            return Page();
        }

        try
        {
            PortalBillingAccountDto? account = await _billing
                .GetAccountAsync(OrganizationId, cancellationToken)
                .ConfigureAwait(false);
            if (account is not null)
            {
                Apply(account);
            }
        }
        catch (PortalApiException ex)
        {
            return HandleApiException(ex) ?? Page();
        }

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        IActionResult? gate = await EnsureOrganizationAsync(cancellationToken).ConfigureAwait(false);
        if (gate is not null)
        {
            return gate;
        }

        try
        {
            PortalBillingAccountDto? updated = await _billing.UpdateAccountAsync(
                    OrganizationId,
                    new
                    {
                        legalName = LegalName,
                        billingEmail = BillingEmail,
                        addressLine1 = AddressLine1,
                        addressLine2 = AddressLine2,
                        city = City,
                        region = Region,
                        postalCode = PostalCode,
                        countryCode = CountryCode,
                        taxId = TaxId,
                        taxRegistrationType = TaxRegistrationType,
                        taxExempt = TaxExempt,
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (updated is not null)
            {
                Apply(updated);
                Banner = "Billing account saved.";
            }
        }
        catch (PortalApiException ex)
        {
            ErrorMessage = ex.Message;
        }

        return Page();
    }

    private void Apply(PortalBillingAccountDto account)
    {
        LegalName = account.LegalName;
        BillingEmail = account.BillingEmail;
        AddressLine1 = account.AddressLine1;
        AddressLine2 = account.AddressLine2;
        City = account.City;
        Region = account.Region;
        PostalCode = account.PostalCode;
        CountryCode = account.CountryCode;
        TaxId = account.TaxId;
        TaxRegistrationType = account.TaxRegistrationType;
        TaxExempt = account.TaxExempt;
        TaxVerificationStatus = account.TaxVerificationStatus;
    }
}
