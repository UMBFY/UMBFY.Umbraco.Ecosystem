using System.Collections.Concurrent;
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
    /// <summary>
    /// Serializes refund creation per payment within a process. SQLite deferred transactions
    /// alone do not reliably prevent concurrent pending reservations on the same payment.
    /// </summary>
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> PaymentGates = new();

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

        string reason = request.Reason.Trim();
        if (reason.Length > 512)
        {
            reason = reason[..512];
        }

        SemaphoreSlim gate = PaymentGates.GetOrAdd(paymentId, static _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await CreateRefundCoreAsync(
                    operatorId,
                    operatorEmail,
                    paymentId,
                    request.AmountMinor,
                    reason,
                    cancellationToken)
                .ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<AdminRefundSummaryDto> CreateRefundCoreAsync(
        Guid operatorId,
        string operatorEmail,
        Guid paymentId,
        long amountMinor,
        string reason,
        CancellationToken cancellationToken)
    {
        // Stable RefundId is chosen once per logical operation (or reused on recovery).
        // It must never be regenerated inside an EF execution-strategy retry delegate.
        Guid refundId = Guid.NewGuid();
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        RefundCommit commit = await strategy.ExecuteAsync(async () =>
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

            if (PerpetualPurchaseCheckout.IsPurchaseLedgerReference(null, payment.ProviderPaymentReference)
                || (payment.Provider == PaymentProviderKind.Stripe && payment.InvoiceId is Guid invoiceId
                    && await _db.Invoices.AsNoTracking().AnyAsync(
                        x => x.Id == invoiceId && x.PurchaseId != null, cancellationToken).ConfigureAwait(false)))
            {
                throw new InvalidOperationException("One-time purchase refunds are not enabled yet.");
            }

            if (string.IsNullOrWhiteSpace(payment.ProviderPaymentReference))
            {
                throw new InvalidOperationException("Payment is missing provider reference.");
            }

            // Resume an incomplete Pending refund for the same operator intent so recovery
            // reuses the same RefundId / provider idempotency key instead of creating another row.
            // Order in memory: SQLite cannot ORDER BY DateTimeOffset server-side.
            List<Refund> pendingMatches = await _db.Refunds
                .Where(x =>
                    x.PaymentId == paymentId
                    && x.Status == RefundStatus.Pending
                    && x.AmountMinor == amountMinor
                    && x.Reason == reason
                    && x.RequestedByOperatorId == operatorId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            Refund? resumable = pendingMatches
                .OrderBy(x => x.CreatedUtc)
                .FirstOrDefault();

            if (resumable is not null)
            {
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new RefundCommit(
                    resumable.Id,
                    payment.Id,
                    payment.ProviderPaymentReference!,
                    resumable.AmountMinor,
                    payment.Currency,
                    reason);
            }

            // Pending rows reserve refundable balance until they succeed or fail.
            long pendingReserved = await _db.Refunds
                .Where(x => x.PaymentId == paymentId && x.Status == RefundStatus.Pending)
                .SumAsync(x => (long?)x.AmountMinor, cancellationToken)
                .ConfigureAwait(false) ?? 0L;
            long refundable = payment.AmountMinor - payment.AmountRefundedMinor - pendingReserved;
            Money.ValidateRefundable(amountMinor, refundable);

            DateTimeOffset now = DateTimeOffset.UtcNow;
            var refund = new Refund
            {
                Id = refundId,
                OrganizationId = payment.OrganizationId,
                PaymentId = payment.Id,
                InvoiceId = payment.InvoiceId,
                Provider = payment.Provider,
                AmountMinor = amountMinor,
                Currency = payment.Currency,
                Reason = reason,
                Status = RefundStatus.Pending,
                RequestedByOperatorId = operatorId,
                RequestedUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Refunds.Add(refund);
            payment.UpdatedUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new RefundCommit(
                refundId,
                payment.Id,
                payment.ProviderPaymentReference!,
                amountMinor,
                payment.Currency,
                reason);
        }).ConfigureAwait(false);

        // External financial side effect — NEVER inside the SQL execution-strategy delegate.
        IPaymentProvider provider = _paymentProviders.Resolve();
        ProviderRefundResult providerResult;
        try
        {
            providerResult = await provider.CreateRefundAsync(
                    new ProviderRefundRequest
                    {
                        ProviderPaymentReference = commit.ProviderPaymentReference,
                        AmountMinor = commit.AmountMinor,
                        Currency = commit.Currency,
                        Reason = commit.Reason,
                        IdempotencyKey = commit.RefundId.ToString("N"),
                    },
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception)
        {
            await MarkRefundFailedAsync(commit.RefundId, cancellationToken).ConfigureAwait(false);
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

        AdminRefundSummaryDto mapped = await strategy.ExecuteAsync(async () =>
            await ReconcileProviderRefundAsync(commit.RefundId, providerResult, cancellationToken)
                .ConfigureAwait(false)).ConfigureAwait(false);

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

    private async Task<AdminRefundSummaryDto> ReconcileProviderRefundAsync(
        Guid refundId,
        ProviderRefundResult providerResult,
        CancellationToken cancellationToken)
    {
        // Prior failed SaveChanges in this scoped DbContext can leave a stale Succeeded graph
        // in the change tracker; always reload the committed Pending row from the database.
        _db.ChangeTracker.Clear();

        await using var transaction = await _db.Database
            .BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken)
            .ConfigureAwait(false);

        Refund refund = await _db.Refunds
            .FirstOrDefaultAsync(x => x.Id == refundId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Refund not found.");

        if (refund.Status == RefundStatus.Succeeded)
        {
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return Map(refund);
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        refund.ProviderRefundReference = providerResult.ProviderRefundReference;
        refund.Status = MapRefundStatus(providerResult.Status);
        refund.UpdatedUtc = now;

        if (refund.Status == RefundStatus.Succeeded)
        {
            refund.CompletedUtc ??= now;
            PaymentRecord payment = await _db.PaymentRecords
                .FirstOrDefaultAsync(x => x.Id == refund.PaymentId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Payment not found.");
            await ApplySucceededRefundAsync(payment, refund, now, cancellationToken).ConfigureAwait(false);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        return Map(refund);
    }

    private async Task MarkRefundFailedAsync(Guid refundId, CancellationToken cancellationToken)
    {
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            Refund? refund = await _db.Refunds
                .FirstOrDefaultAsync(x => x.Id == refundId, cancellationToken)
                .ConfigureAwait(false);
            if (refund is null || refund.Status == RefundStatus.Succeeded)
            {
                return;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            refund.Status = RefundStatus.Failed;
            refund.UpdatedUtc = now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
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

    private readonly record struct RefundCommit(
        Guid RefundId,
        Guid PaymentId,
        string ProviderPaymentReference,
        long AmountMinor,
        string Currency,
        string Reason);
}
