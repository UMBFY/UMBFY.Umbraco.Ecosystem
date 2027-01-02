using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

[Collection(PortalApiTestCollection.Name)]
public sealed class CommerceApiTests
{
    private const string WebhookSecret = "test-webhook-secret";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly PortalApiFactory _factory;

    public CommerceApiTests(PortalApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Catalog_Lists_Active_Products_Hides_Inactive_And_Returns_Plans_Prices()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"catalog-{Guid.NewGuid():N}@example.com",
            "Catalog User",
            "Catalog Org",
            "Password12345!");

        Guid draftProductId = Guid.NewGuid();
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            string draftSuffix = Guid.NewGuid().ToString("N")[..12];
            db.Products.Add(new Product
            {
                Id = draftProductId,
                Code = $"draft-{draftSuffix}",
                Sku = $"UMB-DRAFT-{draftSuffix}",
                Name = "Draft Hidden Product",
                Status = ProductCatalogStatus.Draft,
                PackageId = "UMBFY.Umbraco.Draft",
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        using var authed = CreateAuthedClient(auth.AccessToken);

        using HttpResponseMessage productsResponse = await authed.GetAsync("/api/portal/v1/products");
        Assert.Equal(HttpStatusCode.OK, productsResponse.StatusCode);
        List<ProductDto>? products = await productsResponse.Content.ReadFromJsonAsync<List<ProductDto>>(JsonOptions);
        Assert.NotNull(products);
        Assert.Contains(products, p => p.Code is "content-guard" or "collaboration");
        Assert.DoesNotContain(products, p => p.Id == draftProductId);
        Assert.DoesNotContain(products, p => p.Status.Equals("Draft", StringComparison.OrdinalIgnoreCase));

        ProductDto active = products.First(p => p.Code == "content-guard");
        using HttpResponseMessage plansResponse = await authed.GetAsync(
            $"/api/portal/v1/products/{active.Id}/plans");
        Assert.Equal(HttpStatusCode.OK, plansResponse.StatusCode);
        List<PlanDto>? plans = await plansResponse.Content.ReadFromJsonAsync<List<PlanDto>>(JsonOptions);
        Assert.NotNull(plans);
        Assert.NotEmpty(plans);
        Assert.Contains(plans, p => p.Prices.Count > 0);
        Assert.All(plans, p => Assert.Equal("Active", p.Status, ignoreCase: true));
        Assert.Contains(plans.SelectMany(p => p.Prices), price => price.Currency == "GBP" && price.AmountMinorUnits > 0);
    }

    [Fact]
    public async Task Checkout_Authorized_Unauthorized_Inactive_Plan_And_Amount_Ignored()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(
            client,
            $"chk-a-{Guid.NewGuid():N}@example.com",
            "Alice Checkout",
            "Alice Checkout Org",
            "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(
            client,
            $"chk-b-{Guid.NewGuid():N}@example.com",
            "Bob Checkout",
            "Bob Checkout Org",
            "Password12345!");

        CatalogSlice catalog = await LoadActiveCatalogAsync();
        Guid inactivePlanId = Guid.NewGuid();
        Guid inactivePriceId = Guid.NewGuid();
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.ProductPlans.Add(new ProductPlan
            {
                Id = inactivePlanId,
                ProductId = catalog.ProductId,
                Code = $"inactive-{Guid.NewGuid():N}"[..20],
                Name = "Inactive Plan",
                BillingType = BillingType.Subscription,
                BillingInterval = BillingInterval.Monthly,
                TrialDays = 0,
                InstallationLimit = 1,
                EntitlementType = "content-guard",
                IsActive = false,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.ProductPrices.Add(new ProductPrice
            {
                Id = inactivePriceId,
                PlanId = inactivePlanId,
                Currency = "GBP",
                AmountMinor = 9999,
                BillingInterval = BillingInterval.Monthly,
                Status = ProductPriceStatus.Active,
                EffectiveFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        using var aliceClient = CreateAuthedClient(alice.AccessToken);
        using HttpResponseMessage okCheckout = await aliceClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/checkout",
            new
            {
                planId = catalog.PlanId,
                priceId = catalog.PriceId,
                amount = 1L,
                startTrial = false,
            });
        Assert.Equal(HttpStatusCode.OK, okCheckout.StatusCode);
        CheckoutDto? checkout = await okCheckout.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);
        Assert.NotEqual(Guid.Empty, checkout.CheckoutSessionId);
        Assert.False(string.IsNullOrWhiteSpace(checkout.CheckoutUrl));

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            CheckoutSession session = await db.CheckoutSessions.FirstAsync(x => x.Id == checkout.CheckoutSessionId);
            Assert.Equal(catalog.PriceId, session.PriceId);
            Assert.Equal(catalog.PlanId, session.PlanId);
            OrgSubscription? pending = await db.OrgSubscriptions
                .FirstOrDefaultAsync(x => x.Id == checkout.SubscriptionId);
            Assert.NotNull(pending);
            Assert.Equal(catalog.PriceId, pending.PriceId);
            Assert.Equal(SubscriptionStatus.Pending, pending.Status);
        }

        using var bobClient = CreateAuthedClient(bob.AccessToken);
        using HttpResponseMessage forbidden = await bobClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/checkout",
            new { planId = catalog.PlanId, priceId = catalog.PriceId });
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using HttpResponseMessage inactive = await aliceClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/checkout",
            new { planId = inactivePlanId, priceId = inactivePriceId });
        Assert.Equal(HttpStatusCode.BadRequest, inactive.StatusCode);
    }

    [Fact]
    public async Task Webhook_Valid_Invalid_And_Duplicate_Event_Idempotent()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"wh-{Guid.NewGuid():N}@example.com",
            "Webhook User",
            "Webhook Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();

        using var authed = CreateAuthedClient(auth.AccessToken);
        using HttpResponseMessage checkoutResponse = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout",
            new { planId = catalog.PlanId, priceId = catalog.PriceId });
        Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
        CheckoutDto? checkout = await checkoutResponse.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);

        DateTimeOffset periodStart = DateTimeOffset.UtcNow;
        DateTimeOffset periodEnd = periodStart.AddMonths(1);
        string eventId = $"evt_{Guid.NewGuid():N}";
        string body = BuildWebhookBody(
            eventId,
            checkout.CheckoutSessionId,
            checkout.SubscriptionId ?? Guid.Empty,
            auth.DefaultOrganizationId,
            periodStart,
            periodEnd);

        using HttpResponseMessage badSig = await PostWebhookAsync(body, "deadbeef");
        Assert.Equal(HttpStatusCode.Unauthorized, badSig.StatusCode);

        string signature = ComputeHmacHex(body, WebhookSecret);
        using HttpResponseMessage first = await PostWebhookAsync(body, signature);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using HttpResponseMessage second = await PostWebhookAsync(body, signature);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription subscription = await db.OrgSubscriptions
                .FirstAsync(x => x.Id == checkout.SubscriptionId);
            Assert.Equal(SubscriptionStatus.Active, subscription.Status);

            int entitlementCount = await db.Entitlements.CountAsync(
                x => x.OrganizationId == auth.DefaultOrganizationId
                    && x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == subscription.Id);
            Assert.Equal(1, entitlementCount);

            int processed = await db.ProcessedPaymentEvents.CountAsync(
                x => x.ProviderEventId == eventId);
            Assert.Equal(1, processed);
        }
    }

    [Fact]
    public async Task FullFlow_Register_Checkout_CompleteTest_Assign_License_Duplicate_No_Second_Entitlement()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"flow-{Guid.NewGuid():N}@example.com",
            "Flow User",
            "Flow Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();

        using var authed = CreateAuthedClient(auth.AccessToken);

        using HttpResponseMessage productsResponse = await authed.GetAsync("/api/portal/v1/products");
        Assert.Equal(HttpStatusCode.OK, productsResponse.StatusCode);
        List<ProductDto>? products = await productsResponse.Content.ReadFromJsonAsync<List<ProductDto>>(JsonOptions);
        Assert.NotNull(products);
        Assert.Contains(products, p => p.Id == catalog.ProductId);

        using HttpResponseMessage checkoutResponse = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout",
            new { planId = catalog.PlanId, priceId = catalog.PriceId });
        Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
        CheckoutDto? checkout = await checkoutResponse.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);

        using HttpResponseMessage complete = await authed.PostAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout/{checkout.CheckoutSessionId}/complete-test",
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);

        using HttpResponseMessage subscriptionsResponse = await authed.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/subscriptions");
        Assert.Equal(HttpStatusCode.OK, subscriptionsResponse.StatusCode);
        List<SubscriptionDto>? subscriptions =
            await subscriptionsResponse.Content.ReadFromJsonAsync<List<SubscriptionDto>>(JsonOptions);
        Assert.NotNull(subscriptions);
        SubscriptionDto activeSub = Assert.Single(subscriptions, s => s.Id == checkout.SubscriptionId);
        Assert.Equal("Active", activeSub.Status, ignoreCase: true);

        using HttpResponseMessage entitlementsResponse = await authed.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements");
        Assert.Equal(HttpStatusCode.OK, entitlementsResponse.StatusCode);
        List<EntitlementDto>? entitlements =
            await entitlementsResponse.Content.ReadFromJsonAsync<List<EntitlementDto>>(JsonOptions);
        Assert.NotNull(entitlements);
        EntitlementDto entitlement = Assert.Single(
            entitlements,
            e => e.OrgSubscriptionId == checkout.SubscriptionId);
        Assert.Equal("Active", entitlement.Status, ignoreCase: true);

        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Flow Install Org",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.ContentGuard", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, installReg.StatusCode);
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Installation entity = await db.Installations.FirstAsync(x => x.Id == installation.InstallationId);
            entity.OrganizationId = auth.DefaultOrganizationId;
            entity.DisplayName = "Flow Prod";
            await db.SaveChangesAsync();
        }

        using HttpResponseMessage assign = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlement.Id}/assignments",
            new { installationId = installation.InstallationId });
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        AssignmentDto? assignment = await assign.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions);
        Assert.NotNull(assignment);
        Assert.NotNull(assignment.LicenseId);
        Assert.NotEqual(Guid.Empty, assignment.LicenseId.Value);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            License license = await db.Licenses.FirstAsync(x => x.Id == assignment.LicenseId);
            Assert.Equal(LicenseStatus.Active, license.Status);
            Assert.Equal(installation.InstallationId, license.InstallationId);
            Assert.Equal(entitlement.Id, license.EntitlementId);
        }

        using HttpResponseMessage completeAgain = await authed.PostAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout/{checkout.CheckoutSessionId}/complete-test",
            null);
        Assert.Equal(HttpStatusCode.OK, completeAgain.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            int entitlementCount = await db.Entitlements.CountAsync(
                x => x.OrganizationId == auth.DefaultOrganizationId
                    && x.SourceType == EntitlementSourceType.Subscription
                    && x.SourceId == checkout.SubscriptionId);
            Assert.Equal(1, entitlementCount);
        }
    }

    [Fact]
    public async Task OneTime_TestCheckout_RequiresVerifiedPayment_CreatesPerpetualLicense_AndCannotReplay()
    {
        using HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client, $"purchase-{Guid.NewGuid():N}@example.com", "Purchase User", "Purchase Org", "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        Guid planId = Guid.NewGuid();
        Guid priceId = Guid.NewGuid();
        const long amount = 15900;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            var plan = new ProductPlan
            {
                Id = planId,
                ProductId = catalog.ProductId,
                Code = $"purchase-test-{planId:N}"[..32],
                Name = "ZZZ Perpetual Test",
                BillingType = BillingType.PerpetualPurchase,
                BillingInterval = BillingInterval.None,
                TrialDays = 7,
                InstallationLimit = 1,
                EntitlementType = "content-guard",
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            plan.ApplyStatus(ProductPlanStatus.Active);
            db.ProductPlans.Add(plan);
            db.ProductPrices.Add(new ProductPrice
            {
                Id = priceId,
                PlanId = planId,
                Currency = "GBP",
                AmountMinor = amount,
                BillingInterval = BillingInterval.None,
                Status = ProductPriceStatus.Active,
                EffectiveFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        using HttpClient authed = CreateAuthedClient(auth.AccessToken);
        string checkoutPath = $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout";
        using HttpResponseMessage trial = await authed.PostAsJsonAsync(
            checkoutPath, new { planId, priceId, startTrial = true });
        Assert.Equal(HttpStatusCode.BadRequest, trial.StatusCode);

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            checkoutPath, new { planId, priceId, amount = 1L });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        CheckoutDto? checkout = await response.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);
        Assert.Null(checkout.SubscriptionId);
        Assert.NotNull(checkout.PurchaseId);
        Guid purchaseId = checkout.PurchaseId.Value;
        Guid checkoutId = checkout.CheckoutSessionId;
        Assert.NotEqual(Guid.Empty, purchaseId);
        string paymentRef = $"pi_test_purchase_{checkoutId:N}";
        string invoiceRef = $"in_test_purchase_{checkoutId:N}";
        string purchasesPath = $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/purchases";
        string detailPath = $"{purchasesPath}/{purchaseId:D}";
        using HttpResponseMessage pendingListResponse = await authed.GetAsync(purchasesPath + "?skip=-1&take=500");
        Assert.Equal(HttpStatusCode.OK, pendingListResponse.StatusCode);
        PurchasePageDto? pendingList = await pendingListResponse.Content.ReadFromJsonAsync<PurchasePageDto>(JsonOptions);
        Assert.NotNull(pendingList);
        Assert.Equal(purchaseId, Assert.Single(pendingList.Items).Id);
        Assert.Equal("Pending", pendingList.Items[0].Status);
        PurchaseDetailDto? pendingDetail = await authed.GetFromJsonAsync<PurchaseDetailDto>(detailPath, JsonOptions);
        Assert.NotNull(pendingDetail);
        Assert.Equal("NotRecorded", pendingDetail.PaymentVerification);
        Assert.Equal("Pending", pendingDetail.CheckoutStatus);
        Assert.Null(pendingDetail.InvoiceId);
        Assert.Null(pendingDetail.PaidMinor);
        Assert.Null(pendingDetail.EntitlementId);

        AuthDto outsider = await RegisterVerifyLoginAsync(client,
            $"foreign-purchase-{Guid.NewGuid():N}@example.com", "Other User", "Other Org", "Password12345!");
        using HttpClient foreign = CreateAuthedClient(outsider.AccessToken);
        using HttpResponseMessage forbiddenList = await foreign.GetAsync(purchasesPath);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenList.StatusCode);
        using HttpResponseMessage forbiddenDetail = await foreign.GetAsync(detailPath);
        Assert.Equal(HttpStatusCode.NotFound, forbiddenDetail.StatusCode);
        using HttpResponseMessage wrongOrg = await foreign.GetAsync(
            $"/api/portal/v1/organizations/{outsider.DefaultOrganizationId}/purchases/{purchaseId:D}");
        Assert.Equal(HttpStatusCode.NotFound, wrongOrg.StatusCode);
        using HttpResponseMessage noAdmin = await authed.GetAsync($"/api/admin/v1/finance/purchases/{purchaseId:D}");
        Assert.Equal(HttpStatusCode.Unauthorized, noAdmin.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Purchase pending = await db.Purchases.SingleAsync(x => x.Id == purchaseId);
            Assert.Equal(PurchaseStatus.Pending, pending.Status);
            Assert.Equal(auth.DefaultOrganizationId, pending.OrganizationId);
            Assert.Equal(planId, pending.PlanId);
            Assert.Equal(priceId, pending.PriceId);
            Assert.False(await db.Entitlements.AnyAsync(x => x.SourceId == purchaseId));
            Assert.False(await db.OrgSubscriptions.AnyAsync(x => x.OrganizationId == auth.DefaultOrganizationId));
        }

        string PaymentBody(string eventId, Guid organizationId, long paid, string currency = "GBP",
            string type = "purchase.completed", string? providerSession = null) => JsonSerializer.Serialize(new
        {
            eventId,
            type,
            checkoutSessionId = checkoutId.ToString("D"),
            providerCheckoutSessionReference = providerSession ?? checkoutId.ToString("N"),
            organizationId = organizationId.ToString("D"),
            providerInvoiceReference = invoiceRef,
            providerPaymentReference = paymentRef,
            currency,
            subtotalMinor = amount,
            totalMinor = amount,
            taxMinor = 0L,
            discountMinor = 0L,
            amountPaidMinor = paid,
        });

        string valid = PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount);
        using HttpResponseMessage badSignature = await PostWebhookAsync(valid, "deadbeef");
        Assert.Equal(HttpStatusCode.Unauthorized, badSignature.StatusCode);

        foreach (string invalid in new[]
        {
            PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount - 1),
            PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount, "USD"),
            PaymentBody($"evt_{Guid.NewGuid():N}", Guid.NewGuid(), amount),
            PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount, providerSession: "wrong"),
            PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount, type: "checkout.completed"),
        })
        {
            using HttpResponseMessage rejected = await PostWebhookAsync(invalid, ComputeHmacHex(invalid, WebhookSecret));
            Assert.Equal(HttpStatusCode.Unauthorized, rejected.StatusCode);
        }

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Assert.Equal(PurchaseStatus.Pending, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
            Assert.False(await db.Entitlements.AnyAsync(x => x.SourceId == purchaseId));
            Assert.False(await db.Invoices.AnyAsync(x => x.PurchaseId == purchaseId));
        }

        string completePath = $"{checkoutPath}/{checkoutId}/complete-test";
        using HttpResponseMessage completed = await authed.PostAsync(completePath, null);
        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);

        // A different event ID with the same verified payment cannot grant again or rewrite the ledger.
        using HttpResponseMessage replay = await PostWebhookAsync(valid, ComputeHmacHex(valid, WebhookSecret));
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        using HttpResponseMessage completedAgain = await authed.PostAsync(completePath, null);
        Assert.Equal(HttpStatusCode.OK, completedAgain.StatusCode);

        Guid entitlementId;
        Guid purchasePaymentId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Purchase purchase = await db.Purchases.SingleAsync(x => x.Id == purchaseId);
            Assert.Equal(PurchaseStatus.Completed, purchase.Status);
            Assert.Equal(paymentRef, purchase.ProviderReference);
            Assert.NotNull(purchase.PurchasedUtc);
            CheckoutSession session = await db.CheckoutSessions.SingleAsync(x => x.Id == checkoutId);
            Assert.Equal("Completed", session.Status);
            Entitlement entitlement = await db.Entitlements.SingleAsync(x =>
                x.SourceType == EntitlementSourceType.Purchase && x.SourceId == purchaseId);
            entitlementId = entitlement.Id;
            Assert.Equal(EntitlementStatus.Active, entitlement.Status);
            Assert.Null(entitlement.ValidUntilUtc);
            Assert.Equal(1, entitlement.InstallationLimit);
            Invoice invoice = await db.Invoices.SingleAsync(x => x.PurchaseId == purchaseId);
            Assert.Null(invoice.SubscriptionId);
            Assert.Equal(InvoiceStatus.Paid, invoice.Status);
            Assert.Equal(amount, invoice.AmountPaidMinor);
            PaymentRecord payment = await db.PaymentRecords.SingleAsync(x => x.InvoiceId == invoice.Id);
            Assert.Equal(PaymentRecordStatus.Succeeded, payment.Status);
            Assert.Equal(amount, payment.AmountMinor);
            purchasePaymentId = payment.Id;
            Assert.False(await db.OrgSubscriptions.AnyAsync(x => x.OrganizationId == auth.DefaultOrganizationId));
            Assert.Equal(1, await db.CommercialOutboxMessages.CountAsync(
                x => x.AggregateId == entitlementId && x.Type == "EntitlementActivated"));
        }

        using HttpResponseMessage detailResponse = await authed.GetAsync(detailPath);
        Assert.Equal(HttpStatusCode.OK, detailResponse.StatusCode);
        string detailJson = await detailResponse.Content.ReadAsStringAsync();
        Assert.DoesNotContain(paymentRef, detailJson, StringComparison.Ordinal);
        Assert.DoesNotContain("checkoutUrl", detailJson, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("refundPaymentId", detailJson, StringComparison.OrdinalIgnoreCase);
        PurchaseDetailDto? confirmedDetail = JsonSerializer.Deserialize<PurchaseDetailDto>(detailJson, JsonOptions);
        Assert.NotNull(confirmedDetail);
        Assert.Equal("Completed", confirmedDetail.Purchase.Status);
        Assert.Equal("VerifiedLedger", confirmedDetail.PaymentVerification);
        Assert.Equal(amount, confirmedDetail.PaidMinor);
        Assert.Equal(entitlementId, confirmedDetail.EntitlementId);
        Assert.Equal("Active", confirmedDetail.EntitlementStatus);

        Guid installationId = await RegisterInstallationForOrgAsync(client, auth.DefaultOrganizationId, "Perpetual");
        using HttpResponseMessage assigned = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlementId}/assignments",
            new { installationId });
        Assert.Equal(HttpStatusCode.OK, assigned.StatusCode);
        AssignmentDto? assignment = await assigned.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions);
        Assert.NotNull(assignment);
        Assert.NotNull(assignment.LicenseId);
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            License license = await db.Licenses.SingleAsync(x => x.Id == assignment.LicenseId);
            Assert.Equal(LicenseStatus.Active, license.Status);
            Assert.Null(license.ValidToUtc);
        }

        using HttpClient finance = _factory.CreateClient();
        finance.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateFinanceTokenAsync(_factory.Services, client));
        string financeDetailPath = $"/api/admin/v1/finance/purchases/{purchaseId:D}";
        AdminPurchaseDetailDto? financeDetail = await finance.GetFromJsonAsync<AdminPurchaseDetailDto>(financeDetailPath, JsonOptions);
        Assert.NotNull(financeDetail);
        Assert.True(financeDetail.CanRequestFullRefund);
        Assert.Equal(purchasePaymentId, financeDetail.RefundPaymentId);
        Assert.Equal(amount, financeDetail.FullRefundAmountMinor);
        PurchasePageDto? operatorPurchases = await finance.GetFromJsonAsync<PurchasePageDto>("/api/admin/v1/finance/purchases?take=100", JsonOptions);
        Assert.NotNull(operatorPurchases);
        Assert.Contains(operatorPurchases.Items, x => x.Id == purchaseId);
        using HttpClient support = _factory.CreateClient();
        support.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            await CreateFinanceTokenAsync(_factory.Services, client, OperatorRole.Support));
        using HttpResponseMessage forbiddenFinance = await support.GetAsync(financeDetailPath);
        Assert.Equal(HttpStatusCode.Forbidden, forbiddenFinance.StatusCode);
        string refundPath = $"/api/admin/v1/finance/payments/{purchasePaymentId:D}/refunds";
        using HttpResponseMessage partial = await finance.PostAsJsonAsync(refundPath,
            new { amountMinor = amount - 1, reason = "partial not supported" });
        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        using HttpResponseMessage full = await finance.PostAsJsonAsync(refundPath,
            new { amountMinor = amount, reason = "full purchase refund" });
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        AdminRefundSummaryDto? refunded = await full.Content.ReadFromJsonAsync<AdminRefundSummaryDto>(JsonOptions);
        Assert.NotNull(refunded);
        Assert.Equal("Succeeded", refunded.Status);
        string RefundBody(string type, long total, string currency = "GBP") => JsonSerializer.Serialize(new
        {
            eventId = $"evt_{Guid.NewGuid():N}",
            type,
            providerPaymentReference = paymentRef,
            providerRefundReference = refunded.ProviderRefundReference,
            totalMinor = total,
            currency,
        });
        foreach (string body in new[] { RefundBody("refund.succeeded", amount), RefundBody("refund.created", amount) })
        {
            using HttpResponseMessage duplicate = await PostWebhookAsync(body, ComputeHmacHex(body, WebhookSecret));
            Assert.Equal(HttpStatusCode.OK, duplicate.StatusCode);
        }

        string wrong = RefundBody("refund.succeeded", amount, "USD");
        using HttpResponseMessage rejectedRefund = await PostWebhookAsync(wrong, ComputeHmacHex(wrong, WebhookSecret));
        Assert.Equal(HttpStatusCode.Unauthorized, rejectedRefund.StatusCode);
        PurchaseDetailDto? refundedDetail = await authed.GetFromJsonAsync<PurchaseDetailDto>(detailPath, JsonOptions);
        Assert.NotNull(refundedDetail);
        Assert.Equal("Refunded", refundedDetail.Purchase.Status);
        Assert.Equal("VerifiedLedger", refundedDetail.PaymentVerification);
        Assert.Equal("Revoked", refundedDetail.EntitlementStatus);
        Assert.Equal("Revoked", Assert.Single(refundedDetail.Licenses).Status);
        Assert.Equal(amount, refundedDetail.RefundedMinor);
        Assert.Equal("Succeeded", Assert.Single(refundedDetail.Refunds).Status);
        AdminPurchaseDetailDto? refundedAdmin = await finance.GetFromJsonAsync<AdminPurchaseDetailDto>(financeDetailPath, JsonOptions);
        Assert.NotNull(refundedAdmin);
        Assert.False(refundedAdmin.CanRequestFullRefund);
        Assert.Null(refundedAdmin.RefundPaymentId);
        string repeatCheckout = PaymentBody($"evt_{Guid.NewGuid():N}", auth.DefaultOrganizationId, amount);
        using HttpResponseMessage lateCheckout = await PostWebhookAsync(repeatCheckout, ComputeHmacHex(repeatCheckout, WebhookSecret));
        Assert.Equal(HttpStatusCode.OK, lateCheckout.StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Assert.Equal(PurchaseStatus.Refunded, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
            Invoice invoice = await db.Invoices.SingleAsync(x => x.PurchaseId == purchaseId);
            Assert.Equal(InvoiceStatus.Refunded, invoice.Status);
            Assert.Equal(amount, invoice.AmountRefundedMinor);
            Assert.Equal(amount, (await db.PaymentRecords.SingleAsync(x => x.Id == purchasePaymentId)).AmountRefundedMinor);
            Assert.Equal(EntitlementStatus.Revoked, (await db.Entitlements.SingleAsync(x => x.Id == entitlementId)).Status);
            Assert.Equal(LicenseStatus.Revoked, (await db.Licenses.SingleAsync(x => x.Id == assignment.LicenseId)).Status);
            Assert.Single(await db.Refunds.Where(x => x.PaymentId == purchasePaymentId).ToListAsync());
        }
    }

    [Fact]
    public async Task StripeSandbox_Purchase_RequiresSyncedPriceAndPaidProviderProof()
    {
        using var rootFactory = new PortalApiFactory();
        var handler = new SandboxStripeHandler();
        using var factory = rootFactory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.PostConfigure<EcosystemCommerceOptions>(options =>
            {
                options.Provider = "Stripe";
                options.StripeSecretKey = "sk_" + "test_" + "fixture_only";
                options.StripeWebhookSecret = SandboxStripeHandler.SigningSecret;
            });
            services.AddHttpClient(nameof(StripePaymentProvider))
                .ConfigurePrimaryHttpMessageHandler(() => handler);
        }));
        using HttpClient client = factory.CreateClient();
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            var live = new StripePaymentProvider(Options.Create(new EcosystemCommerceOptions
            {
                Provider = "Stripe",
                StripeSecretKey = "sk_" + "live_" + "fixture_only",
                StripeWebhookSecret = SandboxStripeHandler.SigningSecret,
            }), scope.ServiceProvider.GetRequiredService<IHttpClientFactory>(),
                scope.ServiceProvider.GetRequiredService<IHostEnvironment>());
            Assert.False(live.SupportsSandboxPurchases);
            await Assert.ThrowsAsync<InvalidOperationException>(() => live.CreateCheckoutSessionAsync(
                new CreateCheckoutSessionRequest
                {
                    CheckoutSessionId = Guid.NewGuid(),
                    PurchaseId = Guid.NewGuid(),
                    OrganizationId = Guid.NewGuid(),
                    ProductId = Guid.NewGuid(),
                    PlanId = Guid.NewGuid(),
                    PriceId = Guid.NewGuid(),
                    SuccessUrl = "https://portal.example.com/checkout-complete",
                    CancelUrl = "https://portal.example.com/products",
                }));
            Assert.Equal(0, handler.PostCount);
        }

        AuthDto auth = await RegisterVerifyLoginAsync(
            client, $"stripe-purchase-{Guid.NewGuid():N}@example.com", "Stripe Sandbox", "Stripe Org", "Password12345!");
        Guid productId = Guid.NewGuid();
        Guid planId = Guid.NewGuid();
        Guid priceId = Guid.NewGuid();
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.Products.Add(new Product
            {
                Id = productId,
                Code = $"sandbox-{productId:N}",
                Sku = $"SANDBOX-{productId:N}",
                Name = "Sandbox test product",
                PackageId = "UMBFY.Umbraco.ContentGuard",
                Status = ProductCatalogStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            var plan = new ProductPlan
            {
                Id = planId,
                ProductId = productId,
                Code = "perpetual",
                Name = "Perpetual test",
                BillingType = BillingType.PerpetualPurchase,
                BillingInterval = BillingInterval.None,
                InstallationLimit = 1,
                EntitlementType = "content-guard",
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            plan.ApplyStatus(ProductPlanStatus.Active);
            db.ProductPlans.Add(plan);
            db.ProductPrices.Add(new ProductPrice
            {
                Id = priceId,
                PlanId = planId,
                Currency = "GBP",
                AmountMinor = SandboxStripeHandler.Amount,
                BillingInterval = BillingInterval.None,
                Status = ProductPriceStatus.Active,
                EffectiveFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        using HttpClient customer = factory.CreateClient();
        customer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        string checkoutPath = $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout";
        var checkoutBody = new
        {
            planId, priceId,
            successUrl = "https://portal.example.com/checkout-complete",
            cancelUrl = "https://portal.example.com/products",
        };
        using HttpResponseMessage unsynced = await customer.PostAsJsonAsync(checkoutPath, checkoutBody);
        Assert.Equal(HttpStatusCode.BadRequest, unsynced.StatusCode);
        Assert.Equal(0, handler.PostCount);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.PaymentProviderCatalogMappings.Add(new PaymentProviderCatalogMapping
            {
                Id = Guid.NewGuid(),
                Provider = "Stripe",
                ProviderMode = PaymentProviderMode.Test,
                ProductId = productId,
                PriceId = priceId,
                ProviderPriceReference = SandboxStripeHandler.PriceReference,
                IdempotencyKey = $"stripe-test-{priceId:N}",
                SyncStatus = ProviderCatalogSyncStatus.Synced,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        using HttpResponseMessage started = await customer.PostAsJsonAsync(checkoutPath, checkoutBody);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        CheckoutDto? checkout = await started.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);
        Assert.NotNull(checkout.PurchaseId);
        Guid purchaseId = checkout.PurchaseId.Value;
        Assert.Null(checkout.SubscriptionId);
        Assert.Equal(1, handler.PostCount);
        Assert.Equal("payment", handler.Form["mode"]);
        Assert.Equal(SandboxStripeHandler.PriceReference, handler.Form["line_items[0][price]"]);
        Assert.Equal("card", handler.Form["payment_method_types[0]"]);
        Assert.Equal(purchaseId.ToString("D"), handler.Form["payment_intent_data[metadata][umbfyPurchaseId]"]);
        Assert.DoesNotContain(handler.Form.Keys, key => key.Contains("recurring", StringComparison.Ordinal));

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Purchase purchase = await db.Purchases.SingleAsync(x => x.Id == purchaseId);
            Assert.Equal(PurchaseStatus.Pending, purchase.Status);
            Assert.Equal(SandboxStripeHandler.PriceReference, purchase.ProviderReference);
            Assert.False(await db.Entitlements.AnyAsync(x => x.SourceId == purchaseId));
            // Provider payment can complete before the local expiry but its signed webhook may arrive later.
            CheckoutSession session = await db.CheckoutSessions.SingleAsync(x => x.Id == checkout.CheckoutSessionId);
            session.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using HttpResponseMessage synthetic = await customer.PostAsync(
            $"{checkoutPath}/{checkout.CheckoutSessionId}/complete-test", null);
        Assert.Equal(HttpStatusCode.BadRequest, synthetic.StatusCode);

        async Task<HttpStatusCode> SendEventAsync(string body, bool stale = false, bool badSignature = false)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/ecosystem/v1/payments/webhook")
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            long timestamp = DateTimeOffset.UtcNow.AddMinutes(stale ? -20 : 0).ToUnixTimeSeconds();
            string signature = badSignature ? "bad" : ComputeHmacHex($"{timestamp}.{body}", SandboxStripeHandler.SigningSecret);
            request.Headers.TryAddWithoutValidation("Stripe-Signature", $"t={timestamp},v1=wrong,v1={signature}");
            using HttpResponseMessage response = await client.SendAsync(request);
            return response.StatusCode;
        }

        string paidEvent = handler.Event("paid");
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent, badSignature: true));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent, stale: true));
        Assert.Equal(HttpStatusCode.OK, await SendEventAsync(handler.Event("unpaid")));
        Assert.Equal(0, handler.GetCount);

        handler.RetrievedAmount = SandboxStripeHandler.Amount - 1;
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent));
        handler.RetrievedAmount = SandboxStripeHandler.Amount;
        handler.RetrievedPriceReference = "price_incorrect";
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent));
        handler.RetrievedPriceReference = SandboxStripeHandler.PriceReference;
        handler.RefundedMinor = 1;
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent));
        handler.RefundedMinor = 0;
        handler.RetrievedOrganization = Guid.NewGuid().ToString("D");
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(paidEvent));
        handler.RetrievedOrganization = null;

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Assert.Equal(PurchaseStatus.Pending, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
            Assert.False(await db.Entitlements.AnyAsync(x => x.SourceId == purchaseId));
            Assert.False(await db.Invoices.AnyAsync(x => x.PurchaseId == purchaseId));
        }

        Assert.Equal(HttpStatusCode.OK, await SendEventAsync(paidEvent));
        Assert.Equal(HttpStatusCode.OK, await SendEventAsync(handler.Event("paid", "checkout.session.async_payment_succeeded")));
        Guid purchasePaymentId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Purchase purchase = await db.Purchases.SingleAsync(x => x.Id == purchaseId);
            Assert.Equal(PurchaseStatus.Completed, purchase.Status);
            Assert.Equal(SandboxStripeHandler.PaymentIntent, purchase.ProviderReference);
            Entitlement entitlement = await db.Entitlements.SingleAsync(x => x.SourceId == purchaseId);
            Assert.Equal(EntitlementSourceType.Purchase, entitlement.SourceType);
            Assert.Equal(EntitlementStatus.Active, entitlement.Status);
            Assert.Null(entitlement.ValidUntilUtc);
            Invoice invoice = await db.Invoices.SingleAsync(x => x.PurchaseId == purchaseId);
            Assert.Null(invoice.ProviderInvoiceReference);
            Assert.Equal(InvoiceStatus.Paid, invoice.Status);
            Assert.Equal(SandboxStripeHandler.Amount, invoice.AmountPaidMinor);
            PaymentRecord payment = await db.PaymentRecords.SingleAsync(x => x.InvoiceId == invoice.Id);
            purchasePaymentId = payment.Id;
            Assert.Equal(SandboxStripeHandler.PaymentIntent, payment.ProviderPaymentReference);
            Assert.Equal(PaymentRecordStatus.Succeeded, payment.Status);
            Assert.False(await db.OrgSubscriptions.AnyAsync(x => x.OrganizationId == auth.DefaultOrganizationId));
        }

        using HttpClient finance = factory.CreateClient();
        finance.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await CreateFinanceTokenAsync(factory.Services, client));
        string refundPath = $"/api/admin/v1/finance/payments/{purchasePaymentId:D}/refunds";
        using HttpResponseMessage partial = await finance.PostAsJsonAsync(refundPath,
            new { amountMinor = SandboxStripeHandler.Amount - 1, reason = "partial not supported" });
        Assert.Equal(HttpStatusCode.BadRequest, partial.StatusCode);
        using HttpResponseMessage full = await finance.PostAsJsonAsync(refundPath,
            new { amountMinor = SandboxStripeHandler.Amount, reason = "sandbox full refund" });
        Assert.Equal(HttpStatusCode.OK, full.StatusCode);
        Assert.Equal(1, handler.RefundPostCount);
        AdminPurchaseDetailDto? pendingRefund = await finance.GetFromJsonAsync<AdminPurchaseDetailDto>(
            $"/api/admin/v1/finance/purchases/{purchaseId:D}", JsonOptions);
        Assert.NotNull(pendingRefund);
        Assert.False(pendingRefund.CanRequestFullRefund);
        Assert.Equal("Pending", Assert.Single(pendingRefund.Detail.Refunds).Status);
        Assert.Equal("Active", pendingRefund.Detail.EntitlementStatus);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Assert.Equal(PurchaseStatus.Completed, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
            Assert.Equal(RefundStatus.Pending, (await db.Refunds.SingleAsync(x => x.PaymentId == purchasePaymentId)).Status);
        }

        handler.RefundState = "succeeded";
        string refundEvent = handler.RefundEvent();
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(refundEvent, stale: true));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendEventAsync(refundEvent, badSignature: true));
        Assert.Equal(HttpStatusCode.OK, await SendEventAsync(refundEvent));
        Assert.Equal(HttpStatusCode.OK, await SendEventAsync(handler.RefundEvent()));
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Assert.Equal(PurchaseStatus.Refunded, (await db.Purchases.SingleAsync(x => x.Id == purchaseId)).Status);
            Assert.Equal(EntitlementStatus.Revoked, (await db.Entitlements.SingleAsync(x => x.SourceId == purchaseId)).Status);
            Assert.Equal(InvoiceStatus.Refunded, (await db.Invoices.SingleAsync(x => x.PurchaseId == purchaseId)).Status);
            Assert.Equal(SandboxStripeHandler.Amount,
                (await db.PaymentRecords.SingleAsync(x => x.Id == purchasePaymentId)).AmountRefundedMinor);
            Assert.Equal(RefundStatus.Succeeded, (await db.Refunds.SingleAsync(x => x.PaymentId == purchasePaymentId)).Status);
        }
    }

    private static async Task<string> CreateFinanceTokenAsync(IServiceProvider services, HttpClient client,
        OperatorRole role = OperatorRole.Finance)
    {
        const string password = "FinancePass12!";
        string email = $"finance-purchase-{Guid.NewGuid():N}@umbfy.local";
        using (IServiceScope scope = services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
            (string hash, string salt) = hasher.Hash(password);
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.UmbfyOperators.Add(new UmbfyOperator
            {
                Id = Guid.NewGuid(),
                Email = email,
                DisplayName = "Finance",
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

        using HttpResponseMessage login = await client.PostAsJsonAsync("/api/admin/v1/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument document = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("accessToken").GetString()!;
    }

    private sealed class SandboxStripeHandler : HttpMessageHandler
    {
        public const string SigningSecret = "sandbox-fixture-only-webhook";
        public const string PriceReference = "price_sandbox_fixture";
        public const string PaymentIntent = "pi_sandbox_fixture";
        public const long Amount = 15900;
        private const string SessionId = "cs_test_sandbox_fixture";

        public int PostCount { get; private set; }
        public int RefundPostCount { get; private set; }
        public string RefundState { get; set; } = "pending";
        private Dictionary<string, string> RefundForm { get; set; } = [];
        public int GetCount { get; private set; }
        public Dictionary<string, string> Form { get; private set; } = [];
        public string RetrievedPriceReference { get; set; } = PriceReference;
        public long RetrievedAmount { get; set; } = Amount;
        public long RefundedMinor { get; set; }
        public string? RetrievedOrganization { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.NotNull(request.RequestUri);
            Assert.Equal("api.stripe.com", request.RequestUri.Host);
            if (request.Method == HttpMethod.Post && request.RequestUri.AbsolutePath == "/v1/refunds")
            {
                RefundPostCount++;
                Assert.NotNull(request.Content);
                RefundForm = QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
                Assert.Equal(PaymentIntent, RefundForm["payment_intent"]);
                Assert.Equal(Amount.ToString(System.Globalization.CultureInfo.InvariantCulture), RefundForm["amount"]);
                Assert.True(request.Headers.Contains("Idempotency-Key"));
                return JsonResponse(RefundObject());
            }

            if (request.Method == HttpMethod.Get && request.RequestUri.AbsolutePath == "/v1/refunds/re_sandbox_fixture")
            {
                return JsonResponse(RefundObject());
            }

            if (request.Method == HttpMethod.Post)
            {
                PostCount++;
                Assert.Equal("/v1/checkout/sessions", request.RequestUri.AbsolutePath);
                Assert.NotNull(request.Content);
                Form = QueryHelpers.ParseQuery(await request.Content.ReadAsStringAsync(cancellationToken))
                    .ToDictionary(pair => pair.Key, pair => pair.Value.ToString(), StringComparer.Ordinal);
                Assert.True(request.Headers.Contains("Idempotency-Key"));
                return JsonResponse(Session("open", "unpaid", Amount, PriceReference, null, 0, false));
            }

            Assert.Equal(HttpMethod.Get, request.Method);
            GetCount++;
            Assert.Equal($"/v1/checkout/sessions/{SessionId}", request.RequestUri.AbsolutePath);
            Assert.Contains("payment_intent.latest_charge", request.RequestUri.Query, StringComparison.Ordinal);
            return JsonResponse(Session("complete", "paid", RetrievedAmount, RetrievedPriceReference,
                RetrievedOrganization, RefundedMinor, true));
        }

        public string Event(string paymentStatus, string type = "checkout.session.completed") => JsonSerializer.Serialize(new
        {
            id = $"evt_{Guid.NewGuid():N}",
            type,
            livemode = false,
            data = new { @object = Session("complete", paymentStatus, Amount, PriceReference, null, 0, false) },
        });

        public string RefundEvent() => JsonSerializer.Serialize(new
        {
            id = $"evt_{Guid.NewGuid():N}",
            type = "refund.updated",
            livemode = false,
            data = new { @object = RefundObject() },
        });

        private object RefundObject() => new
        {
            id = "re_sandbox_fixture",
            @object = "refund",
            payment_intent = PaymentIntent,
            amount = Amount,
            currency = "gbp",
            status = RefundState,
            metadata = new Dictionary<string, string>
            {
                ["umbfyPurchaseId"] = RefundForm["metadata[umbfyPurchaseId]"],
                ["umbfyRefundId"] = RefundForm["metadata[umbfyRefundId]"],
            },
        };

        private object Session(string status, string paymentStatus, long amount, string price, string? organization,
            long refunded, bool expanded)
        {
            var metadata = new Dictionary<string, string>();
            foreach (string key in new[] { "checkoutSessionId", "umbfyPurchaseId", "organizationId", "productId", "planId", "priceId" })
            {
                metadata[key] = Form[$"metadata[{key}]"];
            }

            if (organization is not null)
            {
                metadata["organizationId"] = organization;
            }

            object intent = expanded
                ? new
                {
                    id = PaymentIntent,
                    livemode = false,
                    status = "succeeded",
                    amount_received = amount,
                    currency = "gbp",
                    latest_charge = new
                    {
                        livemode = false,
                        paid = true,
                        captured = true,
                        refunded = false,
                        disputed = false,
                        amount_refunded = refunded,
                        amount,
                        currency = "gbp",
                    },
                }
                : PaymentIntent;
            return new
            {
                id = SessionId,
                @object = "checkout.session",
                mode = "payment",
                livemode = false,
                status,
                payment_status = paymentStatus,
                client_reference_id = Form["client_reference_id"],
                metadata,
                amount_total = amount,
                amount_subtotal = amount,
                currency = "gbp",
                expires_at = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeSeconds(),
                url = "https://checkout.stripe.com/c/pay/test",
                payment_intent = intent,
                total_details = new { amount_tax = 0, amount_discount = 0, amount_shipping = 0 },
                line_items = new
                {
                    has_more = false,
                    data = new[]
                    {
                        new
                        {
                            quantity = 1,
                            amount_subtotal = amount,
                            amount_total = amount,
                            price = new { id = price, type = "one_time", unit_amount = amount, currency = "gbp" },
                        },
                    },
                },
            };
        }

        private static HttpResponseMessage JsonResponse(object content) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(content), Encoding.UTF8, "application/json"),
        };
    }

    [Fact]
    public async Task Cancel_At_Period_End_Preserves_EffectiveEndUtc()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"cancel-{Guid.NewGuid():N}@example.com",
            "Cancel User",
            "Cancel Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();

        using var authed = CreateAuthedClient(auth.AccessToken);
        CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(
            authed,
            auth.DefaultOrganizationId,
            catalog.PlanId,
            catalog.PriceId);

        using HttpResponseMessage beforeResponse = await authed.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/subscriptions/{checkout.SubscriptionId}");
        Assert.Equal(HttpStatusCode.OK, beforeResponse.StatusCode);
        SubscriptionDto? before = await beforeResponse.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);
        Assert.NotNull(before);
        Assert.NotNull(before.CurrentPeriodEndUtc);

        using HttpResponseMessage cancel = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/subscriptions/{checkout.SubscriptionId}/cancel",
            new { cancelAtPeriodEnd = true });
        Assert.Equal(HttpStatusCode.OK, cancel.StatusCode);
        SubscriptionDto? canceled = await cancel.Content.ReadFromJsonAsync<SubscriptionDto>(JsonOptions);
        Assert.NotNull(canceled);
        Assert.True(canceled.CancelAtPeriodEnd);
        Assert.NotNull(canceled.EffectiveEndUtc);
        Assert.Equal(before.CurrentPeriodEndUtc!.Value, canceled.EffectiveEndUtc!.Value);
        Assert.Null(canceled.CanceledUtc);
        Assert.Equal("Active", canceled.Status, ignoreCase: true);
    }

    [Fact]
    public async Task CrossOrg_Idor_Blocked_For_Subscription_Entitlement_And_Assign()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(
            client,
            $"idor-a-{Guid.NewGuid():N}@example.com",
            "Alice Idor",
            "Alice Idor Org",
            "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(
            client,
            $"idor-b-{Guid.NewGuid():N}@example.com",
            "Bob Idor",
            "Bob Idor Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();

        using var aliceClient = CreateAuthedClient(alice.AccessToken);
        CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(
            aliceClient,
            alice.DefaultOrganizationId,
            catalog.PlanId,
            catalog.PriceId);

        using HttpResponseMessage entitlementsResponse = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/entitlements");
        List<EntitlementDto>? entitlements =
            await entitlementsResponse.Content.ReadFromJsonAsync<List<EntitlementDto>>(JsonOptions);
        Assert.NotNull(entitlements);
        EntitlementDto entitlement = Assert.Single(
            entitlements,
            e => e.OrgSubscriptionId == checkout.SubscriptionId);

        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Idor Install",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.ContentGuard", version = "0.1.0" } },
            });
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Installation entity = await db.Installations.FirstAsync(x => x.Id == installation.InstallationId);
            entity.OrganizationId = alice.DefaultOrganizationId;
            await db.SaveChangesAsync();
        }

        using var bobClient = CreateAuthedClient(bob.AccessToken);

        using HttpResponseMessage bobSub = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/subscriptions/{checkout.SubscriptionId}");
        Assert.Equal(HttpStatusCode.NotFound, bobSub.StatusCode);

        using HttpResponseMessage bobEnt = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/entitlements/{entitlement.Id}");
        Assert.Equal(HttpStatusCode.NotFound, bobEnt.StatusCode);

        using HttpResponseMessage bobAssign = await bobClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/entitlements/{entitlement.Id}/assignments",
            new { installationId = installation.InstallationId });
        Assert.Equal(HttpStatusCode.Forbidden, bobAssign.StatusCode);

        using HttpResponseMessage bobOwnOrgAssign = await bobClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}/entitlements/{entitlement.Id}/assignments",
            new { installationId = installation.InstallationId });
        Assert.True(
            bobOwnOrgAssign.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound,
            $"unexpected {bobOwnOrgAssign.StatusCode}");
    }

    [Fact]
    public async Task Concurrent_Assignment_Honors_Installation_Limit_Of_One()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"race-{Guid.NewGuid():N}@example.com",
            "Race User",
            "Race Org",
            "Password12345!");

        Guid productId;
        Guid entitlementId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            productId = Guid.NewGuid();
            Guid planId = Guid.NewGuid();
            entitlementId = Guid.NewGuid();
            string limitSuffix = Guid.NewGuid().ToString("N")[..12];

            db.Products.Add(new Product
            {
                Id = productId,
                Code = $"limit-{limitSuffix}",
                Sku = $"UMB-LIMIT-{limitSuffix}",
                Name = "Limit Product",
                Status = ProductCatalogStatus.Active,
                PackageId = "UMBFY.Umbraco.ContentGuard",
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.ProductPlans.Add(new ProductPlan
            {
                Id = planId,
                ProductId = productId,
                Code = $"solo-{limitSuffix}"[..16],
                Name = "Solo",
                BillingType = BillingType.Subscription,
                BillingInterval = BillingInterval.Monthly,
                TrialDays = 0,
                InstallationLimit = 1,
                EntitlementType = "limit",
                IsActive = true,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            db.Entitlements.Add(new Entitlement
            {
                Id = entitlementId,
                OrganizationId = auth.DefaultOrganizationId,
                ProductId = productId,
                PlanId = planId,
                SourceType = EntitlementSourceType.ManualGrant,
                SourceId = Guid.NewGuid(),
                Status = EntitlementStatus.Active,
                ValidFromUtc = now,
                ValidUntilUtc = now.AddMonths(1),
                InstallationLimit = 1,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        Guid installA = await RegisterInstallationForOrgAsync(client, auth.DefaultOrganizationId, "Race A");
        Guid installB = await RegisterInstallationForOrgAsync(client, auth.DefaultOrganizationId, "Race B");

        using var authedA = CreateAuthedClient(auth.AccessToken);
        using var authedB = CreateAuthedClient(auth.AccessToken);

        Task<HttpResponseMessage> taskA = authedA.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlementId}/assignments",
            new { installationId = installA });
        Task<HttpResponseMessage> taskB = authedB.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlementId}/assignments",
            new { installationId = installB });

        HttpResponseMessage[] results = await Task.WhenAll(taskA, taskB);
        int ok = results.Count(r => r.StatusCode == HttpStatusCode.OK);
        int rejected = results.Count(r => r.StatusCode == HttpStatusCode.BadRequest);
        Assert.Equal(1, ok);
        Assert.Equal(1, rejected);
        foreach (HttpResponseMessage r in results)
        {
            r.Dispose();
        }

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            int assignments = await db.EntitlementAssignments.CountAsync(x => x.EntitlementId == entitlementId);
            Assert.Equal(1, assignments);
            int licenses = await db.Licenses.CountAsync(
                x => x.EntitlementId == entitlementId && x.Status == LicenseStatus.Active);
            Assert.Equal(1, licenses);
        }
    }

    private HttpClient CreateAuthedClient(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private async Task<CatalogSlice> LoadActiveCatalogAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();

        Product? product = await db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Code == "content-guard" && x.Status == ProductCatalogStatus.Active);
        if (product is null)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            product = new Product
            {
                Id = Guid.NewGuid(),
                Code = "content-guard",
                Sku = "UMB-CG",
                Name = "UMBFY Content Guard",
                Status = ProductCatalogStatus.Active,
                PackageId = "UMBFY.Umbraco.ContentGuard",
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            var plan = new ProductPlan
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                Code = "starter",
                Name = "Starter",
                BillingType = BillingType.Subscription,
                BillingInterval = BillingInterval.Monthly,
                TrialDays = 14,
                InstallationLimit = 3,
                EntitlementType = "content-guard",
                IsActive = true,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            var price = new ProductPrice
            {
                Id = Guid.NewGuid(),
                PlanId = plan.Id,
                Currency = "GBP",
                AmountMinor = 2900,
                BillingInterval = BillingInterval.Monthly,
                Status = ProductPriceStatus.Active,
                EffectiveFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            db.Products.Add(product);
            db.ProductPlans.Add(plan);
            db.ProductPrices.Add(price);
            await db.SaveChangesAsync();
            return new CatalogSlice(product.Id, plan.Id, price.Id, price.AmountMinor);
        }

        ProductPlan activePlan = await db.ProductPlans.AsNoTracking()
            .Where(x => x.ProductId == product.Id && x.IsActive)
            .OrderBy(x => x.Name)
            .FirstAsync();
        ProductPrice activePrice = await db.ProductPrices.AsNoTracking()
            .Where(x => x.PlanId == activePlan.Id && x.Status == ProductPriceStatus.Active)
            .OrderBy(x => x.AmountMinor)
            .FirstAsync();
        return new CatalogSlice(product.Id, activePlan.Id, activePrice.Id, activePrice.AmountMinor);
    }

    private async Task<CheckoutDto> StartAndCompletePaidCheckoutAsync(
        HttpClient authed,
        Guid organizationId,
        Guid planId,
        Guid priceId)
    {
        using HttpResponseMessage checkoutResponse = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{organizationId}/checkout",
            new { planId, priceId });
        Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
        CheckoutDto? checkout = await checkoutResponse.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);

        using HttpResponseMessage complete = await authed.PostAsync(
            $"/api/portal/v1/organizations/{organizationId}/checkout/{checkout.CheckoutSessionId}/complete-test",
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        return checkout;
    }

    private async Task<Guid> RegisterInstallationForOrgAsync(
        HttpClient client,
        Guid organizationId,
        string displayName)
    {
        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = $"Install {displayName}",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.ContentGuard", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, installReg.StatusCode);
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Installation entity = await db.Installations.FirstAsync(x => x.Id == installation.InstallationId);
        entity.OrganizationId = organizationId;
        entity.DisplayName = displayName;
        await db.SaveChangesAsync();
        return installation.InstallationId;
    }

    private async Task<HttpResponseMessage> PostWebhookAsync(string body, string signature)
    {
        HttpClient client = _factory.CreateClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/ecosystem/v1/payments/webhook")
        {
            Content = content,
        };
        request.Headers.TryAddWithoutValidation("X-UMBFY-Test-Signature", signature);
        return await client.SendAsync(request);
    }

    private static string BuildWebhookBody(
        string eventId,
        Guid checkoutSessionId,
        Guid subscriptionId,
        Guid organizationId,
        DateTimeOffset periodStart,
        DateTimeOffset periodEnd) =>
        JsonSerializer.Serialize(new
        {
            eventId,
            type = "checkout.completed",
            checkoutSessionId = checkoutSessionId.ToString("D"),
            subscriptionId = subscriptionId.ToString("D"),
            organizationId = organizationId.ToString("D"),
            periodStart,
            periodEnd,
        });

    private static string ComputeHmacHex(string body, string secret)
    {
        byte[] keyBytes = Encoding.UTF8.GetBytes(secret);
        byte[] bodyBytes = Encoding.UTF8.GetBytes(body);
        return Convert.ToHexString(HMACSHA256.HashData(keyBytes, bodyBytes)).ToLowerInvariant();
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string org,
        string password)
    {
        await RegisterAndVerifyAsync(client, email, displayName, org, password);
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private async Task RegisterAndVerifyAsync(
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
        string token = ExtractTokenFromLastEmail(email);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
    }

    private static string ExtractTokenFromLastEmail(string email)
    {
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success, "verification/reset token missing from email body");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private sealed record CatalogSlice(Guid ProductId, Guid PlanId, Guid PriceId, long AmountMinor);

    private sealed class AuthDto
    {
        public Guid UserId { get; set; }

        public string AccessToken { get; set; } = string.Empty;

        public string RefreshToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }

        public Guid SessionId { get; set; }
    }

    private sealed class ProductDto
    {
        public Guid Id { get; set; }

        public string Code { get; set; } = string.Empty;

        public string Status { get; set; } = string.Empty;
    }

    private sealed class PlanDto
    {
        public Guid Id { get; set; }

        public string Status { get; set; } = string.Empty;

        public List<PriceDto> Prices { get; set; } = [];
    }

    private sealed class PriceDto
    {
        public Guid Id { get; set; }

        public long AmountMinorUnits { get; set; }

        public string Currency { get; set; } = string.Empty;
    }

    private sealed class CheckoutDto
    {
        public Guid CheckoutSessionId { get; set; }

        public string CheckoutUrl { get; set; } = string.Empty;

        public Guid? SubscriptionId { get; set; }

        public Guid? PurchaseId { get; set; }
    }

    private sealed class SubscriptionDto
    {
        public Guid Id { get; set; }

        public string Status { get; set; } = string.Empty;

        public DateTimeOffset? CurrentPeriodEndUtc { get; set; }

        public bool CancelAtPeriodEnd { get; set; }

        public DateTimeOffset? EffectiveEndUtc { get; set; }

        public DateTimeOffset? CanceledUtc { get; set; }
    }

    private sealed class EntitlementDto
    {
        public Guid Id { get; set; }

        public Guid? OrgSubscriptionId { get; set; }

        public string Status { get; set; } = string.Empty;
    }

    private sealed class AssignmentDto
    {
        public Guid Id { get; set; }

        public Guid? LicenseId { get; set; }
    }

    private sealed class InstallDto
    {
        public Guid InstallationId { get; set; }

        public Guid OrganizationId { get; set; }
    }
}
