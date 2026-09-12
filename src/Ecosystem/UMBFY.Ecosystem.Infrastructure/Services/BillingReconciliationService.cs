using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class BillingReconciliationService : IBillingReconciliationService
{
    private readonly EcosystemDbContext _db;
    private readonly PaymentProviderFactory _paymentProviders;
    private readonly IDunningService _dunning;

    public BillingReconciliationService(
        EcosystemDbContext db,
        PaymentProviderFactory paymentProviders,
        IDunningService dunning)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
        _dunning = dunning ?? throw new ArgumentNullException(nameof(dunning));
    }

    public async Task<BillingReconciliationReportDto> ReconcileAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var findings = new List<string>();
        int inspectedInvoices = 0;
        int inspectedPayments = 0;
        int inspectedDunning = 0;
        int drift = 0;
        int repaired = 0;

        IPaymentProvider provider = _paymentProviders.Resolve();

        List<Invoice> paidInvoices = await _db.Invoices
            .Where(x => x.Status == InvoiceStatus.Paid && x.ProviderInvoiceReference != null)
            .Take(100)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        inspectedInvoices = paidInvoices.Count;

        foreach (Invoice invoice in paidInvoices)
        {
            try
            {
                ProviderInvoiceDto? remote = await provider
                    .GetInvoiceAsync(invoice.ProviderInvoiceReference!, cancellationToken)
                    .ConfigureAwait(false);
                if (remote is null)
                {
                    continue;
                }

                string remoteStatus = remote.Status.Trim().ToLowerInvariant();
                if (remoteStatus is "open" or "draft" or "uncollectible")
                {
                    drift++;
                    findings.Add(
                        $"Invoice {invoice.Id} paid locally but provider status is '{remote.Status}'.");
                }
            }
            catch (NotSupportedException)
            {
                break;
            }
            catch (Exception ex)
            {
                findings.Add($"Invoice {invoice.Id} provider lookup failed: {ex.Message}");
            }
        }

        List<Refund> pendingRefunds = await _db.Refunds
            .Where(x => x.Status == RefundStatus.Pending && x.ProviderRefundReference != null)
            .Take(50)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        inspectedPayments = pendingRefunds.Count;

        foreach (Refund refund in pendingRefunds)
        {
            // Safe repair: if provider already succeeded and local still pending, mark succeeded.
            // Test provider stores refunds; Stripe would need GET — treat missing as no-op.
            PaymentRecord? payment = await _db.PaymentRecords
                .FirstOrDefaultAsync(x => x.Id == refund.PaymentId, cancellationToken)
                .ConfigureAwait(false);
            if (payment is null || string.IsNullOrWhiteSpace(payment.ProviderPaymentReference))
            {
                continue;
            }

            try
            {
                // Heuristic repair via provider refund create idempotency is unsafe; instead,
                // if AmountRefundedMinor already includes this refund amount, mark succeeded.
                if (payment.AmountRefundedMinor >= refund.AmountMinor)
                {
                    refund.Status = RefundStatus.Succeeded;
                    refund.CompletedUtc ??= now;
                    refund.UpdatedUtc = now;
                    repaired++;
                    findings.Add($"Refund {refund.Id} marked succeeded (payment already reflects refund).");
                }
                else
                {
                    drift++;
                    findings.Add($"Refund {refund.Id} still pending locally.");
                }
            }
            catch (Exception ex)
            {
                findings.Add($"Refund {refund.Id} repair check failed: {ex.Message}");
            }
        }

        List<DunningCase> openDunning = await _db.DunningCases
            .Where(x => x.Status == DunningCaseStatus.Open
                || x.Status == DunningCaseStatus.Retrying
                || x.Status == DunningCaseStatus.Grace
                || x.Status == DunningCaseStatus.Exhausted)
            .Take(200)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        inspectedDunning = openDunning.Count;

        foreach (DunningCase dunning in openDunning)
        {
            Entitlement? entitlement = await _db.Entitlements
                .FirstOrDefaultAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription
                        && x.SourceId == dunning.SubscriptionId,
                    cancellationToken)
                .ConfigureAwait(false);

            if (dunning.Status is DunningCaseStatus.Open or DunningCaseStatus.Retrying or DunningCaseStatus.Grace
                && entitlement is { Status: EntitlementStatus.Active })
            {
                drift++;
                findings.Add(
                    $"Dunning {dunning.Id} open but entitlement is Active (subscription {dunning.SubscriptionId}).");
            }

            if (dunning.Status == DunningCaseStatus.Exhausted
                && entitlement is { Status: EntitlementStatus.Active or EntitlementStatus.Grace })
            {
                entitlement.Status = EntitlementStatus.Suspended;
                entitlement.UpdatedUtc = now;
                repaired++;
                findings.Add($"Repaired entitlement suspension for dunning {dunning.Id}.");
            }
        }

        await _dunning.ExhaustGraceAsync(now, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new BillingReconciliationReportDto
        {
            InspectedInvoices = inspectedInvoices,
            InspectedPayments = inspectedPayments,
            InspectedDunningCases = inspectedDunning,
            DriftCount = drift,
            RepairedCount = repaired,
            Findings = findings,
        };
    }
}
