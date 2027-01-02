using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Read-only, bounded purchase projections. No provider requests or entitlement mutations.</summary>
public sealed class PurchaseReadService(
    EcosystemDbContext db, IPortalAuthorizationService authorization, PaymentProviderFactory providers) : IPurchaseReadService
{
    public async Task<PurchasePageDto?> ListByOrganizationAsync(Guid userId, Guid organizationId,
        int skip, int take, CancellationToken cancellationToken = default)
    {
        if (!await authorization.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
            .ConfigureAwait(false))
        {
            return null;
        }

        return await ListAsync(organizationId, skip, take, cancellationToken).ConfigureAwait(false);
    }

    public async Task<PurchaseDetailDto?> GetByOrganizationAsync(Guid userId, Guid organizationId,
        Guid purchaseId, CancellationToken cancellationToken = default)
    {
        if (!await authorization.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
            .ConfigureAwait(false))
        {
            return null;
        }

        return (await GetAsync(organizationId, purchaseId, includeFinanceTarget: false, cancellationToken)
            .ConfigureAwait(false))?.Detail;
    }

    public Task<PurchasePageDto> ListForFinanceAsync(int skip, int take, CancellationToken cancellationToken = default) =>
        ListAsync(null, skip, take, cancellationToken);

    public Task<AdminPurchaseDetailDto?> GetForFinanceAsync(Guid purchaseId, CancellationToken cancellationToken = default) =>
        GetAsync(null, purchaseId, includeFinanceTarget: true, cancellationToken);

    private IQueryable<PurchaseRow> Query(Guid? organizationId) =>
        from purchase in db.Purchases.AsNoTracking()
        join organization in db.Organizations.AsNoTracking() on purchase.OrganizationId equals organization.Id
        join product in db.Products.AsNoTracking() on purchase.ProductId equals product.Id
        join plan in db.ProductPlans.AsNoTracking() on purchase.PlanId equals plan.Id
        where (organizationId == null || purchase.OrganizationId == organizationId)
            && plan.ProductId == purchase.ProductId
        select new PurchaseRow
        {
            Purchase = purchase, OrganizationName = organization.Name,
            ProductName = product.Name, PlanName = plan.Name,
        };

    private async Task<PurchasePageDto> ListAsync(Guid? organizationId, int skip, int take,
        CancellationToken cancellationToken)
    {
        take = Math.Clamp(take, 1, 100);
        skip = Math.Clamp(skip, 0, 10000);
        // Stable database-side paging across SQL Server and SQLite (SQLite cannot order DateTimeOffset).
        // IDs, not transaction dates, determine page boundaries.
        List<PurchaseRow> rows = await Query(organizationId).OrderBy(x => x.Purchase.Id)
            .Skip(skip).Take(take + 1).ToListAsync(cancellationToken).ConfigureAwait(false);
        return new PurchasePageDto
        {
            Items = rows.Take(take).Select(MapOverview).ToList(),
            HasMore = skip + take <= 10000 && rows.Count > take,
        };
    }

    private async Task<AdminPurchaseDetailDto?> GetAsync(Guid? organizationId, Guid purchaseId,
        bool includeFinanceTarget, CancellationToken cancellationToken)
    {
        PurchaseRow? row = await Query(organizationId).FirstOrDefaultAsync(
            x => x.Purchase.Id == purchaseId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        Purchase purchase = row.Purchase;
        string reference = PerpetualPurchaseCheckout.Reference(purchase.Id);
        var checkouts = await db.CheckoutSessions.AsNoTracking().Where(x => x.ClientReference == reference
            && x.OrganizationId == purchase.OrganizationId && x.ProductId == purchase.ProductId
            && x.PlanId == purchase.PlanId && x.PriceId == purchase.PriceId && x.Provider == purchase.Provider)
            .Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
        CheckoutSession? checkout = checkouts.Count == 1 ? checkouts[0] : null;
        string checkoutStatus = checkout is null ? "Unknown"
            : checkout.Status == "Pending" && checkout.ExpiresUtc <= DateTimeOffset.UtcNow ? "Expired"
            : checkout.Status == "Completed" ? "Completed" : checkout.Status == "Pending" ? "Pending" : "Unknown";

        var invoices = await db.Invoices.AsNoTracking().Where(x => x.PurchaseId == purchase.Id
            && x.OrganizationId == purchase.OrganizationId && x.Provider == purchase.Provider
            && x.SubscriptionId == null).Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
        Invoice? invoice = invoices.Count == 1 ? invoices[0] : null;
        PaymentRecord? payment = null;
        if (invoice is not null && !string.IsNullOrWhiteSpace(purchase.ProviderReference))
        {
            var payments = await db.PaymentRecords.AsNoTracking().Where(x => x.InvoiceId == invoice.Id
                && x.OrganizationId == purchase.OrganizationId && x.Provider == purchase.Provider
                && x.SubscriptionId == null && x.ProviderPaymentReference == purchase.ProviderReference)
                .Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
            if (payments.Count == 1)
            {
                payment = payments[0];
            }
        }

        var grants = await db.Entitlements.AsNoTracking().Where(x => x.SourceType == EntitlementSourceType.Purchase
            && x.SourceId == purchase.Id && x.OrganizationId == purchase.OrganizationId
            && x.ProductId == purchase.ProductId && x.PlanId == purchase.PlanId && x.ParentEntitlementId == null)
            .Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
        Entitlement? grant = grants.Count == 1 ? grants[0] : null;

        bool verified = invoice is not null && payment is not null && checkout?.Status == "Completed"
            && purchase.PurchasedUtc is not null && payment.PaidUtc is not null
            && payment.Status == PaymentRecordStatus.Succeeded && payment.AmountMinor > 0
            && payment.AmountMinor == invoice.AmountPaidMinor
            && string.Equals(payment.Currency, invoice.Currency, StringComparison.OrdinalIgnoreCase)
            && ((purchase.Status == PurchaseStatus.Completed && invoice.Status == InvoiceStatus.Paid
                    && payment.AmountRefundedMinor == 0 && invoice.AmountRefundedMinor == 0)
                || (purchase.Status == PurchaseStatus.Refunded && invoice.Status == InvoiceStatus.Refunded
                    && payment.AmountRefundedMinor == payment.AmountMinor
                    && invoice.AmountRefundedMinor == invoice.AmountPaidMinor));

        List<License> licenseRows = [];
        Dictionary<Guid, string?> siteNames = new();
        if (grant is not null)
        {
            licenseRows = await db.Licenses.AsNoTracking().Where(x => x.EntitlementId == grant.Id
                && x.OrganizationId == purchase.OrganizationId && x.ProductId == purchase.ProductId
                && x.PlanId == purchase.PlanId).OrderBy(x => x.Id).Take(101)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            Guid[] sites = licenseRows.Where(x => x.InstallationId.HasValue)
                .Select(x => x.InstallationId!.Value).Distinct().ToArray();
            if (sites.Length > 0)
            {
                siteNames = await db.Installations.AsNoTracking()
                    .Where(x => x.OrganizationId == purchase.OrganizationId && sites.Contains(x.Id))
                    .ToDictionaryAsync(x => x.Id, x => x.DisplayName, cancellationToken).ConfigureAwait(false);
            }
        }

        List<Refund> refundRows = [];
        bool hasReservedRefund = false;
        if (verified && payment is not null && invoice is not null)
        {
            var refunds = db.Refunds.AsNoTracking().Where(x => x.PaymentId == payment.Id
                && x.InvoiceId == invoice.Id && x.OrganizationId == purchase.OrganizationId
                && x.Provider == purchase.Provider);
            refundRows = await refunds.OrderBy(x => x.Id).Take(101)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            if (includeFinanceTarget)
            {
                hasReservedRefund = await refunds.AnyAsync(x => x.Status == RefundStatus.Pending
                    || x.Status == RefundStatus.Succeeded, cancellationToken).ConfigureAwait(false);
            }
        }

        // A pending/expired checkout is not a failed payment and a stored ledger is not a new provider check.
        string verification = verified ? "VerifiedLedger"
            : (purchase.Status is PurchaseStatus.Pending or PurchaseStatus.Failed) && invoices.Count == 0
                ? "NotRecorded" : "NeedsReview";
        bool allowRefund = includeFinanceTarget && verified && !hasReservedRefund
            && purchase.Status == PurchaseStatus.Completed && grant is not null
            && payment is not null && ProviderSupportsRefund(purchase);
        return new AdminPurchaseDetailDto
        {
            Detail = new PurchaseDetailDto
            {
                Purchase = MapOverview(row),
                CheckoutStatus = checkoutStatus,
                CheckoutExpiresUtc = checkout?.ExpiresUtc,
                PaymentVerification = verification,
                InvoiceId = verified ? invoice?.Id : null,
                Currency = verified ? payment?.Currency : null,
                PaidMinor = verified ? payment?.AmountMinor : null,
                RefundedMinor = verified ? payment?.AmountRefundedMinor : null,
                EntitlementId = grant?.Id,
                EntitlementStatus = grant?.Status.ToString(),
                Licenses = licenseRows.Take(100).Select(x =>
                {
                    Guid? siteId = x.InstallationId is Guid site && siteNames.ContainsKey(site) ? site : null;
                    return new PurchaseLicenseDto
                    {
                        Id = x.Id,
                        InstallationId = siteId,
                        InstallationName = siteId is Guid id ? siteNames[id] : null,
                        Status = grant?.Status == EntitlementStatus.Revoked ? LicenseStatus.Revoked.ToString() : x.Status.ToString(),
                    };
                }).ToList(),
                HasMoreLicenses = licenseRows.Count > 100,
                Refunds = refundRows.Take(100).OrderByDescending(x => x.RequestedUtc).Select(x => new PurchaseRefundHistoryDto
                {
                    Status = x.Status.ToString(), AmountMinor = x.AmountMinor, Currency = x.Currency,
                    RequestedUtc = x.RequestedUtc, CompletedUtc = x.CompletedUtc,
                }).ToList(),
                HasMoreRefunds = refundRows.Count > 100,
            },
            RefundPaymentId = allowRefund ? payment?.Id : null,
            FullRefundAmountMinor = allowRefund ? payment?.AmountMinor : null,
        };
    }

    private bool ProviderSupportsRefund(Purchase purchase) =>
        (purchase.Provider == PaymentProviderKind.Test && providers.Resolve() is TestPaymentProvider
            && PerpetualPurchaseCheckout.IsPurchaseLedgerReference(null, purchase.ProviderReference))
        || (purchase.Provider == PaymentProviderKind.Stripe
            && providers.Resolve() is StripePaymentProvider { SupportsSandboxPurchases: true });

    private static PurchaseOverviewDto MapOverview(PurchaseRow row) => new()
    {
        Id = row.Purchase.Id,
        OrganizationId = row.Purchase.OrganizationId,
        OrganizationName = row.OrganizationName,
        ProductName = row.ProductName,
        PlanName = row.PlanName,
        Status = row.Purchase.Status.ToString(),
        CreatedUtc = row.Purchase.CreatedUtc,
        PurchasedUtc = row.Purchase.PurchasedUtc,
    };

    private sealed class PurchaseRow
    {
        public required Purchase Purchase { get; init; }
        public required string OrganizationName { get; init; }
        public required string ProductName { get; init; }
        public required string PlanName { get; init; }
    }
}
