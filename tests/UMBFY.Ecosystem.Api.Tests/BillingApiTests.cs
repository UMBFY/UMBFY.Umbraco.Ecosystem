using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

[Collection(PortalApiTestCollection.Name)]
public sealed class BillingApiTests
{
    private const string WebhookSecret = "test-webhook-secret";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly PortalApiFactory _factory;

    public BillingApiTests(PortalApiFactory factory) => _factory = factory;

    [Fact]
    public async Task BillingAccount_Update_Requires_Admin_And_Is_Tenant_Isolated()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(client, $"bill-a-{Guid.NewGuid():N}@example.com", "Alice", "Alice Org", "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(client, $"bill-b-{Guid.NewGuid():N}@example.com", "Bob", "Bob Org", "Password12345!");

        using var aliceClient = Authed(alice.AccessToken);
        using HttpResponseMessage ok = await aliceClient.PutAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/billing/account",
            new { legalName = "Alice Ltd", billingEmail = "billing@alice.test", countryCode = "gb" });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.Equal("Alice Ltd", doc.RootElement.GetProperty("legalName").GetString());
        Assert.Equal("GB", doc.RootElement.GetProperty("countryCode").GetString());

        using var bobClient = Authed(bob.AccessToken);
        using HttpResponseMessage forbidden = await bobClient.PutAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/billing/account",
            new { legalName = "Hacker" });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using HttpResponseMessage overview = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/billing/overview");
        Assert.Equal(HttpStatusCode.OK, overview.StatusCode);
    }

    [Fact]
    public async Task Invoice_Create_Finalize_Paid_Via_Webhooks_Is_Idempotent_And_Out_Of_Order_Converges()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"inv-{Guid.NewGuid():N}@example.com", "Inv User", "Inv Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);

        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;
        string invoiceRef = $"in_test_{Guid.NewGuid():N}";
        string paymentRef = $"pi_test_{Guid.NewGuid():N}";

        // Out-of-order: paid before finalized
        string paidBody = BuildInvoiceWebhook(
            $"evt_paid_{Guid.NewGuid():N}",
            "invoice.paid",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            paymentRef,
            "INV-1001",
            totalMinor: 2900,
            amountPaidMinor: 2900);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(paidBody)).StatusCode);

        string finalizedBody = BuildInvoiceWebhook(
            $"evt_fin_{Guid.NewGuid():N}",
            "invoice.finalized",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            paymentRef,
            "INV-1001",
            totalMinor: 2900,
            amountPaidMinor: 0);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(finalizedBody)).StatusCode);

        // Duplicate paid event
        string dupBody = BuildInvoiceWebhook(
            $"evt_paid_dup_{Guid.NewGuid():N}",
            "invoice.paid",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            paymentRef,
            "INV-1001",
            totalMinor: 2900,
            amountPaidMinor: 2900);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(dupBody)).StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        List<Invoice> invoices = await db.Invoices
            .Where(x => x.ProviderInvoiceReference == invoiceRef)
            .ToListAsync();
        Assert.Single(invoices);
        Invoice invoice = invoices[0];
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.True(invoice.IsFinalized);
        Assert.Equal(2900, invoice.TotalMinor);
        Assert.Equal(2900, invoice.AmountPaidMinor);
        Assert.Equal(0, invoice.AmountDueMinor);
        Assert.Equal("INV-1001", invoice.InvoiceNumber);
    }

    [Fact]
    public async Task Payment_Failure_Opens_Dunning_And_Recovery_Restores_Active()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"dun-{Guid.NewGuid():N}@example.com", "Dun User", "Dun Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        await CompleteTestCheckoutAsync(authed, auth.DefaultOrganizationId, checkout.CheckoutSessionId);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;

        string invoiceRef = $"in_fail_{Guid.NewGuid():N}";
        string failBody = BuildInvoiceWebhook(
            $"evt_fail_{Guid.NewGuid():N}",
            "invoice.payment_failed",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            $"pi_fail_{Guid.NewGuid():N}",
            "INV-FAIL",
            totalMinor: 2900,
            amountPaidMinor: 0,
            failureCategory: "card_declined");
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(failBody)).StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription sub = await db.OrgSubscriptions.FirstAsync(x => x.Id == subscriptionId);
            Assert.Equal(SubscriptionStatus.PastDue, sub.Status);
            Entitlement ent = await db.Entitlements.FirstAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Grace, ent.Status);
            DunningCase dunning = await db.DunningCases.FirstAsync(x => x.SubscriptionId == subscriptionId);
            Assert.Contains(dunning.Status, new[] { DunningCaseStatus.Open, DunningCaseStatus.Retrying, DunningCaseStatus.Grace });
        }

        string recoverBody = BuildInvoiceWebhook(
            $"evt_recover_{Guid.NewGuid():N}",
            "invoice.paid",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            $"pi_ok_{Guid.NewGuid():N}",
            "INV-FAIL",
            totalMinor: 2900,
            amountPaidMinor: 2900);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(recoverBody)).StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription sub = await db.OrgSubscriptions.FirstAsync(x => x.Id == subscriptionId);
            Assert.Equal(SubscriptionStatus.Active, sub.Status);
            Entitlement ent = await db.Entitlements.FirstAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Active, ent.Status);
            DunningCase dunning = (await db.DunningCases
                    .Where(x => x.SubscriptionId == subscriptionId)
                    .ToListAsync())
                .OrderByDescending(x => x.CreatedUtc)
                .First();
            Assert.Equal(DunningCaseStatus.Recovered, dunning.Status);
        }
    }

    [Fact]
    public async Task Refunds_Partial_Full_OverRefund_Denied_And_Concurrent_Cannot_OverRefund()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"ref-{Guid.NewGuid():N}@example.com", "Ref User", "Ref Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;
        string invoiceRef = $"in_ref_{Guid.NewGuid():N}";
        string paymentRef = $"pi_ref_{Guid.NewGuid():N}";

        string paidBody = BuildInvoiceWebhook(
            $"evt_ref_paid_{Guid.NewGuid():N}",
            "invoice.paid",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            paymentRef,
            "INV-REF",
            totalMinor: 1000,
            amountPaidMinor: 1000);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(paidBody)).StatusCode);

        Guid paymentId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PaymentRecord payment = await db.PaymentRecords.FirstAsync(x => x.ProviderPaymentReference == paymentRef);
            paymentId = payment.Id;
            Assert.Equal(1000, payment.AmountMinor);
        }

        await EnsureOperatorAsync("finance-bill@umbfy.local", "FinancePass12!", OperatorRole.Finance);
        await EnsureOperatorAsync("support-bill@umbfy.local", "SupportPass12!", OperatorRole.Support);

        AdminAuthDto finance = await LoginOperatorAsync(client, "finance-bill@umbfy.local", "FinancePass12!");
        using var financeClient = Authed(finance.AccessToken);

        using HttpResponseMessage partial = await financeClient.PostAsJsonAsync(
            $"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
            new { amountMinor = 250L, reason = "partial credit" });
        Assert.Equal(HttpStatusCode.OK, partial.StatusCode);

        using HttpResponseMessage over = await financeClient.PostAsJsonAsync(
            $"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
            new { amountMinor = 900L, reason = "too much" });
        Assert.Equal(HttpStatusCode.BadRequest, over.StatusCode);

        AdminAuthDto support = await LoginOperatorAsync(client, "support-bill@umbfy.local", "SupportPass12!");
        using var supportClient = Authed(support.AccessToken);
        using HttpResponseMessage denied = await supportClient.PostAsJsonAsync(
            $"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
            new { amountMinor = 100L, reason = "nope" });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // Concurrent refunds against remaining 750 — three attempts of 400 cannot all succeed
        var tasks = Enumerable.Range(0, 3).Select(async i =>
        {
            using HttpClient parallel = Authed(finance.AccessToken);
            using HttpResponseMessage response = await parallel.PostAsJsonAsync(
                $"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
                new { amountMinor = 400L, reason = $"concurrent-{i}" });
            return response.StatusCode;
        });
        HttpStatusCode[] results = await Task.WhenAll(tasks);
        int successes = results.Count(x => x == HttpStatusCode.OK);
        int failures = results.Count(x => x == HttpStatusCode.BadRequest);
        Assert.True(
            successes <= 1,
            $"Expected at most one concurrent refund success, got {successes}. Statuses: [{string.Join(", ", results)}]");
        Assert.True(
            successes + failures == 3,
            $"Expected only OK/BadRequest outcomes, got {successes} OK + {failures} BadRequest. Statuses: [{string.Join(", ", results)}]");

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PaymentRecord payment = await db.PaymentRecords.FirstAsync(x => x.Id == paymentId);
            Assert.True(payment.AmountRefundedMinor <= payment.AmountMinor);
            Assert.True(payment.AmountRefundedMinor >= 250);
        }

        // Full refund of remaining balance
        long remaining;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PaymentRecord payment = await db.PaymentRecords.FirstAsync(x => x.Id == paymentId);
            remaining = payment.AmountMinor - payment.AmountRefundedMinor;
        }

        if (remaining > 0)
        {
            using HttpResponseMessage full = await financeClient.PostAsJsonAsync(
                $"/api/admin/v1/finance/payments/{paymentId:D}/refunds",
                new { amountMinor = remaining, reason = "remainder" });
            Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        }

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PaymentRecord payment = await db.PaymentRecords.FirstAsync(x => x.Id == paymentId);
            Assert.Equal(payment.AmountMinor, payment.AmountRefundedMinor);
            Invoice invoice = await db.Invoices.FirstAsync(x => x.ProviderInvoiceReference == invoiceRef);
            Assert.Equal(InvoiceStatus.Refunded, invoice.Status);
        }
    }

    [Fact]
    public async Task Cancellation_Still_Works_And_Reconciliation_Runs()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"can-{Guid.NewGuid():N}@example.com", "Can User", "Can Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        await CompleteTestCheckoutAsync(authed, auth.DefaultOrganizationId, checkout.CheckoutSessionId);

        using HttpResponseMessage cancel = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/subscriptions/{checkout.SubscriptionId:D}/cancel",
            new { cancelAtPeriodEnd = true });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);

        await EnsureOperatorAsync(AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword, OperatorRole.SuperAdmin);
        AdminAuthDto admin = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using var adminClient = Authed(admin.AccessToken);
        using HttpResponseMessage reconcile = await adminClient.PostAsJsonAsync(
            "/api/admin/v1/finance/reconciliation/run",
            new { });
        Assert.Equal(HttpStatusCode.OK, reconcile.StatusCode);
    }

    [Fact]
    public async Task Portal_Billing_Pages_Api_Authorization()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(client, $"pba-{Guid.NewGuid():N}@example.com", "Alice", "Alice Org", "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(client, $"pbb-{Guid.NewGuid():N}@example.com", "Bob", "Bob Org", "Password12345!");
        using var bobClient = Authed(bob.AccessToken);

        using HttpResponseMessage forbiddenOverview = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/billing/overview");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenOverview.StatusCode);

        using HttpResponseMessage forbiddenInvoices = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/billing/invoices");
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenInvoices.StatusCode);
    }



    [Fact]
    public async Task BillingAccount_TaxId_Format_Is_Verified_Or_Failed()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"tax-{Guid.NewGuid():N}@example.com", "Tax User", "Tax Org", "Password12345!");
        using var authed = Authed(auth.AccessToken);

        using HttpResponseMessage ok = await authed.PutAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/billing/account",
            new
            {
                legalName = "Tax Ltd",
                billingEmail = "billing@tax.test",
                countryCode = "GB",
                taxId = "GB123456789",
                taxRegistrationType = "VAT",
            });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        using JsonDocument okDoc = JsonDocument.Parse(await ok.Content.ReadAsStringAsync());
        Assert.Equal("Verified", okDoc.RootElement.GetProperty("taxVerificationStatus").GetString());
        Assert.Equal("GB123456789", okDoc.RootElement.GetProperty("taxId").GetString());

        using HttpResponseMessage bad = await authed.PutAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/billing/account",
            new { taxId = "NOT-A-VAT" });
        Assert.Equal(HttpStatusCode.OK, bad.StatusCode);
        using JsonDocument badDoc = JsonDocument.Parse(await bad.Content.ReadAsStringAsync());
        Assert.Equal("Failed", badDoc.RootElement.GetProperty("taxVerificationStatus").GetString());
    }

    [Fact]
    public async Task CreditNotes_And_Tax_Metadata_Surface_On_Invoice_And_Admin_List()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"cn-{Guid.NewGuid():N}@example.com", "CN User", "CN Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        await CompleteTestCheckoutAsync(authed, auth.DefaultOrganizationId, checkout.CheckoutSessionId);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;

        string invoiceRef = $"in_cn_{Guid.NewGuid():N}";
        string paidBody = JsonSerializer.Serialize(new
        {
            eventId = $"evt_cn_paid_{Guid.NewGuid():N}",
            type = "invoice.paid",
            organizationId = auth.DefaultOrganizationId.ToString("D"),
            subscriptionId = subscriptionId.ToString("D"),
            providerSubscriptionReference = subscriptionId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerPaymentReference = $"pi_cn_{Guid.NewGuid():N}",
            invoiceNumber = "INV-CN",
            currency = "GBP",
            subtotalMinor = 2500L,
            taxMinor = 400L,
            discountMinor = 0L,
            totalMinor = 2900L,
            amountPaidMinor = 2900L,
            taxInclusive = false,
            taxJurisdiction = "GB",
            hostedInvoiceUrl = $"https://invoice.stripe.com/i/{invoiceRef}",
            lines = new[]
            {
                new
                {
                    description = "Plan",
                    quantity = 1,
                    unitAmountMinor = 2500L,
                    subtotalMinor = 2500L,
                    taxMinor = 400L,
                    discountMinor = 0L,
                    totalMinor = 2900L,
                },
            },
        });
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(paidBody)).StatusCode);

        string creditRef = $"cn_{Guid.NewGuid():N}";
        string creditBody = JsonSerializer.Serialize(new
        {
            eventId = $"evt_cn_{Guid.NewGuid():N}",
            type = "credit_note.created",
            organizationId = auth.DefaultOrganizationId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerCreditNoteReference = creditRef,
            currency = "GBP",
            totalMinor = 500L,
        });
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(creditBody)).StatusCode);

        Guid invoiceId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Invoice invoice = await db.Invoices.FirstAsync(x => x.ProviderInvoiceReference == invoiceRef);
            invoiceId = invoice.Id;
            Assert.Equal(400, invoice.TaxMinor);
            Assert.Equal("GB", invoice.TaxJurisdiction);
            Assert.False(invoice.TaxInclusive);
            Assert.True(await db.CreditNotes.AnyAsync(x => x.ProviderCreditNoteReference == creditRef));
        }

        using HttpResponseMessage portalInvoice = await authed.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/billing/invoices/{invoiceId:D}");
        Assert.Equal(HttpStatusCode.OK, portalInvoice.StatusCode);
        using JsonDocument portalDoc = JsonDocument.Parse(await portalInvoice.Content.ReadAsStringAsync());
        Assert.Equal(400, portalDoc.RootElement.GetProperty("taxMinor").GetInt64());
        Assert.Equal("GB", portalDoc.RootElement.GetProperty("taxJurisdiction").GetString());
        Assert.True(portalDoc.RootElement.GetProperty("creditNotes").GetArrayLength() >= 1);

        await EnsureOperatorAsync("finance-cn@umbfy.local", "FinancePass12!", OperatorRole.Finance);
        AdminAuthDto finance = await LoginOperatorAsync(client, "finance-cn@umbfy.local", "FinancePass12!");
        using var financeClient = Authed(finance.AccessToken);
        using HttpResponseMessage notes = await financeClient.GetAsync("/api/admin/v1/finance/credit-notes?skip=0&take=50");
        Assert.Equal(HttpStatusCode.OK, notes.StatusCode);
        using JsonDocument notesDoc = JsonDocument.Parse(await notes.Content.ReadAsStringAsync());
        Assert.True(notesDoc.RootElement.GetArrayLength() >= 1);

        using HttpResponseMessage adminInvoice = await financeClient.GetAsync($"/api/admin/v1/finance/invoices/{invoiceId:D}");
        Assert.Equal(HttpStatusCode.OK, adminInvoice.StatusCode);
        using JsonDocument adminDoc = JsonDocument.Parse(await adminInvoice.Content.ReadAsStringAsync());
        Assert.Equal(400, adminDoc.RootElement.GetProperty("taxMinor").GetInt64());
        Assert.True(adminDoc.RootElement.GetProperty("creditNotes").GetArrayLength() >= 1);
    }

    [Fact]
    public async Task Dunning_Suspend_Restore_And_Notification_Delivery()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(client, $"dn2-{Guid.NewGuid():N}@example.com", "Dun2", "Dun2 Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using var authed = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartCheckoutAsync(authed, auth.DefaultOrganizationId, catalog);
        await CompleteTestCheckoutAsync(authed, auth.DefaultOrganizationId, checkout.CheckoutSessionId);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;

        using HttpResponseMessage account = await authed.PutAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/billing/account",
            new { billingEmail = "billing-dun@example.com", legalName = "Dun2 Ltd", countryCode = "GB" });
        Assert.Equal(HttpStatusCode.OK, account.StatusCode);

        string failBody = BuildInvoiceWebhook(
            $"evt_fail2_{Guid.NewGuid():N}",
            "invoice.payment_failed",
            auth.DefaultOrganizationId,
            subscriptionId,
            $"in_fail2_{Guid.NewGuid():N}",
            $"pi_fail2_{Guid.NewGuid():N}",
            "INV-FAIL2",
            totalMinor: 2900,
            amountPaidMinor: 0,
            failureCategory: "card_declined");
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(failBody)).StatusCode);

        Guid dunningId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DunningCase dunning = await db.DunningCases.FirstAsync(x => x.SubscriptionId == subscriptionId);
            dunningId = dunning.Id;
            Assert.True(await db.BillingNotificationHooks.AnyAsync(
                x => x.OrganizationId == auth.DefaultOrganizationId && x.DeliveredUtc == null));
        }

        await EnsureOperatorAsync("finance-dun@umbfy.local", "FinancePass12!", OperatorRole.Finance);
        AdminAuthDto finance = await LoginOperatorAsync(client, "finance-dun@umbfy.local", "FinancePass12!");
        using var financeClient = Authed(finance.AccessToken);

        using HttpResponseMessage suspend = await financeClient.PostAsJsonAsync(
            $"/api/admin/v1/finance/dunning/{dunningId:D}/suspend",
            new { });
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Entitlement ent = await db.Entitlements.FirstAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Suspended, ent.Status);
            DunningCase dunning = await db.DunningCases.FirstAsync(x => x.Id == dunningId);
            Assert.Equal(DunningCaseStatus.Exhausted, dunning.Status);
        }

        using HttpResponseMessage restore = await financeClient.PostAsJsonAsync(
            $"/api/admin/v1/finance/dunning/{dunningId:D}/restore",
            new { });
        Assert.Equal(HttpStatusCode.OK, restore.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Entitlement ent = await db.Entitlements.FirstAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Active, ent.Status);

            IBillingNotificationDeliveryService delivery = scope.ServiceProvider.GetRequiredService<IBillingNotificationDeliveryService>();
            int delivered = await delivery.DeliverPendingAsync();
            Assert.True(delivered >= 1);
            Assert.True(await db.BillingNotificationHooks.AnyAsync(
                x => x.OrganizationId == auth.DefaultOrganizationId && x.DeliveredUtc != null));
        }
    }

    private HttpClient Authed(string token)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private async Task<CheckoutDto> StartCheckoutAsync(HttpClient authed, Guid orgId, CatalogSlice catalog)
    {
        using HttpResponseMessage checkoutResponse = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{orgId}/checkout",
            new { planId = catalog.PlanId, priceId = catalog.PriceId });
        Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
        CheckoutDto? checkout = await checkoutResponse.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);
        return checkout;
    }

    private static async Task CompleteTestCheckoutAsync(HttpClient authed, Guid orgId, Guid checkoutSessionId)
    {
        using HttpResponseMessage complete = await authed.PostAsync(
            $"/api/portal/v1/organizations/{orgId}/checkout/{checkoutSessionId}/complete-test",
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
    }

    private async Task<HttpResponseMessage> PostWebhookAsync(string body)
    {
        string signature = ComputeHmacHex(body, WebhookSecret);
        HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ecosystem/v1/payments/webhook")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("X-UMBFY-Test-Signature", signature);
        return await client.SendAsync(request);
    }

    private static string BuildInvoiceWebhook(
        string eventId,
        string type,
        Guid organizationId,
        Guid subscriptionId,
        string invoiceRef,
        string paymentRef,
        string invoiceNumber,
        long totalMinor,
        long amountPaidMinor,
        string? failureCategory = null) =>
        JsonSerializer.Serialize(new
        {
            eventId,
            type,
            organizationId = organizationId.ToString("D"),
            subscriptionId = subscriptionId.ToString("D"),
            providerSubscriptionReference = subscriptionId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerPaymentReference = paymentRef,
            invoiceNumber,
            currency = "GBP",
            subtotalMinor = totalMinor,
            taxMinor = 0L,
            discountMinor = 0L,
            totalMinor,
            amountPaidMinor,
            hostedInvoiceUrl = $"https://invoice.stripe.com/i/{invoiceRef}",
            failureCategory,
            periodStart = DateTimeOffset.UtcNow,
            periodEnd = DateTimeOffset.UtcNow.AddMonths(1),
        });

    private static string ComputeHmacHex(string body, string secret)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, bodyBytes)).ToLowerInvariant();
    }

    private async Task EnsureOperatorAsync(string email, string password, OperatorRole role)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        string normalized = email.Trim().ToLowerInvariant();
        UmbfyOperator? existing = await db.UmbfyOperators.FirstOrDefaultAsync(x => x.Email == normalized);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string hash, string salt) = hasher.Hash(password);
        if (existing is not null)
        {
            existing.Role = role;
            existing.Status = OperatorStatus.Active;
            existing.PasswordHash = hash;
            existing.PasswordSalt = salt;
            existing.UpdatedUtc = now;
            await db.SaveChangesAsync();
            return;
        }

        db.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = normalized,
            DisplayName = role.ToString(),
            PasswordHash = hash,
            PasswordSalt = salt,
            Role = role,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
    }

    private static async Task<AdminAuthDto> LoginOperatorAsync(HttpClient client, string email, string password)
    {
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AdminAuthDto? auth = await login.Content.ReadFromJsonAsync<AdminAuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private async Task<CatalogSlice> LoadActiveCatalogAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Product product = await db.Products.AsNoTracking()
            .FirstAsync(x => x.Status == ProductCatalogStatus.Active && x.Code == "content-guard");
        ProductPlan plan = await db.ProductPlans.AsNoTracking()
            .FirstAsync(x => x.ProductId == product.Id && x.IsActive);
        ProductPrice price = await db.ProductPrices.AsNoTracking()
            .FirstAsync(x => x.PlanId == plan.Id && x.Status == ProductPriceStatus.Active);
        return new CatalogSlice(product.Id, plan.Id, price.Id, price.AmountMinor);
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string org,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName = org });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        string token = Uri.UnescapeDataString(match.Groups[1].Value);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private sealed record CatalogSlice(Guid ProductId, Guid PlanId, Guid PriceId, long AmountMinor);

    private sealed class AuthDto
    {
        public string AccessToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }
    }

    private sealed class AdminAuthDto
    {
        public string AccessToken { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;
    }

    private sealed class CheckoutDto
    {
        public Guid CheckoutSessionId { get; set; }

        public Guid? SubscriptionId { get; set; }
    }
}
