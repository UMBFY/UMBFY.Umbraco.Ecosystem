using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Ecosystem.Infrastructure.Services;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Licensing;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// INQ-09E.4: exercise the public commerce and installation contracts on an isolated API
/// using the in-process Test provider. Hub's shared mapper consumes the actual HTTP response.
/// Real Stripe Sandbox and a connected Umbraco host remain separate acceptance gates.
/// </summary>
[Collection(PortalApiTestCollection.Name)]
public sealed class InqivoCommercialAcceptanceApiTests
{
    private const string PackageId = "UMBFY.Umbraco.Inqivo";
    private const long Amount = 4900;
    private static readonly string[] ProKeys =
        ["inqivo.crm", "inqivo.advanced-workflows", "inqivo.webhooks", "inqivo.analytics"];

    [Theory]
    [InlineData(BillingType.Subscription)]
    [InlineData(BillingType.PerpetualPurchase)]
    public async Task ConnectedInqivo_Free_Pro_And_CommercialLifecycle(BillingType billingType)
    {
        // Each case has a fresh SQLite database; never modify the shared catalogue or a
        // customer's installation. Use an ephemeral key and deterministically drain real
        // outbox/dunning services instead of racing their hosted timers.
        string webhookSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using var root = new PortalApiFactory();
        using WebApplicationFactory<Program> factory = root.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Ecosystem:Email:Provider"] = "Development" }));
            builder.ConfigureTestServices(services =>
            {
                services.PostConfigure<EcosystemCommerceOptions>(options =>
                {
                    options.Provider = "Test";
                    options.TestWebhookSecret = webhookSecret;
                    options.StripeSecretKey = string.Empty;
                    options.StripeWebhookSecret = string.Empty;
                });
                foreach (ServiceDescriptor descriptor in services.Where(d => d.ServiceType == typeof(IHostedService)
                    && (d.ImplementationType == typeof(CommercialOutboxHostedService)
                        || d.ImplementationType == typeof(DunningBillingHostedService))).ToArray())
                {
                    services.Remove(descriptor);
                }
            });
        });
        using HttpClient anonymous = factory.CreateClient();
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            Assert.IsType<TestPaymentProvider>(scope.ServiceProvider.GetRequiredService<PaymentProviderFactory>().Resolve());
        }

        using HttpClient admin = factory.CreateClient();
        JsonElement adminLogin = await ReadAsync(await admin.PostAsJsonAsync("/api/admin/v1/auth/login", new
        {
            email = AdminOperatorSeeder.DemoEmail,
            password = AdminOperatorSeeder.DemoPassword,
        }));
        admin.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin.GetProperty("accessToken").GetString());

        string interval = billingType == BillingType.Subscription ? "Monthly" : "None";
        // Create actual plans via the approved catalogue contract, not an entitlement seed.
        JsonElement setup = await ReadAsync(await admin.PostAsJsonAsync("/api/admin/v1/catalog/quick-setup", new
        {
            productName = $"Inqivo Acceptance {Guid.NewGuid():N}",
            packageId = PackageId,
            planName = "Pro",
            installationLimit = 1,
            amountMinor = Amount,
            currency = "GBP",
            billingInterval = interval,
            capabilities = ProKeys,
        }));
        Guid productId = setup.GetProperty("productId").GetGuid();
        Guid planId = setup.GetProperty("planId").GetGuid();
        Guid priceId = setup.GetProperty("priceId").GetGuid();
        JsonElement published = await ReadAsync(await admin.PostAsJsonAsync($"/api/admin/v1/prices/{priceId:D}/publish", new { }));
        Assert.Equal("Active", published.GetProperty("status").GetString());

        JsonElement free = await ReadAsync(await admin.PostAsJsonAsync($"/api/admin/v1/products/{productId:D}/plans", new
        {
            name = "Free",
            code = "free",
            billingType = "Free",
            billingInterval = "None",
            trialDays = 0,
            installationLimit = 1,
            entitlementType = "Free",
        }));
        Guid freePlanId = free.GetProperty("id").GetGuid();
        await ExpectOkAsync(await admin.PostAsJsonAsync($"/api/admin/v1/plans/{freePlanId:D}/activate", new { }));

        JsonElement customer = await RegisterCustomerAsync(anonymous);
        Guid organizationId = customer.GetProperty("defaultOrganizationId").GetGuid();
        using HttpClient portal = factory.CreateClient();
        portal.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", customer.GetProperty("accessToken").GetString());

        // Register and claim the same installation throughout the journey; no DB assignment
        // shortcut and no local-development entitlement bypass is needed.
        JsonElement installation = await ReadAsync(await anonymous.PostAsJsonAsync("/api/v1/installations/register", new
        {
            organizationName = "Synthetic Inqivo installation",
            hubVersion = "1.1.1",
            environment = "Production",
            packages = new[] { new { packageId = PackageId, version = "0.1.0-alpha.1" } },
        }));
        Guid installationId = installation.GetProperty("installationId").GetGuid();
        using HttpClient hub = factory.CreateClient();
        hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", installation.GetProperty("installationKey").GetGuid().ToString("D"));
        hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", installation.GetProperty("credential").GetString());
        string licensesPath = $"/api/v1/installations/{installationId:D}/licenses";
        using (HttpResponseMessage heartbeat = await hub.PostAsJsonAsync(
            $"/api/v1/installations/{installationId:D}/heartbeat", new
            {
                hubVersion = "1.1.1",
                packages = new[] { new { packageId = PackageId, version = "0.1.0-alpha.1" } },
            }))
        {
            Assert.Equal(HttpStatusCode.NoContent, heartbeat.StatusCode);
        }

        Assert.Empty(await ReadLicensesAsync(hub, licensesPath));

        JsonElement activation = await ReadAsync(await hub.PostAsJsonAsync("/api/v1/installations/activation/start", new
        {
            displayName = "Inqivo acceptance",
            domain = "inqivo-acceptance.example.com",
        }));
        string code = activation.GetProperty("activationUrl").GetString()!.Split("/activation/")[^1];
        await ExpectOkAsync(await portal.PostAsJsonAsync($"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm", new
        {
            organizationId,
            displayName = "Inqivo acceptance",
        }));
        await DrainOutboxAsync(factory);
        UmbfyLicenseInfo freeLicence = await AssertFreeAsync(hub, licensesPath);

        string checkoutPath = $"/api/portal/v1/organizations/{organizationId:D}/checkout";
        JsonElement checkout = await ReadAsync(await portal.PostAsJsonAsync(checkoutPath, new { planId, priceId }));
        Guid checkoutId = checkout.GetProperty("checkoutSessionId").GetGuid();
        string completePath = $"{checkoutPath}/{checkoutId:D}/complete-test";

        // Starting checkout alone must not result in Pro.
        Assert.Equal(freeLicence.LicenseId, (await AssertFreeAsync(hub, licensesPath)).LicenseId);
        await ExpectOkAsync(await portal.PostAsync(completePath, null));
        await ExpectOkAsync(await portal.PostAsync(completePath, null));
        await DrainOutboxAsync(factory);

        Guid sourceId = checkout.GetProperty(billingType == BillingType.Subscription ? "subscriptionId" : "purchaseId").GetGuid();
        EntitlementSourceType sourceType = billingType == BillingType.Subscription
            ? EntitlementSourceType.Subscription : EntitlementSourceType.Purchase;
        if (billingType == BillingType.Subscription)
        {
            // Complete-test creates the checkout/subscription. Record the actual synthetic
            // paid invoice separately so this gate covers billing as well as activation.
            string firstInvoice = $"in_acceptance_{Guid.NewGuid():N}";
            string firstPayment = InvoiceEvent("invoice.paid", organizationId, sourceId, firstInvoice, Amount, DateTimeOffset.UtcNow.AddMonths(1));
            await SendWebhookAsync(factory, firstPayment, webhookSecret);
            await SendWebhookAsync(factory, firstPayment, webhookSecret);
            await DrainOutboxAsync(factory);
            using IServiceScope scope = factory.Services.CreateScope();
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Invoice invoice = await db.Invoices.SingleAsync(x => x.ProviderInvoiceReference == firstInvoice);
            Assert.Equal(sourceId, invoice.SubscriptionId);
            Assert.Equal(InvoiceStatus.Paid, invoice.Status);
            Assert.Equal(Amount, invoice.AmountPaidMinor);
            PaymentRecord payment = await db.PaymentRecords.SingleAsync(x => x.InvoiceId == invoice.Id);
            Assert.Equal(PaymentRecordStatus.Succeeded, payment.Status);
            Assert.Equal(Amount, payment.AmountMinor);
        }

        (Guid entitlementId, Guid assignmentId, Guid licenceId) = await AssertGrantAsync(factory, organizationId, installationId, planId, sourceType, sourceId);
        UmbfyLicenseInfo paid = await AssertProAsync(hub, licensesPath, licenceId, UmbfyLicenseState.Active);
        Assert.NotEqual(freeLicence.LicenseId, paid.LicenseId);

        if (billingType == BillingType.Subscription)
        {
            Assert.NotNull(paid.ValidUntil);
            await SubscriptionLifecycleAsync(factory, portal, hub, licensesPath, organizationId, installationId,
                planId, sourceId, entitlementId, assignmentId, licenceId, paid, freeLicence, webhookSecret);
        }
        else
        {
            Assert.Null(paid.ValidUntil);
            await PerpetualLifecycleAsync(factory, admin, hub, licensesPath, organizationId, installationId,
                planId, sourceId, entitlementId, assignmentId, licenceId, checkoutId, freeLicence, webhookSecret);
        }
    }

    private static async Task SubscriptionLifecycleAsync(WebApplicationFactory<Program> factory,
        HttpClient portal, HttpClient hub, string licensesPath, Guid organizationId, Guid installationId, Guid planId,
        Guid subscriptionId, Guid entitlementId, Guid assignmentId, Guid licenceId, UmbfyLicenseInfo paid, UmbfyLicenseInfo freeLicence,
        string webhookSecret)
    {
        // Deliberately simulate elapsed grace using the same service invoked by the real hosted worker.
        // The clock argument affects only this disposable DB; no subscription or licence row is patched.
        string invoiceRef = $"in_acceptance_{Guid.NewGuid():N}";
        string failure = InvoiceEvent("invoice.payment_failed", organizationId, subscriptionId, invoiceRef, 0, DateTimeOffset.UtcNow.AddMonths(1));
        await SendWebhookAsync(factory, failure, webhookSecret);
        await AssertProAsync(hub, licensesPath, licenceId, UmbfyLicenseState.Grace);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DunningCase dunning = await db.DunningCases.SingleAsync(x => x.SubscriptionId == subscriptionId);
            Assert.NotNull(dunning.GraceEndsUtc);
            await scope.ServiceProvider.GetRequiredService<IDunningService>().ExhaustGraceAsync(dunning.GraceEndsUtc!.Value.AddSeconds(1));
            await db.SaveChangesAsync();
            Assert.Equal(EntitlementStatus.Suspended, (await db.Entitlements.SingleAsync(x => x.Id == entitlementId)).Status);
            Assert.Equal(LicenseStatus.Suspended, (await db.Licenses.SingleAsync(x => x.Id == licenceId)).Status);
        }

        Assert.Equal(freeLicence.LicenseId, (await AssertFreeAsync(hub, licensesPath)).LicenseId);

        // Renewal/payment recovery must keep the exact entitlement, assignment and licence identities,
        // and refresh their validity on the installation response.
        DateTimeOffset renewedEnd = DateTimeOffset.UtcNow.AddMonths(2);
        string recovery = InvoiceEvent("invoice.paid", organizationId, subscriptionId, invoiceRef, Amount, renewedEnd);
        await SendWebhookAsync(factory, recovery, webhookSecret);
        await SendWebhookAsync(factory, recovery, webhookSecret);
        await DrainOutboxAsync(factory);
        Assert.Equal((entitlementId, assignmentId, licenceId), await AssertGrantAsync(factory, organizationId, installationId,
            planId, EntitlementSourceType.Subscription, subscriptionId));
        UmbfyLicenseInfo renewed = await AssertProAsync(hub, licensesPath, licenceId, UmbfyLicenseState.Active);
        Assert.NotNull(renewed.ValidUntil);
        Assert.True(renewed.ValidUntil!.Value > paid.ValidUntil!.Value);
        Assert.Equal(renewedEnd, renewed.ValidUntil.Value);

        JsonElement cancellation = await ReadAsync(await portal.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{organizationId:D}/subscriptions/{subscriptionId:D}/cancel",
            new { cancelAtPeriodEnd = true }));
        Assert.True(cancellation.GetProperty("cancelAtPeriodEnd").GetBoolean());
        Assert.Equal(renewed.ValidUntil!.Value, cancellation.GetProperty("effectiveEndUtc").GetDateTimeOffset());
        await AssertProAsync(hub, licensesPath, licenceId, UmbfyLicenseState.Active);

        // Test-provider period update followed by the end-of-period cancellation notification.
        // It represents a completed paid term, without advancing the process/system clock.
        DateTimeOffset ended = DateTimeOffset.UtcNow.AddMinutes(-1);
        string periodEnded = JsonSerializer.Serialize(new
        {
            eventId = $"evt_{Guid.NewGuid():N}",
            type = "subscription.updated",
            organizationId,
            subscriptionId,
            periodStart = ended.AddMonths(-1),
            periodEnd = ended,
        });
        await SendWebhookAsync(factory, periodEnded, webhookSecret);
        string canceled = JsonSerializer.Serialize(new { eventId = $"evt_{Guid.NewGuid():N}", type = "subscription.canceled", organizationId, subscriptionId });
        await SendWebhookAsync(factory, canceled, webhookSecret);
        await SendWebhookAsync(factory, canceled, webhookSecret);
        await DrainOutboxAsync(factory);
        Assert.Equal(freeLicence.LicenseId, (await AssertFreeAsync(hub, licensesPath)).LicenseId);
        using IServiceScope finalScope = factory.Services.CreateScope();
        EcosystemDbContext finalDb = finalScope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.Equal(EntitlementStatus.Expired, (await finalDb.Entitlements.SingleAsync(x => x.Id == entitlementId)).Status);
        Assert.Equal(LicenseStatus.Expired, (await finalDb.Licenses.SingleAsync(x => x.Id == licenceId)).Status);
        Assert.Equal(SubscriptionStatus.Canceled, (await finalDb.OrgSubscriptions.SingleAsync(x => x.Id == subscriptionId)).Status);
    }

    private static async Task PerpetualLifecycleAsync(WebApplicationFactory<Program> factory, HttpClient admin,
        HttpClient hub, string licensesPath, Guid organizationId, Guid installationId, Guid planId,
        Guid purchaseId, Guid entitlementId, Guid assignmentId, Guid licenceId, Guid checkoutId, UmbfyLicenseInfo freeLicence,
        string webhookSecret)
    {
        string detailPath = $"/api/admin/v1/finance/purchases/{purchaseId:D}";
        JsonElement detail = await ReadAsync(await admin.GetAsync(detailPath));
        Assert.True(detail.GetProperty("canRequestFullRefund").GetBoolean());
        Guid paymentId = detail.GetProperty("refundPaymentId").GetGuid();
        Assert.Equal(Amount, detail.GetProperty("fullRefundAmountMinor").GetInt64());
        JsonElement refund = await ReadAsync(await admin.PostAsJsonAsync($"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
            new { amountMinor = Amount, reason = "Synthetic acceptance full refund" }));
        Assert.Equal("Succeeded", refund.GetProperty("status").GetString());

        string refundEvent = JsonSerializer.Serialize(new
        {
            eventId = $"evt_{Guid.NewGuid():N}",
            type = "refund.succeeded",
            providerPaymentReference = $"pi_test_purchase_{checkoutId:N}",
            providerRefundReference = refund.GetProperty("providerRefundReference").GetString(),
            totalMinor = Amount,
            currency = "GBP",
        });
        await SendWebhookAsync(factory, refundEvent, webhookSecret);
        await SendWebhookAsync(factory, refundEvent, webhookSecret);
        // Late valid payment notification must never resurrect a refunded perpetual grant.
        string latePayment = JsonSerializer.Serialize(new
        {
            eventId = $"evt_{Guid.NewGuid():N}",
            type = "purchase.completed",
            checkoutSessionId = checkoutId,
            providerCheckoutSessionReference = checkoutId.ToString("N"),
            organizationId,
            providerInvoiceReference = $"in_test_purchase_{checkoutId:N}",
            providerPaymentReference = $"pi_test_purchase_{checkoutId:N}",
            currency = "GBP",
            subtotalMinor = Amount,
            totalMinor = Amount,
            taxMinor = 0L,
            discountMinor = 0L,
            amountPaidMinor = Amount,
        });
        await SendWebhookAsync(factory, latePayment, webhookSecret);
        await DrainOutboxAsync(factory);
        Assert.Equal(freeLicence.LicenseId, (await AssertFreeAsync(hub, licensesPath)).LicenseId);

        using IServiceScope scope = factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.Equal(PurchaseStatus.Refunded, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
        Entitlement entitlement = await db.Entitlements.SingleAsync(x => x.SourceType == EntitlementSourceType.Purchase && x.SourceId == purchaseId);
        Assert.Equal(entitlementId, entitlement.Id);
        Assert.Equal(planId, entitlement.PlanId);
        Assert.Equal(EntitlementStatus.Revoked, entitlement.Status);
        Assert.Null(entitlement.ValidUntilUtc);
        License license = await db.Licenses.SingleAsync(x => x.EntitlementId == entitlementId && x.InstallationId == installationId);
        Assert.Equal(licenceId, license.Id);
        Assert.Equal(LicenseStatus.Revoked, license.Status);
        Assert.Equal(assignmentId, (await db.EntitlementAssignments.SingleAsync(x => x.EntitlementId == entitlementId)).Id);
        Assert.Single(await db.Refunds.Where(x => x.PaymentId == paymentId).ToListAsync());
        Assert.False(await db.OrgSubscriptions.AnyAsync(x => x.OrganizationId == organizationId));
        JsonElement after = await ReadAsync(await admin.GetAsync(detailPath));
        Assert.False(after.GetProperty("canRequestFullRefund").GetBoolean());
    }

    private static string InvoiceEvent(string type, Guid organizationId, Guid subscriptionId, string invoiceRef,
        long paidAmount, DateTimeOffset end) => JsonSerializer.Serialize(new
    {
        eventId = $"evt_{Guid.NewGuid():N}",
        type,
        organizationId,
        subscriptionId,
        providerSubscriptionReference = subscriptionId.ToString("D"),
        providerInvoiceReference = invoiceRef,
        providerPaymentReference = $"pi_acceptance_{Guid.NewGuid():N}",
        invoiceNumber = invoiceRef,
        currency = "GBP",
        subtotalMinor = Amount,
        totalMinor = Amount,
        amountPaidMinor = paidAmount,
        taxMinor = 0L,
        discountMinor = 0L,
        failureCategory = paidAmount == 0 ? "card_declined" : null,
        periodStart = DateTimeOffset.UtcNow,
        periodEnd = end,
    });

    private static async Task<(Guid EntitlementId, Guid AssignmentId, Guid LicenceId)> AssertGrantAsync(WebApplicationFactory<Program> factory,
        Guid organizationId, Guid installationId, Guid planId, EntitlementSourceType sourceType, Guid sourceId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Entitlement entitlement = await db.Entitlements.SingleAsync(x => x.SourceType == sourceType && x.SourceId == sourceId);
        Assert.Equal(organizationId, entitlement.OrganizationId);
        Assert.Equal(planId, entitlement.PlanId);
        Assert.Equal(EntitlementStatus.Active, entitlement.Status);
        EntitlementAssignment assignment = await db.EntitlementAssignments.SingleAsync(x => x.EntitlementId == entitlement.Id);
        Assert.Equal(installationId, assignment.InstallationId);
        License licence = await db.Licenses.SingleAsync(x => x.EntitlementId == entitlement.Id);
        Assert.Equal(installationId, licence.InstallationId);
        Assert.Equal(LicenseStatus.Active, licence.Status);
        return (entitlement.Id, assignment.Id, licence.Id);
    }

    private static async Task<UmbfyLicenseInfo> AssertFreeAsync(HttpClient hub, string path)
    {
        UmbfyLicenseInfo info = UmbfyLicenseMapper.FromInstallationLicense(
            Assert.Single(await ReadLicensesAsync(hub, path)), DateTimeOffset.UtcNow);
        Assert.Equal("Free", info.PlanName);
        Assert.Equal(UmbfyLicenseState.Active, info.State);
        Assert.True(info.IsUsable);
        Assert.Empty(info.Capabilities ?? []);
        return info;
    }

    private static async Task<UmbfyLicenseInfo> AssertProAsync(HttpClient hub, string path, Guid licenceId, UmbfyLicenseState state)
    {
        UmbfyInstallationLicenseDto wire = Assert.Single(await ReadLicensesAsync(hub, path));
        Assert.Equal(licenceId, wire.LicenseId);
        UmbfyLicenseInfo info = UmbfyLicenseMapper.FromInstallationLicense(wire, DateTimeOffset.UtcNow);
        Assert.Equal("Pro", info.PlanName);
        Assert.Equal(state, info.State);
        Assert.True(info.IsUsable);
        Assert.Equal(ProKeys, info.Capabilities?.ToArray());
        return info;
    }

    private static async Task<UmbfyInstallationLicenseDto[]> ReadLicensesAsync(HttpClient hub, string path)
    {
        UmbfyInstallationLicenseDto[]? response = await hub.GetFromJsonAsync<UmbfyInstallationLicenseDto[]>(path);
        Assert.NotNull(response);
        return response.Where(x => string.Equals(x.PackageId, PackageId, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private static async Task DrainOutboxAsync(WebApplicationFactory<Program> factory)
    {
        // The real processor is bounded to 20 messages per pass; activation can enqueue a
        // later assignment and licence notification. Drain bounded batches, not arbitrary sleeps.
        for (int pass = 0; pass < 6; pass++)
        {
            using IServiceScope scope = factory.Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<ICommercialOutboxProcessor>().ProcessPendingAsync();
        }
    }

    private static async Task SendWebhookAsync(WebApplicationFactory<Program> factory, string body, string secret)
    {
        using HttpClient client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ecosystem/v1/payments/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        string signature = Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
        request.Headers.TryAddWithoutValidation("X-UMBFY-Test-Signature", signature);
        await ExpectOkAsync(await client.SendAsync(request));
    }

    private static async Task<JsonElement> RegisterCustomerAsync(HttpClient anonymous)
    {
        string email = $"inqivo-{Guid.NewGuid():N}@example.com";
        const string password = "AcceptanceTest12345!";
        await ExpectOkAsync(await anonymous.PostAsJsonAsync("/api/portal/v1/auth/register", new
        {
            email,
            password,
            displayName = "Synthetic customer",
            organizationName = "Synthetic Inqivo customer",
        }));
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        await ExpectOkAsync(await anonymous.PostAsJsonAsync("/api/portal/v1/auth/verify-email",
            new { email, token = Uri.UnescapeDataString(match.Groups[1].Value) }));
        return await ReadAsync(await anonymous.PostAsJsonAsync("/api/portal/v1/auth/login", new { email, password }));
    }

    private static Task ExpectOkAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        return Task.CompletedTask;
    }

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return doc.RootElement.Clone();
        }
    }
}
