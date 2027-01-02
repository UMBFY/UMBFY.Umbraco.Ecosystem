using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PaymentWebhookService : IPaymentWebhookService
{
    private readonly EcosystemDbContext _db;
    private readonly PaymentProviderFactory _paymentProviders;
    private readonly EcosystemCommerceOptions _commerceOptions;
    private readonly IBillingLedgerService _ledger;
    private readonly IDunningService _dunning;
    private readonly IRefundService _refunds;
    private readonly INotificationPublisher _notifications;

    public PaymentWebhookService(
        EcosystemDbContext db,
        PaymentProviderFactory paymentProviders,
        IOptions<EcosystemCommerceOptions> commerceOptions,
        IBillingLedgerService ledger,
        IDunningService dunning,
        IRefundService refunds,
        INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
        _commerceOptions = commerceOptions?.Value ?? throw new ArgumentNullException(nameof(commerceOptions));
        _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
        _dunning = dunning ?? throw new ArgumentNullException(nameof(dunning));
        _refunds = refunds ?? throw new ArgumentNullException(nameof(refunds));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task HandleAsync(PaymentWebhookRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        IPaymentProvider provider = _paymentProviders.Resolve();
        PaymentWebhookResult result = await provider.ParseAndValidateWebhookAsync(request, cancellationToken)
            .ConfigureAwait(false);
        if (!result.IsValid || string.IsNullOrWhiteSpace(result.ProviderEventId))
        {
            throw new InvalidOperationException("Invalid payment webhook.");
        }

        // Bind reconciliation and deduplication to the authenticated event identity.
        string providerEventId = result.ProviderEventId;

        if (provider is StripePaymentProvider { SupportsSandboxPurchases: true } stripe
            && stripe.ReadSandboxRefundCandidate(request) is { } candidate
            && (candidate.Marked || (candidate.PaymentReference is not null
                && await _db.Purchases.AsNoTracking().AnyAsync(x => x.Provider == PaymentProviderKind.Stripe
                    && x.Status != PurchaseStatus.Pending && x.ProviderReference == candidate.PaymentReference,
                    cancellationToken).ConfigureAwait(false))))
        {
            result = await stripe.VerifySandboxPurchaseRefundAsync(candidate, cancellationToken).ConfigureAwait(false);
            if (!result.IsValid || result.ProviderEventId != providerEventId)
            {
                throw new InvalidOperationException("Refund proof does not match the payment webhook.");
            }
        }

        if (result.InternalEventType == PaymentEventType.Ignored)
        {
            return;
        }

        PaymentProviderKind providerKind = ResolveProviderKind(provider.ProviderName);
        bool stripeSandbox = provider is StripePaymentProvider { SupportsSandboxPurchases: true };
        bool purchaseRefund = result.InternalEventType == PaymentEventType.PurchaseRefundChanged
            || (providerKind == PaymentProviderKind.Test
                && (result.InternalEventType is PaymentEventType.RefundCreated or PaymentEventType.RefundSucceeded or PaymentEventType.RefundFailed)
                && PerpetualPurchaseCheckout.IsPurchaseLedgerReference(null, result.ProviderPaymentReference));
        bool alreadyProcessed = await _db.ProcessedPaymentEvents.AsNoTracking()
            .AnyAsync(
                x => x.Provider == providerKind && x.ProviderEventId == providerEventId,
                cancellationToken)
            .ConfigureAwait(false);
        if (alreadyProcessed)
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = purchaseRefund
                ? await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken).ConfigureAwait(false)
                : await _db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);

            if (!purchaseRefund && result.InternalEventType != PaymentEventType.PurchaseCompleted
                && (PerpetualPurchaseCheckout.IsPurchaseLedgerReference(
                        result.ProviderInvoiceReference, result.ProviderPaymentReference)
                    || (result.CheckoutSessionId is Guid checkoutId
                        && await _db.CheckoutSessions.AsNoTracking().AnyAsync(
                            x => x.Id == checkoutId && x.ClientReference != null
                                && x.ClientReference.StartsWith("purchase:"),
                            cancellationToken).ConfigureAwait(false))
                    || (providerKind == PaymentProviderKind.Stripe
                        && result.ProviderPaymentReference != null
                        && await _db.Purchases.AsNoTracking().AnyAsync(
                            x => x.Provider == providerKind && x.Status != PurchaseStatus.Pending
                                && x.ProviderReference == result.ProviderPaymentReference,
                            cancellationToken).ConfigureAwait(false))))
            {
                throw new InvalidOperationException("This event cannot fulfil a one-time purchase.");
            }

            switch (result.InternalEventType)
            {
                case PaymentEventType.PurchaseCompleted:
                    if (!await FulfillPurchaseAsync(result, providerKind, stripeSandbox, now, cancellationToken)
                            .ConfigureAwait(false))
                    {
                        // The verified purchase is already terminal. Do not replay its ledger or grant.
                        return;
                    }

                    break;
                case PaymentEventType.CheckoutCompleted:
                case PaymentEventType.SubscriptionCreated:
                case PaymentEventType.SubscriptionUpdated:
                    await ActivateSubscriptionAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    await _ledger.ApplyWebhookAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    break;
                case PaymentEventType.PaymentSucceeded:
                case PaymentEventType.InvoicePaid:
                    await ActivateSubscriptionAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    await _ledger.ApplyWebhookAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    await RecoverDunningIfPossibleAsync(result, now, cancellationToken).ConfigureAwait(false);
                    break;
                case PaymentEventType.SubscriptionCanceled:
                    await CancelSubscriptionAsync(result, now, cancellationToken).ConfigureAwait(false);
                    break;
                case PaymentEventType.PaymentFailed:
                case PaymentEventType.InvoicePaymentFailed:
                    await MarkPastDueAsync(result, now, cancellationToken).ConfigureAwait(false);
                    await _ledger.ApplyWebhookAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    await OpenDunningIfPossibleAsync(result, now, cancellationToken).ConfigureAwait(false);
                    break;
                case PaymentEventType.InvoiceCreated:
                case PaymentEventType.InvoiceFinalized:
                case PaymentEventType.InvoiceVoided:
                case PaymentEventType.CreditNoteCreated:
                    await _ledger.ApplyWebhookAsync(result, providerKind, now, cancellationToken).ConfigureAwait(false);
                    break;
                case PaymentEventType.PurchaseRefundChanged:
                case PaymentEventType.RefundCreated:
                case PaymentEventType.RefundSucceeded:
                case PaymentEventType.RefundFailed:
                    await _refunds.ApplyProviderRefundWebhookAsync(result, providerKind, now, cancellationToken)
                        .ConfigureAwait(false);
                    break;
            }

            _db.ProcessedPaymentEvents.Add(new ProcessedPaymentEvent
            {
                Id = Guid.NewGuid(),
                Provider = providerKind,
                ProviderEventId = providerEventId,
                EventType = result.RawType ?? result.InternalEventType.ToString(),
                PayloadHash = ComputePayloadHash(request.Body),
                ProcessedUtc = now,
                CreatedUtc = now,
            });

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }

    private async Task<bool> FulfillPurchaseAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        bool stripeSandbox,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool syntheticTest = providerKind == PaymentProviderKind.Test
            && string.Equals(_commerceOptions.Provider, "Test", StringComparison.OrdinalIgnoreCase);
        if ((!syntheticTest && !stripeSandbox)
            || result.CheckoutSessionId is not Guid checkoutId
            || result.OrgSubscriptionId is not null
            || result.ProviderSubscriptionReference is not null
            || result.PeriodStart is not null
            || result.PeriodEnd is not null)
        {
            throw new InvalidOperationException("Invalid one-time purchase payment.");
        }

        CheckoutSession checkout = await _db.CheckoutSessions
            .FirstOrDefaultAsync(x => x.Id == checkoutId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Purchase checkout not found.");
        if (!PerpetualPurchaseCheckout.TryGetPurchaseId(checkout.ClientReference, out Guid purchaseId)
            || checkout.Provider != providerKind
            || checkout.OrganizationId != result.OrganizationId
            || !string.Equals(checkout.ProviderSessionReference, result.ProviderCheckoutSessionReference, StringComparison.Ordinal)
            || (syntheticTest
                && (!string.Equals(checkout.ProviderSessionReference, checkoutId.ToString("N"), StringComparison.Ordinal)
                    || !string.Equals(result.ProviderInvoiceReference, PerpetualPurchaseCheckout.InvoiceReference(checkoutId), StringComparison.Ordinal)
                    || !string.Equals(result.ProviderPaymentReference, PerpetualPurchaseCheckout.PaymentReference(checkoutId), StringComparison.Ordinal)))
            || (stripeSandbox
                && (result.ProviderPurchaseId != purchaseId
                    || result.ProviderProductId != checkout.ProductId
                    || result.ProviderPlanId != checkout.PlanId
                    || result.ProviderPriceId != checkout.PriceId
                    || string.IsNullOrWhiteSpace(result.ProviderPaymentReference)
                    || result.ProviderInvoiceReference is not null)))
        {
            throw new InvalidOperationException("Payment does not match the purchase checkout.");
        }

        var row = await (
            from purchase in _db.Purchases.AsNoTracking()
            join plan in _db.ProductPlans.AsNoTracking() on purchase.PlanId equals plan.Id
            join price in _db.ProductPrices.AsNoTracking() on purchase.PriceId equals price.Id
            where purchase.Id == purchaseId
                && purchase.Provider == providerKind
                && purchase.OrganizationId == checkout.OrganizationId
                && purchase.ProductId == checkout.ProductId
                && purchase.PlanId == checkout.PlanId
                && purchase.PriceId == checkout.PriceId
                && plan.ProductId == purchase.ProductId
                && price.PlanId == purchase.PlanId
            select new { purchase, plan, price })
            .FirstOrDefaultAsync(cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Purchase checkout does not match the catalogue.");

        if (row.price.AmountMinor <= 0
            || !string.Equals(result.Currency, row.price.Currency, StringComparison.OrdinalIgnoreCase)
            || result.SubtotalMinor != row.price.AmountMinor
            || result.TotalMinor != row.price.AmountMinor
            || result.AmountPaidMinor != row.price.AmountMinor
            || result.TaxMinor != 0
            || result.DiscountMinor != 0)
        {
            throw new InvalidOperationException("Payment amount or currency does not match the purchase.");
        }

        if (row.purchase.Status is PurchaseStatus.Completed or PurchaseStatus.Refunded)
        {
            if (!string.Equals(row.purchase.ProviderReference, result.ProviderPaymentReference, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("Payment does not match the completed purchase.");
            }

            return false;
        }

        if (row.purchase.Status != PurchaseStatus.Pending
            || checkout.Status != "Pending"
            // The Stripe session is independently verified as paid and complete. Webhook delivery
            // can be delayed beyond checkout expiry; the synthetic completion path still expires locally.
            || (syntheticTest && checkout.ExpiresUtc <= now)
            || (stripeSandbox && (string.IsNullOrWhiteSpace(row.purchase.ProviderReference)
                || !string.Equals(row.purchase.ProviderReference, result.ProviderPriceReference, StringComparison.Ordinal)))
            || row.plan.BillingType != BillingType.PerpetualPurchase
            || row.plan.BillingInterval != BillingInterval.None
            || row.plan.RequiresManualProvisioning
            || row.plan.InstallationLimit <= 0
            || row.price.BillingInterval != BillingInterval.None
            || await _db.PlanBundleItems.AnyAsync(x => x.BundlePlanId == row.plan.Id, cancellationToken)
                .ConfigureAwait(false)
            || (result.ProviderInvoiceReference is not null && await _db.Invoices.AnyAsync(
                x => x.Provider == providerKind && x.ProviderInvoiceReference == result.ProviderInvoiceReference,
                cancellationToken).ConfigureAwait(false))
            || await _db.PaymentRecords.AnyAsync(
                x => x.Provider == providerKind && x.ProviderPaymentReference == result.ProviderPaymentReference,
                cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("One-time purchase is not eligible for fulfilment.");
        }

        // Claim the pending purchase in the same transaction as the ledger, entitlement and outbox.
        // The conditional update prevents two differently identified events from fulfilling one purchase.
        int claimed = await _db.Purchases
            .Where(x => x.Id == purchaseId && x.Status == PurchaseStatus.Pending)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.Status, PurchaseStatus.Completed)
                .SetProperty(x => x.ProviderReference, result.ProviderPaymentReference)
                .SetProperty(x => x.PurchasedUtc, (DateTimeOffset?)now)
                .SetProperty(x => x.UpdatedUtc, now),
                cancellationToken).ConfigureAwait(false);
        if (claimed != 1)
        {
            return false;
        }

        checkout.Status = "Completed";
        checkout.CompletedUtc = now;
        Guid entitlementId = Guid.NewGuid();
        _db.Entitlements.Add(new Entitlement
        {
            Id = entitlementId,
            OrganizationId = checkout.OrganizationId,
            ProductId = checkout.ProductId,
            PlanId = checkout.PlanId,
            SourceType = EntitlementSourceType.Purchase,
            SourceId = purchaseId,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = null,
            InstallationLimit = row.plan.InstallationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        CommercialOutboxHelper.EnqueueEntitlementActivated(_db, entitlementId, now);

        // Reuse the ordinary billing ledger, but pass only the verified, server-bound purchase facts.
        await _ledger.ApplyWebhookAsync(new PaymentWebhookResult
        {
            InternalEventType = PaymentEventType.InvoicePaid,
            VerifiedPurchaseId = purchaseId,
            OrganizationId = checkout.OrganizationId,
            ProviderInvoiceReference = result.ProviderInvoiceReference,
            ProviderPaymentReference = result.ProviderPaymentReference,
            InvoiceNumber = $"TEST-PURCHASE-{checkoutId:N}",
            Currency = row.price.Currency,
            SubtotalMinor = row.price.AmountMinor,
            TotalMinor = row.price.AmountMinor,
            AmountPaidMinor = row.price.AmountMinor,
            TaxMinor = 0,
            DiscountMinor = 0,
            LineItems =
            [
                new PaymentWebhookLineItem
                {
                    Description = row.plan.Name,
                    ProductId = checkout.ProductId,
                    PlanId = checkout.PlanId,
                    UnitAmountMinor = row.price.AmountMinor,
                    SubtotalMinor = row.price.AmountMinor,
                    TotalMinor = row.price.AmountMinor,
                },
            ],
        }, providerKind, now, cancellationToken).ConfigureAwait(false);
        return true;
    }

    private async Task OpenDunningIfPossibleAsync(
        PaymentWebhookResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        OrgSubscription? subscription = await ResolveSubscriptionAsync(result, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is null)
        {
            return;
        }

        Guid? invoiceId = null;
        if (!string.IsNullOrWhiteSpace(result.ProviderInvoiceReference))
        {
            invoiceId = await _db.Invoices.AsNoTracking()
                .Where(x => x.ProviderInvoiceReference == result.ProviderInvoiceReference)
                .Select(x => (Guid?)x.Id)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        await _dunning.OpenOrUpdateForFailureAsync(
                subscription.OrganizationId,
                subscription.Id,
                invoiceId,
                result.FailureCategory,
                now,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task RecoverDunningIfPossibleAsync(
        PaymentWebhookResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        OrgSubscription? subscription = await ResolveSubscriptionAsync(result, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is null)
        {
            return;
        }

        await _dunning.RecoverAsync(subscription.Id, now, cancellationToken).ConfigureAwait(false);
    }

    private async Task ActivateSubscriptionAsync(
        PaymentWebhookResult result,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        OrgSubscription? subscription = await ResolveSubscriptionAsync(result, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is null)
        {
            return;
        }

        CheckoutSession? checkout = result.CheckoutSessionId is Guid checkoutId
            ? await _db.CheckoutSessions.FirstOrDefaultAsync(x => x.Id == checkoutId, cancellationToken)
                .ConfigureAwait(false)
            : null;

        bool convertingFromTrial = subscription.Status == SubscriptionStatus.Trialing
            || (subscription.TrialEndsUtc is not null && subscription.Status != SubscriptionStatus.Active);
        subscription.Status = subscription.TrialEndsUtc is { } trialEnd && trialEnd > now
            ? SubscriptionStatus.Trialing
            : SubscriptionStatus.Active;
        subscription.StartedUtc ??= now;
        subscription.CurrentPeriodStartUtc = result.PeriodStart ?? subscription.CurrentPeriodStartUtc ?? now;
        subscription.CurrentPeriodEndUtc = result.PeriodEnd ?? subscription.CurrentPeriodEndUtc;
        subscription.ProviderSubscriptionReference ??= result.ProviderSubscriptionReference;
        subscription.ProviderCustomerReference ??= result.ProviderCustomerReference;
        subscription.UpdatedUtc = now;

        if (checkout is not null)
        {
            checkout.Status = "Completed";
            checkout.CompletedUtc = now;
        }

        Entitlement entitlement = await UpsertSubscriptionEntitlementAsync(subscription, now, cancellationToken)
            .ConfigureAwait(false);
        CommercialOutboxHelper.EnqueueEntitlementActivated(_db, entitlement.Id, now);

        string eventType = convertingFromTrial && subscription.Status == SubscriptionStatus.Active
            ? NotificationEventTypes.TrialConverted
            : NotificationEventTypes.SubscriptionStarted;
        try
        {
            await _notifications.PublishAsync(
                new NotificationPublishRequest(
                    eventType,
                    $"{eventType}:{subscription.Id:N}",
                    OrganizationId: subscription.OrganizationId,
                    RelatedEntityType: "OrgSubscription",
                    RelatedEntityId: subscription.Id.ToString("D")),
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // best effort
        }
    }

    private async Task CancelSubscriptionAsync(
        PaymentWebhookResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        OrgSubscription? subscription = await ResolveSubscriptionAsync(result, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is null)
        {
            return;
        }

        subscription.Status = SubscriptionStatus.Canceled;
        subscription.CancelRequestedUtc ??= now;
        subscription.EffectiveEndUtc = subscription.CurrentPeriodEndUtc ?? now;
        subscription.CanceledUtc = now;
        subscription.UpdatedUtc = now;

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == subscription.Id,
                cancellationToken)
            .ConfigureAwait(false);
        if (entitlement is not null)
        {
            entitlement.ValidUntilUtc = subscription.CurrentPeriodEndUtc ?? now;
            entitlement.UpdatedUtc = now;
            if (entitlement.ValidUntilUtc <= now)
            {
                entitlement.Status = EntitlementStatus.Expired;
                await ExpireLicensesForEntitlementAsync(entitlement.Id, now, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task MarkPastDueAsync(
        PaymentWebhookResult result,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        OrgSubscription? subscription = await ResolveSubscriptionAsync(result, cancellationToken)
            .ConfigureAwait(false);
        if (subscription is null)
        {
            return;
        }

        subscription.Status = SubscriptionStatus.PastDue;
        subscription.UpdatedUtc = now;
        DateTimeOffset graceUntil = now.AddDays(_commerceOptions.PastDueGraceDays);

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == subscription.Id,
                cancellationToken)
            .ConfigureAwait(false);
        if (entitlement is not null)
        {
            entitlement.Status = EntitlementStatus.Grace;
            entitlement.UpdatedUtc = now;
            await ApplyGraceToLicensesAsync(entitlement.Id, graceUntil, now, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<OrgSubscription?> ResolveSubscriptionAsync(
        PaymentWebhookResult result,
        CancellationToken cancellationToken)
    {
        if (result.OrgSubscriptionId is Guid subscriptionId)
        {
            OrgSubscription? byId = await _db.OrgSubscriptions
                .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
                .ConfigureAwait(false);
            if (byId is not null)
            {
                return byId;
            }
        }

        if (result.CheckoutSessionId is Guid checkoutSessionId)
        {
            CheckoutSession? checkout = await _db.CheckoutSessions.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == checkoutSessionId, cancellationToken)
                .ConfigureAwait(false);
            if (checkout is not null)
            {
                if (Guid.TryParse(checkout.ClientReference, out Guid linkedSubscriptionId))
                {
                    OrgSubscription? linked = await _db.OrgSubscriptions
                        .FirstOrDefaultAsync(x => x.Id == linkedSubscriptionId, cancellationToken)
                        .ConfigureAwait(false);
                    if (linked is not null)
                    {
                        return linked;
                    }
                }

                return await _db.OrgSubscriptions
                    .Where(x => x.OrganizationId == checkout.OrganizationId
                        && x.ProductId == checkout.ProductId
                        && x.PlanId == checkout.PlanId
                        && x.PriceId == checkout.PriceId)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false)
                    is { Count: > 0 } matches
                    ? matches.OrderByDescending(x => x.CreatedUtc).First()
                    : null;
            }
        }

        if (!string.IsNullOrWhiteSpace(result.ProviderSubscriptionReference))
        {
            return await _db.OrgSubscriptions
                .FirstOrDefaultAsync(
                    x => x.ProviderSubscriptionReference == result.ProviderSubscriptionReference,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return null;
    }

    private async Task<Entitlement> UpsertSubscriptionEntitlementAsync(
        OrgSubscription subscription,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ProductPlan? plan = await _db.ProductPlans.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscription.PlanId, cancellationToken)
            .ConfigureAwait(false);

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.OrganizationId == subscription.OrganizationId
                    && x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == subscription.Id,
                cancellationToken)
            .ConfigureAwait(false);

        if (entitlement is null)
        {
            entitlement = new Entitlement
            {
                Id = Guid.NewGuid(),
                OrganizationId = subscription.OrganizationId,
                ProductId = subscription.ProductId,
                PlanId = subscription.PlanId,
                SourceType = EntitlementSourceType.Subscription,
                SourceId = subscription.Id,
                CreatedUtc = now,
            };
            _db.Entitlements.Add(entitlement);
        }

        entitlement.Status = EntitlementStatus.Active;
        entitlement.ValidFromUtc = subscription.CurrentPeriodStartUtc ?? now;
        entitlement.ValidUntilUtc = subscription.CurrentPeriodEndUtc;
        entitlement.InstallationLimit = plan?.InstallationLimit ?? 1;
        entitlement.UpdatedUtc = now;
        return entitlement;
    }

    private async Task ApplyGraceToLicensesAsync(
        Guid entitlementId,
        DateTimeOffset graceUntil,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<License> licenses = await _db.Licenses
            .Where(x => x.EntitlementId == entitlementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (License license in licenses)
        {
            license.Status = LicenseStatus.Grace;
            license.GraceUntilUtc = graceUntil;
            license.UpdatedUtc = now;
        }
    }

    private async Task ExpireLicensesForEntitlementAsync(
        Guid entitlementId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<License> licenses = await _db.Licenses
            .Where(x => x.EntitlementId == entitlementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (License license in licenses)
        {
            license.Status = LicenseStatus.Expired;
            license.UpdatedUtc = now;
        }
    }

    private static PaymentProviderKind ResolveProviderKind(string providerName) =>
        string.Equals(providerName, "Stripe", StringComparison.OrdinalIgnoreCase)
            ? PaymentProviderKind.Stripe
            : PaymentProviderKind.Test;

    private static string ComputePayloadHash(byte[] body)
    {
        byte[] hash = SHA256.HashData(body);
        return Convert.ToHexString(hash);
    }
}
