using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class CheckoutService : ICheckoutService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly PaymentProviderFactory _paymentProviders;
    private readonly IPaymentWebhookService _webhooks;
    private readonly INotificationPublisher _notifications;
    private readonly EcosystemCommerceOptions _commerceOptions;

    public CheckoutService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        PaymentProviderFactory paymentProviders,
        IPaymentWebhookService webhooks,
        INotificationPublisher notifications,
        IOptions<EcosystemCommerceOptions> commerceOptions)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
        _webhooks = webhooks ?? throw new ArgumentNullException(nameof(webhooks));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
        _commerceOptions = commerceOptions?.Value ?? throw new ArgumentNullException(nameof(commerceOptions));
    }

    public async Task<PortalCheckoutResultDto> CreateCheckoutAsync(
        Guid userId,
        Guid organizationId,
        Guid planId,
        Guid priceId,
        string successUrl,
        string cancelUrl,
        bool startTrial = false,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        var catalog = await (
            from plan in _db.ProductPlans
            join product in _db.Products on plan.ProductId equals product.Id
            join price in _db.ProductPrices on plan.Id equals price.PlanId
            where plan.Id == planId && price.Id == priceId
            select new { plan, product, price })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan or price not found.");

        if (!catalog.plan.IsActive
            || catalog.product.Status != ProductCatalogStatus.Active
            || catalog.price.Status != ProductPriceStatus.Active)
        {
            throw new InvalidOperationException("Selected plan or product is not available.");
        }

        if (catalog.price.PlanId != catalog.plan.Id)
        {
            throw new InvalidOperationException("Price does not belong to the selected plan.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        IPaymentProvider provider = _paymentProviders.Resolve();
        PaymentProviderKind providerKind = ResolveProviderKind(provider.ProviderName);

        if (catalog.plan.BillingType == BillingType.PerpetualPurchase)
        {
            if (startTrial
                || catalog.plan.RequiresManualProvisioning
                || catalog.plan.BillingInterval != BillingInterval.None
                || catalog.price.BillingInterval != BillingInterval.None
                || catalog.price.AmountMinor <= 0
                || !Money.IsSupportedCurrency(catalog.price.Currency)
                || catalog.plan.InstallationLimit <= 0
                || catalog.price.EffectiveFromUtc > now
                || catalog.price.EffectiveUntilUtc <= now)
            {
                throw new InvalidOperationException("Selected one-time purchase plan or price is not available.");
            }

            string? stripePriceReference = null;
            if (provider is StripePaymentProvider { SupportsSandboxPurchases: true })
            {
                List<string?> mappings = await _db.PaymentProviderCatalogMappings.AsNoTracking()
                    .Where(x => x.Provider == "Stripe"
                        && x.ProviderMode == PaymentProviderMode.Test
                        && x.PriceId == priceId
                        && x.ProductId == catalog.product.Id
                        && x.SyncStatus == ProviderCatalogSyncStatus.Synced)
                    .Select(x => x.ProviderPriceReference)
                    .Take(2).ToListAsync(cancellationToken).ConfigureAwait(false);
                if (mappings.Count != 1 || string.IsNullOrWhiteSpace(mappings[0]))
                {
                    throw new InvalidOperationException("A synced Stripe Sandbox price is required.");
                }

                stripePriceReference = mappings[0];
            }
            else if (providerKind != PaymentProviderKind.Test
                || !string.Equals(_commerceOptions.Provider, "Test", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("One-time purchase checkout is not enabled for this payment provider.");
            }

            if (await _db.PlanBundleItems.AnyAsync(x => x.BundlePlanId == planId, cancellationToken)
                    .ConfigureAwait(false))
            {
                throw new InvalidOperationException("One-time bundle purchases are not available.");
            }

            return await StartPurchaseAsync(
                    userId, organizationId, catalog.plan, catalog.product, catalog.price,
                    provider, providerKind, stripePriceReference, successUrl, cancelUrl, now, cancellationToken)
                .ConfigureAwait(false);
        }

        if (startTrial)
        {
            return await StartTrialAsync(
                    organizationId,
                    catalog.plan,
                    catalog.product,
                    catalog.price,
                    providerKind,
                    now,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        Guid checkoutSessionId = Guid.NewGuid();
        Guid subscriptionId = Guid.NewGuid();

        var checkoutSession = new CheckoutSession
        {
            Id = checkoutSessionId,
            OrganizationId = organizationId,
            ProductId = catalog.product.Id,
            PlanId = catalog.plan.Id,
            PriceId = catalog.price.Id,
            UserId = userId,
            Provider = providerKind,
            Status = "Pending",
            ClientReference = subscriptionId.ToString("D"),
            CreatedUtc = now,
            ExpiresUtc = now.AddHours(1),
        };

        var subscription = new OrgSubscription
        {
            Id = subscriptionId,
            OrganizationId = organizationId,
            ProductId = catalog.product.Id,
            PlanId = catalog.plan.Id,
            PriceId = catalog.price.Id,
            Status = SubscriptionStatus.Pending,
            Provider = providerKind,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.CheckoutSessions.Add(checkoutSession);
        _db.OrgSubscriptions.Add(subscription);

        CheckoutSessionResult providerResult = await provider.CreateCheckoutSessionAsync(
            new CreateCheckoutSessionRequest
            {
                OrganizationId = organizationId,
                ProductId = catalog.product.Id,
                PlanId = catalog.plan.Id,
                PriceId = catalog.price.Id,
                CheckoutSessionId = checkoutSessionId,
                SuccessUrl = successUrl,
                CancelUrl = cancelUrl,
                Metadata = BuildCheckoutMetadata(catalog.product, catalog.price, subscriptionId),
            },
            cancellationToken).ConfigureAwait(false);

        checkoutSession.ProviderSessionReference = providerResult.ProviderSessionReference;
        checkoutSession.CheckoutUrl = providerResult.CheckoutUrl;
        subscription.ProviderCheckoutSessionReference = providerResult.ProviderSessionReference;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new PortalCheckoutResultDto
        {
            CheckoutSessionId = checkoutSessionId,
            CheckoutUrl = providerResult.CheckoutUrl,
            ExpiresUtc = providerResult.ExpiresUtc,
            TrialStarted = false,
            SubscriptionId = subscriptionId,
        };
    }

    private async Task<PortalCheckoutResultDto> StartPurchaseAsync(
        Guid userId,
        Guid organizationId,
        ProductPlan plan,
        Product product,
        ProductPrice price,
        IPaymentProvider provider,
        PaymentProviderKind providerKind,
        string? stripePriceReference,
        string successUrl,
        string cancelUrl,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        Guid checkoutId = Guid.NewGuid();
        Guid purchaseId = Guid.NewGuid();
        var metadata = new Dictionary<string, string>
        {
            ["currency"] = price.Currency,
            ["amountMinor"] = price.AmountMinor.ToString(System.Globalization.CultureInfo.InvariantCulture),
        };
        if (stripePriceReference is not null)
        {
            metadata["providerPriceReference"] = stripePriceReference;
        }

        CheckoutSessionResult providerResult = await provider.CreateCheckoutSessionAsync(
            new CreateCheckoutSessionRequest
            {
                OrganizationId = organizationId,
                ProductId = product.Id,
                PlanId = plan.Id,
                PriceId = price.Id,
                CheckoutSessionId = checkoutId,
                PurchaseId = purchaseId,
                SuccessUrl = successUrl,
                CancelUrl = cancelUrl,
                Metadata = metadata,
            },
            cancellationToken).ConfigureAwait(false);

        _db.Purchases.Add(new Purchase
        {
            Id = purchaseId,
            OrganizationId = organizationId,
            ProductId = product.Id,
            PlanId = plan.Id,
            PriceId = price.Id,
            Status = PurchaseStatus.Pending,
            Provider = providerKind,
            // While pending, bind the immutable provider price; completion replaces it with the payment reference.
            ProviderReference = stripePriceReference,
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        _db.CheckoutSessions.Add(new CheckoutSession
        {
            Id = checkoutId,
            OrganizationId = organizationId,
            ProductId = product.Id,
            PlanId = plan.Id,
            PriceId = price.Id,
            UserId = userId,
            Provider = providerKind,
            ProviderSessionReference = providerResult.ProviderSessionReference,
            Status = "Pending",
            ClientReference = PerpetualPurchaseCheckout.Reference(purchaseId),
            CheckoutUrl = providerResult.CheckoutUrl,
            CreatedUtc = now,
            ExpiresUtc = providerResult.ExpiresUtc ?? now.AddHours(1),
        });
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new PortalCheckoutResultDto
        {
            CheckoutSessionId = checkoutId,
            CheckoutUrl = providerResult.CheckoutUrl,
            ExpiresUtc = providerResult.ExpiresUtc,
            PurchaseId = purchaseId,
        };
    }

    public async Task CompleteTestCheckoutAsync(
        Guid userId,
        Guid organizationId,
        Guid checkoutSessionId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        if (!string.Equals(_commerceOptions.Provider, "Test", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Test checkout completion is only available for the Test payment provider.");
        }

        CheckoutSession session = await _db.CheckoutSessions.AsNoTracking()
            .FirstOrDefaultAsync(
                x => x.Id == checkoutSessionId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Checkout session not found.");

        if (string.Equals(session.Status, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (PerpetualPurchaseCheckout.IsPurchase(session.ClientReference))
        {
            if (session.Provider != PaymentProviderKind.Test || session.ExpiresUtc <= now)
            {
                throw new InvalidOperationException("Purchase checkout is not available.");
            }

            ProductPrice price = await _db.ProductPrices.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == session.PriceId && x.PlanId == session.PlanId, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Purchase price not found.");
            await DispatchTestWebhookAsync(
                PerpetualPurchaseCheckout.TestPayment(session, price),
                cancellationToken).ConfigureAwait(false);
            return;
        }

        string invoiceRef = $"in_test_{checkoutSessionId:N}";
        string paymentRef = $"pi_test_{checkoutSessionId:N}";
        var payload = new
        {
            eventId = $"evt_test_{checkoutSessionId:N}",
            type = "checkout.completed",
            checkoutSessionId = checkoutSessionId.ToString("D"),
            subscriptionId = session.ClientReference,
            organizationId = organizationId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerPaymentReference = paymentRef,
            invoiceNumber = $"TEST-{checkoutSessionId.ToString("N")[..8]}",
            currency = "GBP",
            subtotalMinor = 0L,
            taxMinor = 0L,
            discountMinor = 0L,
            totalMinor = 0L,
            amountPaidMinor = 0L,
            hostedInvoiceUrl = $"https://invoice.stripe.com/test/{invoiceRef}",
            periodStart = now,
            periodEnd = now.AddMonths(1),
        };

        await DispatchTestWebhookAsync(payload, cancellationToken).ConfigureAwait(false);
    }

    private async Task DispatchTestWebhookAsync(object payload, CancellationToken cancellationToken)
    {
        string body = JsonSerializer.Serialize(payload);
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        byte[] keyBytes = Encoding.UTF8.GetBytes(_commerceOptions.TestWebhookSecret);
        string signature = Convert.ToHexString(HMACSHA256.HashData(keyBytes, bodyBytes)).ToLowerInvariant();

        await _webhooks.HandleAsync(
                new PaymentWebhookRequest
                {
                    Body = bodyBytes,
                    SignatureHeader = signature,
                },
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<PortalCheckoutResultDto> StartTrialAsync(
        Guid organizationId,
        ProductPlan plan,
        Product product,
        ProductPrice price,
        PaymentProviderKind providerKind,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (plan.TrialDays <= 0)
        {
            throw new InvalidOperationException("This plan does not offer a trial.");
        }

        if (_commerceOptions.TrialOncePerProductPerOrg
            && await HasPriorTrialAsync(organizationId, product.Id, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Trial has already been used for this product.");
        }

        Guid subscriptionId = Guid.NewGuid();
        DateTimeOffset trialEnd = now.AddDays(plan.TrialDays);

        var subscription = new OrgSubscription
        {
            Id = subscriptionId,
            OrganizationId = organizationId,
            ProductId = product.Id,
            PlanId = plan.Id,
            PriceId = price.Id,
            Status = SubscriptionStatus.Trialing,
            Provider = providerKind,
            StartedUtc = now,
            CurrentPeriodStartUtc = now,
            CurrentPeriodEndUtc = trialEnd,
            TrialEndsUtc = trialEnd,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var entitlement = new Entitlement
        {
            Id = Guid.NewGuid(),
            OrganizationId = organizationId,
            ProductId = product.Id,
            PlanId = plan.Id,
            SourceType = EntitlementSourceType.Trial,
            SourceId = subscriptionId,
            Status = EntitlementStatus.Active,
            ValidFromUtc = now,
            ValidUntilUtc = trialEnd,
            InstallationLimit = plan.InstallationLimit,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        _db.OrgSubscriptions.Add(subscription);
        _db.Entitlements.Add(entitlement);
        CommercialOutboxHelper.EnqueueEntitlementActivated(_db, entitlement.Id, now);

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _notifications.PublishAsync(
                new NotificationPublishRequest(
                    NotificationEventTypes.TrialStarted,
                    $"TrialStarted:{subscriptionId:N}",
                    OrganizationId: organizationId,
                    RelatedEntityType: "OrgSubscription",
                    RelatedEntityId: subscriptionId.ToString("D")),
                cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            // Notification failures must not fail trial start.
        }

        string portalBase = string.IsNullOrWhiteSpace(_commerceOptions.PublicPortalBaseUrl)
            ? "/"
            : _commerceOptions.PublicPortalBaseUrl.TrimEnd('/');

        return new PortalCheckoutResultDto
        {
            CheckoutSessionId = Guid.Empty,
            CheckoutUrl = $"{portalBase}/subscriptions?trialStarted=1",
            ExpiresUtc = trialEnd,
            TrialStarted = true,
            SubscriptionId = subscriptionId,
        };
    }

    private async Task<bool> HasPriorTrialAsync(
        Guid organizationId,
        Guid productId,
        CancellationToken cancellationToken) =>
        await _db.Entitlements.AsNoTracking()
            .AnyAsync(
                x => x.OrganizationId == organizationId
                    && x.ProductId == productId
                    && x.SourceType == EntitlementSourceType.Trial,
                cancellationToken)
            .ConfigureAwait(false);

    private static Dictionary<string, string> BuildCheckoutMetadata(
        Product product,
        ProductPrice price,
        Guid subscriptionId)
    {
        var metadata = new Dictionary<string, string>
        {
            ["currency"] = price.Currency.ToLowerInvariant(),
            ["amountMinor"] = price.AmountMinor.ToString(),
            ["billingInterval"] = price.BillingInterval == BillingInterval.Yearly
                ? "year"
                : "month",
            ["productName"] = product.Name,
            ["subscriptionId"] = subscriptionId.ToString("D"),
        };

        if (!string.IsNullOrWhiteSpace(price.ProviderPriceReference))
        {
            metadata["providerPriceReference"] = price.ProviderPriceReference;
        }

        return metadata;
    }

    private static PaymentProviderKind ResolveProviderKind(string providerName) =>
        string.Equals(providerName, "Stripe", StringComparison.OrdinalIgnoreCase)
            ? PaymentProviderKind.Stripe
            : PaymentProviderKind.Test;
}
