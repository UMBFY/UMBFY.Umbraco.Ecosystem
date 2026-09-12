using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalBillingService : IPortalBillingService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly IBillingAccountService _billingAccounts;
    private readonly PaymentProviderFactory _paymentProviders;
    private readonly EcosystemCommerceOptions _options;
    private readonly IHostEnvironment _environment;

    public PortalBillingService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        IBillingAccountService billingAccounts,
        PaymentProviderFactory paymentProviders,
        IOptions<EcosystemCommerceOptions> options,
        IHostEnvironment environment)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _billingAccounts = billingAccounts ?? throw new ArgumentNullException(nameof(billingAccounts));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public async Task<PortalBillingOverviewDto> GetOverviewAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        await EnsureMemberAsync(userId, organizationId, cancellationToken).ConfigureAwait(false);

        OrgSubscription? subscription = (await _db.OrgSubscriptions.AsNoTracking()
                .Where(x => x.OrganizationId == organizationId
                    && x.Status != SubscriptionStatus.Canceled
                    && x.Status != SubscriptionStatus.Expired)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.UpdatedUtc)
            .FirstOrDefault();

        Product? product = null;
        ProductPlan? plan = null;
        ProductPrice? price = null;
        ProductPlan? pendingPlan = null;
        if (subscription is not null)
        {
            product = await _db.Products.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subscription.ProductId, cancellationToken)
                .ConfigureAwait(false);
            plan = await _db.ProductPlans.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subscription.PlanId, cancellationToken)
                .ConfigureAwait(false);
            price = await _db.ProductPrices.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subscription.PriceId, cancellationToken)
                .ConfigureAwait(false);
            if (subscription.PendingPlanId is Guid pendingPlanId)
            {
                pendingPlan = await _db.ProductPlans.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.Id == pendingPlanId, cancellationToken)
                    .ConfigureAwait(false);
            }
        }

        BillingAccountDto account = await _billingAccounts.GetOrCreateAsync(organizationId, cancellationToken)
            .ConfigureAwait(false);

        DunningCase? dunning = subscription is null
            ? null
            : (await _db.DunningCases.AsNoTracking()
                    .Where(x => x.SubscriptionId == subscription.Id
                        && (x.Status == DunningCaseStatus.Open
                            || x.Status == DunningCaseStatus.Retrying
                            || x.Status == DunningCaseStatus.Grace
                            || x.Status == DunningCaseStatus.Exhausted))
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .OrderByDescending(x => x.CreatedUtc)
                .FirstOrDefault();

        bool limitConflict = false;
        if (subscription is not null)
        {
            int assignmentCount = await _db.EntitlementAssignments.AsNoTracking()
                .CountAsync(
                    x => _db.Entitlements.Any(e =>
                        e.Id == x.EntitlementId
                        && e.SourceType == EntitlementSourceType.Subscription
                        && e.SourceId == subscription.Id),
                    cancellationToken)
                .ConfigureAwait(false);

            int effectiveLimit = pendingPlan?.InstallationLimit ?? plan?.InstallationLimit ?? int.MaxValue;
            limitConflict = assignmentCount > effectiveLimit;
        }

        return new PortalBillingOverviewDto
        {
            SubscriptionId = subscription?.Id,
            SubscriptionStatus = subscription?.Status.ToString(),
            ProductName = product?.Name,
            PlanName = plan?.Name,
            NextBillingUtc = subscription?.CurrentPeriodEndUtc,
            CurrentAmountMinor = price?.AmountMinor,
            Currency = price?.Currency,
            PaymentStatus = dunning is null ? "Current" : dunning.Status.ToString(),
            BillingEmail = account.BillingEmail,
            TaxId = account.TaxId,
            TaxRegistrationType = account.TaxRegistrationType,
            CountryCode = account.CountryCode,
            CancelsOnUtc = subscription?.CancelRequestedUtc is not null
                ? subscription.EffectiveEndUtc ?? subscription.CurrentPeriodEndUtc
                : null,
            PendingPlanName = pendingPlan?.Name,
            PendingChangeEffectiveUtc = subscription?.PendingChangeEffectiveUtc,
            InstallationLimitConflict = limitConflict,
            DunningStatus = dunning?.Status.ToString(),
            GraceEndsUtc = dunning?.GraceEndsUtc,
        };
    }

    public async Task<IReadOnlyList<PortalInvoiceSummaryDto>> ListInvoicesAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        await EnsureMemberAsync(userId, organizationId, cancellationToken).ConfigureAwait(false);

        List<Invoice> invoices = (await _db.Invoices.AsNoTracking()
                .Where(x => x.OrganizationId == organizationId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.IssuedUtc ?? x.CreatedUtc)
            .Take(100)
            .ToList();

        var productNames = new Dictionary<Guid, string>();
        foreach (Guid subscriptionId in invoices.Where(x => x.SubscriptionId.HasValue).Select(x => x.SubscriptionId!.Value).Distinct())
        {
            OrgSubscription? sub = await _db.OrgSubscriptions.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
                .ConfigureAwait(false);
            if (sub is null)
            {
                continue;
            }

            Product? product = await _db.Products.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == sub.ProductId, cancellationToken)
                .ConfigureAwait(false);
            if (product is not null)
            {
                productNames[subscriptionId] = product.Name;
            }
        }

        return invoices.Select(invoice => new PortalInvoiceSummaryDto
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            Status = invoice.Status.ToString(),
            Currency = invoice.Currency,
            TotalMinor = invoice.TotalMinor,
            IssuedUtc = invoice.IssuedUtc,
            HostedInvoiceUrl = BillingUrlGuard.Sanitize(invoice.HostedInvoiceUrl, _options, _environment),
            ReceiptUrl = BillingUrlGuard.Sanitize(invoice.ReceiptUrl, _options, _environment),
            ProductName = invoice.SubscriptionId is Guid sid && productNames.TryGetValue(sid, out string? name)
                ? name
                : null,
        }).ToList();
    }

    public async Task<PortalInvoiceDetailDto?> GetInvoiceAsync(
        Guid userId,
        Guid organizationId,
        Guid invoiceId,
        CancellationToken cancellationToken = default)
    {
        await EnsureMemberAsync(userId, organizationId, cancellationToken).ConfigureAwait(false);

        Invoice? invoice = await _db.Invoices.AsNoTracking()
            .Include(x => x.Lines)
            .FirstOrDefaultAsync(x => x.Id == invoiceId && x.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (invoice is null)
        {
            return null;
        }

        
        List<CreditNote> creditNotes = (await _db.CreditNotes.AsNoTracking()
                .Where(x => x.InvoiceId == invoiceId && x.OrganizationId == organizationId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.CreatedUtc)
            .ToList();

return new PortalInvoiceDetailDto
        {
            Id = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            Status = invoice.Status.ToString(),
            Currency = invoice.Currency,
            SubtotalMinor = invoice.SubtotalMinor,
            TaxMinor = invoice.TaxMinor,
            DiscountMinor = invoice.DiscountMinor,
            TotalMinor = invoice.TotalMinor,
            AmountPaidMinor = invoice.AmountPaidMinor,
            AmountDueMinor = invoice.AmountDueMinor,
            AmountRefundedMinor = invoice.AmountRefundedMinor,
            TaxInclusive = invoice.TaxInclusive,
            TaxJurisdiction = invoice.TaxJurisdiction,
            IssuedUtc = invoice.IssuedUtc,
            PaidUtc = invoice.PaidUtc,
            HostedInvoiceUrl = BillingUrlGuard.Sanitize(invoice.HostedInvoiceUrl, _options, _environment),
            ReceiptUrl = BillingUrlGuard.Sanitize(invoice.ReceiptUrl, _options, _environment),
            Lines = invoice.Lines.Select(line => new PortalInvoiceLineDto
            {
                Description = line.Description,
                Quantity = line.Quantity,
                UnitAmountMinor = line.UnitAmountMinor,
                TaxMinor = line.TaxMinor,
                TotalMinor = line.TotalMinor,
                PeriodStartUtc = line.PeriodStartUtc,
                PeriodEndUtc = line.PeriodEndUtc,
            }).ToList(),
            CreditNotes = creditNotes.Select(note => new CreditNoteSummaryDto
            {
                Id = note.Id,
                InvoiceId = note.InvoiceId,
                OrganizationId = note.OrganizationId,
                Status = note.Status.ToString(),
                Currency = note.Currency,
                AmountMinor = note.AmountMinor,
                Reason = note.Reason,
                ProviderCreditNoteReference = note.ProviderCreditNoteReference,
                CreatedUtc = note.CreatedUtc,
            }).ToList(),
        };
    }

    public async Task<BillingAccountDto> GetAccountAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        await EnsureMemberAsync(userId, organizationId, cancellationToken).ConfigureAwait(false);
        return await _billingAccounts.GetOrCreateAsync(organizationId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<BillingAccountDto> UpdateAccountAsync(
        Guid userId,
        Guid organizationId,
        UpdateBillingAccountRequest request,
        CancellationToken cancellationToken = default) =>
        await _billingAccounts.UpdateAsync(userId, organizationId, request, cancellationToken)
            .ConfigureAwait(false);

    public async Task<ProviderPaymentMethodSessionResult> CreatePaymentMethodSessionAsync(
        Guid userId,
        Guid organizationId,
        string returnUrl,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(
                    userId,
                    organizationId,
                    OrganizationMembershipRole.Admin,
                    cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Owner or Admin role required.");
        }

        OrgSubscription? subscription = (await _db.OrgSubscriptions.AsNoTracking()
                .Where(x => x.OrganizationId == organizationId
                    && x.ProviderCustomerReference != null)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderByDescending(x => x.UpdatedUtc)
            .FirstOrDefault();

        string customerRef = subscription?.ProviderCustomerReference
            ?? $"cus_org_{organizationId:N}";

        IPaymentProvider provider = _paymentProviders.Resolve();
        return await provider.CreatePaymentMethodUpdateSessionAsync(customerRef, returnUrl, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task EnsureMemberAsync(Guid userId, Guid organizationId, CancellationToken cancellationToken)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }
    }
}
