using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class RefundService : IRefundService
{
    private readonly EcosystemDbContext _db;
    private readonly PaymentProviderFactory _paymentProviders;
    private readonly IAdminAuditService _audit;

    public RefundService(
        EcosystemDbContext db,
        PaymentProviderFactory paymentProviders,
        IAdminAuditService audit)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public async Task<AdminRefundSummaryDto> CreateRefundAsync(
        Guid operatorId,
        string operatorEmail,
        Guid paymentId,
        CreateRefundRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Money.ValidatePositiveAmountMinor(request.AmountMinor);
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            throw new ArgumentException("Reason is required.", nameof(request));
        }

        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        AdminRefundSummaryDto mapped = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            PaymentRecord payment = await _db.PaymentRecords
                .FirstOrDefaultAsync(x => x.Id == paymentId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Payment not found.");

            if (payment.Status != PaymentRecordStatus.Succeeded)
            {
                throw new InvalidOperationException("Only succeeded payments can be refunded.");
            }

            long refundable = payment.AmountMinor - payment.AmountRefundedMinor;
            Money.ValidateRefundable(request.AmountMinor, refundable);

            DateTimeOffset now = DateTimeOffset.UtcNow;
            string reason = request.Reason.Trim();
            if (reason.Length > 512)
            {
                reason = reason[..512];
            }

            var refund = new Refund
            {
                Id = Guid.NewGuid(),
                OrganizationId = payment.OrganizationId,
                PaymentId = payment.Id,
                InvoiceId = payment.InvoiceId,
                Provider = payment.Provider,
                AmountMinor = request.AmountMinor,
                Currency = payment.Currency,
                Reason = reason,
                Status = RefundStatus.Pending,
                RequestedByOperatorId = operatorId,
                RequestedUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Refunds.Add(refund);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            IPaymentProvider provider = _paymentProviders.Resolve();
            if (string.IsNullOrWhiteSpace(payment.ProviderPaymentReference))
            {
                throw new InvalidOperationException("Payment is missing provider reference.");
            }

            try
            {
                ProviderRefundResult providerResult = await provider.CreateRefundAsync(
                        new ProviderRefundRequest
                        {
                            ProviderPaymentReference = payment.ProviderPaymentReference,
                            AmountMinor = request.AmountMinor,
                            Currency = payment.Currency,
                            Reason = reason,
                            IdempotencyKey = refund.Id.ToString("N"),
                        },
                        cancellationToken)
                    .ConfigureAwait(false);

                refund.ProviderRefundReference = providerResult.ProviderRefundReference;
                refund.Status = MapRefundStatus(providerResult.Status);
                if (refund.Status == RefundStatus.Succeeded)
                {
                    refund.CompletedUtc = now;
                    await ApplySucceededRefundAsync(payment, refund, now, cancellationToken).ConfigureAwait(false);
                }
            }
            catch (Exception)
            {
                refund.Status = RefundStatus.Failed;
                refund.UpdatedUtc = now;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                await _audit.WriteAsync(
                        operatorId,
                        operatorEmail,
                        "finance.refund.create",
                        "PaymentRecord",
                        paymentId.ToString(),
                        AdminAuditOutcome.Failed,
                        reason,
                        cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                throw;
            }

            refund.UpdatedUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Map(refund);
        }).ConfigureAwait(false);

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "finance.refund.create",
                "Refund",
                mapped.Id.ToString(),
                AdminAuditOutcome.Succeeded,
                mapped.Reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return mapped;
    }

    public async Task ApplyProviderRefundWebhookAsync(
        PaymentWebhookResult result,
        PaymentProviderKind provider,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(result.ProviderRefundReference)
            && string.IsNullOrWhiteSpace(result.ProviderPaymentReference))
        {
            return;
        }

        Refund? refund = null;
        if (!string.IsNullOrWhiteSpace(result.ProviderRefundReference))
        {
            refund = await _db.Refunds
                .FirstOrDefaultAsync(
                    x => x.Provider == provider
                        && x.ProviderRefundReference == result.ProviderRefundReference,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        PaymentRecord? payment = null;
        if (!string.IsNullOrWhiteSpace(result.ProviderPaymentReference))
        {
            payment = await _db.PaymentRecords
                .FirstOrDefaultAsync(
                    x => x.Provider == provider
                        && x.ProviderPaymentReference == result.ProviderPaymentReference,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        if (refund is null && payment is not null)
        {
            long amount = result.TotalMinor ?? result.AmountPaidMinor ?? 0;
            if (amount <= 0)
            {
                return;
            }

            refund = new Refund
            {
                Id = Guid.NewGuid(),
                OrganizationId = payment.OrganizationId,
                PaymentId = payment.Id,
                InvoiceId = payment.InvoiceId,
                Provider = provider,
                ProviderRefundReference = result.ProviderRefundReference,
                AmountMinor = amount,
                Currency = NormalizeCurrency(result.Currency ?? payment.Currency),
                Reason = "Provider webhook refund",
                Status = RefundStatus.Pending,
                RequestedUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Refunds.Add(refund);
        }

        if (refund is null)
        {
            return;
        }

        payment ??= await _db.PaymentRecords
            .FirstOrDefaultAsync(x => x.Id == refund.PaymentId, cancellationToken)
            .ConfigureAwait(false);

        if (result.InternalEventType == PaymentEventType.RefundFailed)
        {
            refund.Status = RefundStatus.Failed;
            refund.UpdatedUtc = now;
            return;
        }

        if (result.InternalEventType is PaymentEventType.RefundSucceeded or PaymentEventType.RefundCreated)
        {
            if (!string.IsNullOrWhiteSpace(result.ProviderRefundReference))
            {
                refund.ProviderRefundReference = result.ProviderRefundReference;
            }

            if (result.InternalEventType == PaymentEventType.RefundSucceeded
                || string.Equals(result.RawType, "refund.succeeded", StringComparison.OrdinalIgnoreCase))
            {
                if (refund.Status != RefundStatus.Succeeded && payment is not null)
                {
                    refund.Status = RefundStatus.Succeeded;
                    refund.CompletedUtc ??= now;
                    refund.UpdatedUtc = now;
                    await ApplySucceededRefundAsync(payment, refund, now, cancellationToken).ConfigureAwait(false);
                }
            }
            else
            {
                refund.Status = RefundStatus.Pending;
                refund.UpdatedUtc = now;
            }
        }
    }

    private async Task ApplySucceededRefundAsync(
        PaymentRecord payment,
        Refund refund,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        payment.AmountRefundedMinor = Math.Min(
            payment.AmountMinor,
            payment.AmountRefundedMinor + refund.AmountMinor);
        payment.UpdatedUtc = now;

        if (payment.InvoiceId is Guid invoiceId)
        {
            Invoice? invoice = await _db.Invoices
                .FirstOrDefaultAsync(x => x.Id == invoiceId, cancellationToken)
                .ConfigureAwait(false);
            if (invoice is not null)
            {
                invoice.AmountRefundedMinor = Math.Min(
                    invoice.AmountPaidMinor,
                    invoice.AmountRefundedMinor + refund.AmountMinor);
                invoice.Status = invoice.AmountRefundedMinor >= invoice.AmountPaidMinor
                    && invoice.AmountPaidMinor > 0
                    ? InvoiceStatus.Refunded
                    : InvoiceStatus.PartiallyRefunded;
                invoice.UpdatedUtc = now;

                if (invoice.PurchaseId is Guid purchaseId
                    && invoice.Status == InvoiceStatus.Refunded)
                {
                    await RevokePurchaseEntitlementAsync(purchaseId, now, cancellationToken)
                        .ConfigureAwait(false);
                }
            }
        }
    }

    private async Task RevokePurchaseEntitlementAsync(
        Guid purchaseId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Purchase? purchase = await _db.Purchases
            .FirstOrDefaultAsync(x => x.Id == purchaseId, cancellationToken)
            .ConfigureAwait(false);
        if (purchase is null)
        {
            return;
        }

        purchase.Status = PurchaseStatus.Refunded;
        purchase.UpdatedUtc = now;

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Purchase && x.SourceId == purchaseId,
                cancellationToken)
            .ConfigureAwait(false);
        if (entitlement is null)
        {
            return;
        }

        entitlement.Status = EntitlementStatus.Revoked;
        entitlement.UpdatedUtc = now;

        List<License> licenses = await _db.Licenses
            .Where(x => x.EntitlementId == entitlement.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (License license in licenses)
        {
            license.Status = LicenseStatus.Revoked;
            license.UpdatedUtc = now;
        }
    }

    private static RefundStatus MapRefundStatus(string status) =>
        status.Trim().ToLowerInvariant() switch
        {
            "succeeded" or "success" or "complete" or "completed" => RefundStatus.Succeeded,
            "failed" or "failure" => RefundStatus.Failed,
            "canceled" or "cancelled" => RefundStatus.Canceled,
            _ => RefundStatus.Pending,
        };

    private static string NormalizeCurrency(string currency) =>
        string.IsNullOrWhiteSpace(currency) ? "GBP" : currency.Trim().ToUpperInvariant();

    private static AdminRefundSummaryDto Map(Refund refund) =>
        new()
        {
            Id = refund.Id,
            PaymentId = refund.PaymentId,
            InvoiceId = refund.InvoiceId,
            Status = refund.Status.ToString(),
            Currency = refund.Currency,
            AmountMinor = refund.AmountMinor,
            Reason = refund.Reason,
            ProviderRefundReference = refund.ProviderRefundReference,
            RequestedUtc = refund.RequestedUtc,
            CompletedUtc = refund.CompletedUtc,
        };
}
