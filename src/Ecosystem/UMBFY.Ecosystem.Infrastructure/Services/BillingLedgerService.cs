using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class BillingLedgerService : IBillingLedgerService
{
    private readonly EcosystemDbContext _db;
    private readonly EcosystemCommerceOptions _options;
    private readonly IHostEnvironment _environment;

    public BillingLedgerService(
        EcosystemDbContext db,
        IOptions<EcosystemCommerceOptions> options,
        IHostEnvironment environment)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public async Task ApplyWebhookAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(result);

        switch (result.InternalEventType)
        {
            case PaymentEventType.InvoiceCreated:
            case PaymentEventType.InvoiceFinalized:
            case PaymentEventType.InvoicePaid:
            case PaymentEventType.InvoicePaymentFailed:
            case PaymentEventType.InvoiceVoided:
            case PaymentEventType.PaymentSucceeded:
            case PaymentEventType.PaymentFailed:
                await UpsertInvoiceAndPaymentAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                break;
            case PaymentEventType.RefundCreated:
            case PaymentEventType.RefundSucceeded:
            case PaymentEventType.RefundFailed:
                await UpsertRefundAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                break;
            case PaymentEventType.CreditNoteCreated:
                await UpsertCreditNoteAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                break;
        }
    }

    private async Task UpsertInvoiceAndPaymentAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(result.ProviderInvoiceReference)
            && string.IsNullOrWhiteSpace(result.ProviderPaymentReference))
        {
            return;
        }

        Guid? organizationId = result.OrganizationId;
        Guid? subscriptionId = result.OrgSubscriptionId;

        if (organizationId is null && subscriptionId is Guid sid)
        {
            organizationId = await _db.OrgSubscriptions.AsNoTracking()
                .Where(x => x.Id == sid)
                .Select(x => (Guid?)x.OrganizationId)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (organizationId is null && !string.IsNullOrWhiteSpace(result.ProviderSubscriptionReference))
        {
            var sub = await _db.OrgSubscriptions.AsNoTracking()
                .FirstOrDefaultAsync(
                    x => x.ProviderSubscriptionReference == result.ProviderSubscriptionReference,
                    cancellationToken)
                .ConfigureAwait(false);
            if (sub is not null)
            {
                organizationId = sub.OrganizationId;
                subscriptionId ??= sub.Id;
            }
        }

        if (organizationId is null)
        {
            return;
        }

        Invoice? invoice = null;
        if (!string.IsNullOrWhiteSpace(result.ProviderInvoiceReference))
        {
            invoice = await _db.Invoices
                .Include(x => x.Lines)
                .FirstOrDefaultAsync(
                    x => x.Provider == providerKind
                        && x.ProviderInvoiceReference == result.ProviderInvoiceReference,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        string currency = (result.Currency ?? invoice?.Currency ?? "GBP").ToUpperInvariant();
        long subtotal = result.SubtotalMinor ?? invoice?.SubtotalMinor ?? 0;
        long tax = result.TaxMinor ?? invoice?.TaxMinor ?? 0;
        long discount = result.DiscountMinor ?? invoice?.DiscountMinor ?? 0;
        long total = result.TotalMinor ?? invoice?.TotalMinor ?? (subtotal + tax - discount);
        long amountPaid = result.AmountPaidMinor
            ?? (result.InternalEventType is PaymentEventType.InvoicePaid or PaymentEventType.PaymentSucceeded
                ? total
                : invoice?.AmountPaidMinor ?? 0);
        long amountDue = Math.Max(0, total - amountPaid);
        long amountRefunded = invoice?.AmountRefundedMinor ?? 0;

        if (invoice is null)
        {
            Money.ValidateInvoiceTotals(currency, subtotal, tax, discount, total, amountPaid, amountDue, amountRefunded);
            invoice = new Invoice
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId.Value,
                SubscriptionId = subscriptionId,
                PurchaseId = result.VerifiedPurchaseId,
                Provider = providerKind,
                ProviderInvoiceReference = result.ProviderInvoiceReference,
                InvoiceNumber = result.InvoiceNumber ?? $"TMP-{Guid.NewGuid():N}"[..16],
                Currency = currency,
                SubtotalMinor = subtotal,
                TaxMinor = tax,
                DiscountMinor = discount,
                TotalMinor = total,
                AmountPaidMinor = amountPaid,
                AmountDueMinor = amountDue,
                AmountRefundedMinor = amountRefunded,
                TaxInclusive = result.TaxInclusive ?? false,
                TaxJurisdiction = result.TaxJurisdiction,
                IssuedUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Invoices.Add(invoice);
            ApplyLines(invoice, result.LineItems);
        }
        else if (!invoice.IsFinalized)
        {
            Money.ValidateInvoiceTotals(currency, subtotal, tax, discount, total, amountPaid, amountDue, amountRefunded);
            invoice.InvoiceNumber = string.IsNullOrWhiteSpace(result.InvoiceNumber)
                ? invoice.InvoiceNumber
                : result.InvoiceNumber;
            invoice.Currency = currency;
            invoice.SubtotalMinor = subtotal;
            invoice.TaxMinor = tax;
            invoice.DiscountMinor = discount;
            invoice.TotalMinor = total;
            invoice.AmountPaidMinor = amountPaid;
            invoice.AmountDueMinor = amountDue;
            invoice.TaxInclusive = result.TaxInclusive ?? invoice.TaxInclusive;
            invoice.TaxJurisdiction = result.TaxJurisdiction ?? invoice.TaxJurisdiction;
            invoice.SubscriptionId ??= subscriptionId;
            invoice.UpdatedUtc = now;
            if (result.LineItems.Count > 0)
            {
                _db.InvoiceLines.RemoveRange(invoice.Lines);
                invoice.Lines.Clear();
                ApplyLines(invoice, result.LineItems);
            }
        }
        else
        {
            // Finalized: only payment progress / status / URLs may change — not financial identity.
            invoice.AmountPaidMinor = Math.Max(invoice.AmountPaidMinor, amountPaid);
            invoice.AmountDueMinor = Math.Max(0, invoice.TotalMinor - invoice.AmountPaidMinor);
            invoice.UpdatedUtc = now;
        }

        string? hosted = BillingUrlGuard.Sanitize(result.HostedInvoiceUrl, _options, _environment);
        string? receipt = BillingUrlGuard.Sanitize(result.ReceiptUrl, _options, _environment);
        if (hosted is not null)
        {
            invoice.HostedInvoiceUrl = hosted;
        }

        if (receipt is not null)
        {
            invoice.ReceiptUrl = receipt;
        }

        invoice.Status = MapInvoiceStatus(result.InternalEventType, invoice);

        if (result.InternalEventType is PaymentEventType.InvoiceFinalized or PaymentEventType.InvoicePaid
            || result.InternalEventType is PaymentEventType.InvoicePaymentFailed or PaymentEventType.InvoiceVoided)
        {
            if (!invoice.IsFinalized)
            {
                invoice.IsFinalized = true;
                invoice.FinalizedUtc ??= now;
            }
        }

        if (invoice.Status == InvoiceStatus.Paid)
        {
            invoice.PaidUtc ??= now;
            invoice.AmountPaidMinor = Math.Max(invoice.AmountPaidMinor, invoice.TotalMinor);
            invoice.AmountDueMinor = 0;
        }

        if (!string.IsNullOrWhiteSpace(result.ProviderPaymentReference)
            || result.InternalEventType is PaymentEventType.PaymentSucceeded or PaymentEventType.PaymentFailed
            || result.InternalEventType is PaymentEventType.InvoicePaid or PaymentEventType.InvoicePaymentFailed)
        {
            await UpsertPaymentAsync(result, providerKind, invoice, organizationId.Value, subscriptionId, now, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    private async Task UpsertPaymentAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        Invoice invoice,
        Guid organizationId,
        Guid? subscriptionId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        string? paymentRef = result.ProviderPaymentReference
            ?? (result.ProviderInvoiceReference is null
                ? null
                : $"invpay:{result.ProviderInvoiceReference}");
        if (string.IsNullOrWhiteSpace(paymentRef))
        {
            return;
        }

        PaymentRecord? payment = await _db.PaymentRecords
            .FirstOrDefaultAsync(
                x => x.Provider == providerKind && x.ProviderPaymentReference == paymentRef,
                cancellationToken)
            .ConfigureAwait(false);

        long amount = result.AmountPaidMinor ?? result.TotalMinor ?? invoice.TotalMinor;
        Money.Validate(invoice.Currency, amount);

        if (payment is null)
        {
            payment = new PaymentRecord
            {
                Id = Guid.NewGuid(),
                OrganizationId = organizationId,
                InvoiceId = invoice.Id,
                SubscriptionId = subscriptionId,
                Provider = providerKind,
                ProviderPaymentReference = paymentRef,
                AmountMinor = amount,
                Currency = invoice.Currency,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.PaymentRecords.Add(payment);
        }

        payment.InvoiceId ??= invoice.Id;
        payment.SubscriptionId ??= subscriptionId;
        payment.FailureCategory = result.FailureCategory ?? payment.FailureCategory;
        payment.PaymentMethodBrand = result.PaymentMethodBrand ?? payment.PaymentMethodBrand;
        payment.PaymentMethodLast4 = result.PaymentMethodLast4 ?? payment.PaymentMethodLast4;
        payment.UpdatedUtc = now;

        if (result.InternalEventType is PaymentEventType.PaymentSucceeded or PaymentEventType.InvoicePaid)
        {
            payment.Status = PaymentRecordStatus.Succeeded;
            payment.PaidUtc ??= now;
            payment.AmountMinor = amount;
        }
        else if (result.InternalEventType is PaymentEventType.PaymentFailed or PaymentEventType.InvoicePaymentFailed)
        {
            payment.Status = PaymentRecordStatus.Failed;
        }
    }

    private async Task UpsertRefundAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(result.ProviderRefundReference)
            || string.IsNullOrWhiteSpace(result.ProviderPaymentReference))
        {
            return;
        }

        PaymentRecord? payment = await _db.PaymentRecords
            .FirstOrDefaultAsync(
                x => x.Provider == providerKind
                    && x.ProviderPaymentReference == result.ProviderPaymentReference,
                cancellationToken)
            .ConfigureAwait(false);
        if (payment is null)
        {
            return;
        }

        Refund? refund = await _db.Refunds
            .FirstOrDefaultAsync(
                x => x.Provider == providerKind
                    && x.ProviderRefundReference == result.ProviderRefundReference,
                cancellationToken)
            .ConfigureAwait(false);

        long amount = result.TotalMinor ?? result.AmountPaidMinor ?? 0;
        if (amount <= 0)
        {
            return;
        }

        if (refund is null)
        {
            long refundable = payment.AmountMinor - payment.AmountRefundedMinor;
            if (result.InternalEventType != PaymentEventType.RefundFailed)
            {
                Money.ValidateRefundable(amount, refundable + (refund?.AmountMinor ?? 0));
            }

            refund = new Refund
            {
                Id = Guid.NewGuid(),
                OrganizationId = payment.OrganizationId,
                PaymentId = payment.Id,
                InvoiceId = payment.InvoiceId,
                Provider = providerKind,
                ProviderRefundReference = result.ProviderRefundReference,
                AmountMinor = amount,
                Currency = payment.Currency,
                Reason = result.FailureCategory ?? "provider_refund",
                Status = RefundStatus.Pending,
                RequestedUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Refunds.Add(refund);
        }

        refund.UpdatedUtc = now;
        if (result.InternalEventType == PaymentEventType.RefundSucceeded)
        {
            if (refund.Status != RefundStatus.Succeeded)
            {
                payment.AmountRefundedMinor += refund.AmountMinor;
                refund.Status = RefundStatus.Succeeded;
                refund.CompletedUtc = now;
                await ApplyInvoiceRefundTotalsAsync(payment.InvoiceId, now, cancellationToken).ConfigureAwait(false);
            }
        }
        else if (result.InternalEventType == PaymentEventType.RefundFailed)
        {
            refund.Status = RefundStatus.Failed;
            refund.CompletedUtc = now;
        }
        else
        {
            refund.Status = RefundStatus.Pending;
        }
    }

    private async Task UpsertCreditNoteAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(result.ProviderCreditNoteReference)
            || string.IsNullOrWhiteSpace(result.ProviderInvoiceReference))
        {
            return;
        }

        Invoice? invoice = await _db.Invoices
            .FirstOrDefaultAsync(
                x => x.Provider == providerKind
                    && x.ProviderInvoiceReference == result.ProviderInvoiceReference,
                cancellationToken)
            .ConfigureAwait(false);
        if (invoice is null)
        {
            return;
        }

        bool exists = await _db.CreditNotes.AnyAsync(
                x => x.Provider == providerKind
                    && x.ProviderCreditNoteReference == result.ProviderCreditNoteReference,
                cancellationToken)
            .ConfigureAwait(false);
        if (exists)
        {
            return;
        }

        long amount = result.TotalMinor ?? result.AmountPaidMinor ?? 0;
        Money.Validate(invoice.Currency, amount);
        _db.CreditNotes.Add(new CreditNote
        {
            Id = Guid.NewGuid(),
            OrganizationId = invoice.OrganizationId,
            InvoiceId = invoice.Id,
            Provider = providerKind,
            ProviderCreditNoteReference = result.ProviderCreditNoteReference,
            AmountMinor = amount,
            Currency = invoice.Currency,
            Status = CreditNoteStatus.Issued,
            Reason = "provider_credit_note",
            CreatedUtc = now,
            UpdatedUtc = now,
        });
    }

    private async Task ApplyInvoiceRefundTotalsAsync(
        Guid? invoiceId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (invoiceId is null)
        {
            return;
        }

        Invoice? invoice = await _db.Invoices
            .FirstOrDefaultAsync(x => x.Id == invoiceId, cancellationToken)
            .ConfigureAwait(false);
        if (invoice is null)
        {
            return;
        }

        long refunded = await _db.PaymentRecords
            .Where(x => x.InvoiceId == invoice.Id)
            .SumAsync(x => x.AmountRefundedMinor, cancellationToken)
            .ConfigureAwait(false);
        invoice.AmountRefundedMinor = refunded;
        invoice.UpdatedUtc = now;
        if (refunded <= 0)
        {
            return;
        }

        if (refunded >= invoice.AmountPaidMinor && invoice.AmountPaidMinor > 0)
        {
            invoice.Status = InvoiceStatus.Refunded;
        }
        else
        {
            invoice.Status = InvoiceStatus.PartiallyRefunded;
        }
    }

    private static void ApplyLines(Invoice invoice, IReadOnlyList<PaymentWebhookLineItem> lines)
    {
        foreach (PaymentWebhookLineItem line in lines)
        {
            invoice.Lines.Add(new InvoiceLine
            {
                Id = Guid.NewGuid(),
                InvoiceId = invoice.Id,
                Description = Truncate(line.Description, 512),
                ProductId = line.ProductId,
                PlanId = line.PlanId,
                Quantity = line.Quantity <= 0 ? 1 : line.Quantity,
                UnitAmountMinor = line.UnitAmountMinor,
                SubtotalMinor = line.SubtotalMinor,
                TaxMinor = line.TaxMinor,
                DiscountMinor = line.DiscountMinor,
                TotalMinor = line.TotalMinor,
                PeriodStartUtc = line.PeriodStartUtc,
                PeriodEndUtc = line.PeriodEndUtc,
            });
        }
    }

    private static InvoiceStatus MapInvoiceStatus(PaymentEventType eventType, Invoice invoice) =>
        eventType switch
        {
            PaymentEventType.InvoiceVoided => InvoiceStatus.Void,
            PaymentEventType.InvoicePaymentFailed => invoice.Status == InvoiceStatus.Paid
                ? InvoiceStatus.Paid
                : InvoiceStatus.PastDue,
            PaymentEventType.InvoicePaid or PaymentEventType.PaymentSucceeded => InvoiceStatus.Paid,
            PaymentEventType.InvoiceFinalized => invoice.AmountPaidMinor >= invoice.TotalMinor && invoice.TotalMinor > 0
                ? InvoiceStatus.Paid
                : invoice.Status == InvoiceStatus.Paid
                    ? InvoiceStatus.Paid
                    : InvoiceStatus.Open,
            // Out-of-order: never downgrade a later terminal status when a late "created" arrives.
            PaymentEventType.InvoiceCreated => invoice.IsFinalized || invoice.Status != InvoiceStatus.Draft
                ? invoice.Status
                : InvoiceStatus.Draft,
            _ when invoice.AmountRefundedMinor > 0 && invoice.AmountRefundedMinor >= invoice.AmountPaidMinor
                => InvoiceStatus.Refunded,
            _ when invoice.AmountRefundedMinor > 0 => InvoiceStatus.PartiallyRefunded,
            _ => invoice.Status,
        };

    private static string Truncate(string value, int max) =>
        string.IsNullOrEmpty(value) ? string.Empty : value.Length <= max ? value : value[..max];
}
