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
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// HUB-12 integrated golden-path evidence across registration, commerce, licensing,
/// dunning recovery, support isolation, and admin onboarding visibility.
/// </summary>
[Collection(PortalApiTestCollection.Name)]
public sealed class Hub12GoldenPathApiTests
{
    private const string WebhookSecret = "test-webhook-secret";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly PortalApiFactory _factory;

    public Hub12GoldenPathApiTests(PortalApiFactory factory) => _factory = factory;

    [Fact]
    public async Task GoldenPath_Register_Checkout_Assign_License_AdminOnboardingComplete()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"hub12-{Guid.NewGuid():N}@example.com",
            "Hub12 User",
            "Hub12 Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using HttpClient portal = Authed(auth.AccessToken);

        using (HttpResponseMessage onboarding = await portal.GetAsync("/api/portal/v1/me/onboarding"))
        {
            Assert.Equal(HttpStatusCode.OK, onboarding.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await onboarding.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("emailVerified").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("organizationExists").GetBoolean());
            Assert.False(doc.RootElement.GetProperty("isComplete").GetBoolean());
        }

        using HttpResponseMessage products = await portal.GetAsync("/api/portal/v1/products");
        Assert.Equal(HttpStatusCode.OK, products.StatusCode);
        List<ProductDto>? productList = await products.Content.ReadFromJsonAsync<List<ProductDto>>(JsonOptions);
        Assert.NotNull(productList);
        Assert.Contains(productList, p => p.Id == catalog.ProductId);

        CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(
            portal,
            auth.DefaultOrganizationId,
            catalog.PlanId,
            catalog.PriceId);
        Assert.NotNull(checkout.SubscriptionId);

        using HttpResponseMessage subs = await portal.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/subscriptions");
        Assert.Equal(HttpStatusCode.OK, subs.StatusCode);
        List<SubscriptionDto>? subscriptions =
            await subs.Content.ReadFromJsonAsync<List<SubscriptionDto>>(JsonOptions);
        Assert.NotNull(subscriptions);
        SubscriptionDto subscription = Assert.Single(subscriptions, s => s.Id == checkout.SubscriptionId);
        Assert.Equal("Active", subscription.Status, ignoreCase: true);

        using HttpResponseMessage ents = await portal.GetAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements");
        Assert.Equal(HttpStatusCode.OK, ents.StatusCode);
        List<EntitlementDto>? entitlements =
            await ents.Content.ReadFromJsonAsync<List<EntitlementDto>>(JsonOptions);
        Assert.NotNull(entitlements);
        EntitlementDto entitlement = Assert.Single(
            entitlements,
            e => e.OrgSubscriptionId == checkout.SubscriptionId);
        Assert.Equal("Active", entitlement.Status, ignoreCase: true);

        InstallDto installation = await RegisterInstallationAsync(client);
        await ClaimInstallationViaActivationAsync(installation, auth);

        using HttpResponseMessage assign = await portal.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlement.Id}/assignments",
            new { installationId = installation.InstallationId });
        Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        AssignmentDto? assignment = await assign.Content.ReadFromJsonAsync<AssignmentDto>(JsonOptions);
        Assert.NotNull(assignment);
        Assert.NotNull(assignment.LicenseId);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            License license = await db.Licenses.SingleAsync(x => x.Id == assignment.LicenseId);
            Assert.Equal(LicenseStatus.Active, license.Status);
            Assert.Equal(installation.InstallationId, license.InstallationId);
            Assert.Equal(entitlement.Id, license.EntitlementId);
            Assert.Equal(auth.DefaultOrganizationId, license.OrganizationId);

            OrgSubscription orgSub = await db.OrgSubscriptions.SingleAsync(x => x.Id == checkout.SubscriptionId);
            Assert.Equal(SubscriptionStatus.Active, orgSub.Status);
            Assert.Equal(auth.DefaultOrganizationId, orgSub.OrganizationId);
        }

        using (HttpResponseMessage onboarding = await portal.GetAsync("/api/portal/v1/me/onboarding"))
        {
            Assert.Equal(HttpStatusCode.OK, onboarding.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await onboarding.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("hasActiveEntitlement").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("hasRegisteredInstallation").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("hasAssignment").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("hasActiveLicense").GetBoolean());
            Assert.True(doc.RootElement.GetProperty("isComplete").GetBoolean());
        }

        AdminAuthDto admin = await LoginDemoOperatorAsync(client);
        using HttpClient adminClient = Authed(admin.AccessToken);
        using HttpResponseMessage orgDetail = await adminClient.GetAsync(
            $"/api/admin/v1/organizations/{auth.DefaultOrganizationId}");
        Assert.Equal(HttpStatusCode.OK, orgDetail.StatusCode);
        using JsonDocument orgDoc = JsonDocument.Parse(await orgDetail.Content.ReadAsStringAsync());
        Assert.True(orgDoc.RootElement.TryGetProperty("onboarding", out JsonElement adminOnboarding));
        Assert.True(adminOnboarding.GetProperty("isComplete").GetBoolean());
        Assert.True(adminOnboarding.GetProperty("hasActiveLicense").GetBoolean());
    }

    [Fact]
    public async Task GoldenPath_Trial_Starts_Trialing_With_Active_Entitlement()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"hub12-trial-{Guid.NewGuid():N}@example.com",
            "Trial User",
            "Trial Org",
            "Password12345!");
        CatalogSlice catalog = await EnsureTrialCapablePlanAsync();
        using HttpClient portal = Authed(auth.AccessToken);

        using HttpResponseMessage trialCheckout = await portal.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/checkout",
            new { planId = catalog.PlanId, priceId = catalog.PriceId, startTrial = true });
        Assert.Equal(HttpStatusCode.OK, trialCheckout.StatusCode);
        CheckoutDto? trial = await trialCheckout.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(trial);
        Assert.NotNull(trial.SubscriptionId);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        OrgSubscription sub = await db.OrgSubscriptions.SingleAsync(x => x.Id == trial.SubscriptionId);
        Assert.Equal(SubscriptionStatus.Trialing, sub.Status);
        Entitlement ent = await db.Entitlements.SingleAsync(
            x => x.SourceType == EntitlementSourceType.Trial && x.SourceId == sub.Id);
        Assert.Equal(EntitlementStatus.Active, ent.Status);
        Assert.True(await db.NotificationEvents.AnyAsync(x =>
            x.EventType == NotificationEventTypes.TrialStarted
            && x.RelatedEntityId == sub.Id.ToString("D")));
    }

    [Fact]
    public async Task GoldenPath_PaymentFailure_Opens_Grace_Then_Recovery_Restores_Active()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"hub12-dun-{Guid.NewGuid():N}@example.com",
            "Dun User",
            "Dun Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using HttpClient portal = Authed(auth.AccessToken);
        CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(
            portal,
            auth.DefaultOrganizationId,
            catalog.PlanId,
            catalog.PriceId);
        Guid subscriptionId = checkout.SubscriptionId ?? Guid.Empty;

        string invoiceRef = $"in_hub12_{Guid.NewGuid():N}";
        string failBody = BuildInvoiceWebhook(
            $"evt_fail_{Guid.NewGuid():N}",
            "invoice.payment_failed",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            $"pi_fail_{Guid.NewGuid():N}",
            "INV-HUB12-FAIL",
            totalMinor: 2900,
            amountPaidMinor: 0,
            failureCategory: "card_declined");
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(failBody)).StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription sub = await db.OrgSubscriptions.SingleAsync(x => x.Id == subscriptionId);
            Assert.Equal(SubscriptionStatus.PastDue, sub.Status);
            Entitlement ent = await db.Entitlements.SingleAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Grace, ent.Status);
            Assert.True(await db.DunningCases.AnyAsync(x => x.SubscriptionId == subscriptionId));
        }

        string recoverBody = BuildInvoiceWebhook(
            $"evt_ok_{Guid.NewGuid():N}",
            "invoice.paid",
            auth.DefaultOrganizationId,
            subscriptionId,
            invoiceRef,
            $"pi_ok_{Guid.NewGuid():N}",
            "INV-HUB12-FAIL",
            totalMinor: 2900,
            amountPaidMinor: 2900);
        Assert.Equal(HttpStatusCode.OK, (await PostWebhookAsync(recoverBody)).StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription sub = await db.OrgSubscriptions.SingleAsync(x => x.Id == subscriptionId);
            Assert.Equal(SubscriptionStatus.Active, sub.Status);
            Entitlement ent = await db.Entitlements.SingleAsync(
                x => x.SourceType == EntitlementSourceType.Subscription && x.SourceId == subscriptionId);
            Assert.Equal(EntitlementStatus.Active, ent.Status);
            DunningCase dunning = (await db.DunningCases.Where(x => x.SubscriptionId == subscriptionId).ToListAsync())
                .OrderByDescending(x => x.CreatedUtc)
                .First();
            Assert.Equal(DunningCaseStatus.Recovered, dunning.Status);
        }
    }

    [Fact]
    public async Task GoldenPath_Support_InternalNote_Silent_PublicReply_Publishes()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"hub12-sup-{Guid.NewGuid():N}@example.com",
            "Support User",
            "Support Org",
            "Password12345!");

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        IAdminInternalNoteService notes = scope.ServiceProvider.GetRequiredService<IAdminInternalNoteService>();
        IAdminSupportOpsService support = scope.ServiceProvider.GetRequiredService<IAdminSupportOpsService>();

        var submission = new SupportSubmission
        {
            Id = Guid.NewGuid(),
            ClientSubmissionId = Guid.NewGuid(),
            OrganizationId = auth.DefaultOrganizationId,
            Title = "Hub12 support",
            Description = "Need help with licensing",
            Type = SupportSubmissionType.Bug,
            Status = SupportSubmissionStatus.Received,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        db.SupportSubmissions.Add(submission);
        await db.SaveChangesAsync();

        int before = await db.NotificationEvents.CountAsync();
        await notes.AddAsync(
            Guid.NewGuid(),
            "ops@umbfy.test",
            "Support",
            submission.Id.ToString("D"),
            "Internal only — must not notify");
        Assert.Equal(before, await db.NotificationEvents.CountAsync());

        await support.AddPublicReplyAsync(
            Guid.NewGuid(),
            "ops@umbfy.test",
            submission.Id,
            "Customer-visible Hub12 reply");

        Assert.True(await db.NotificationEvents.AnyAsync(x =>
            x.EventType == NotificationEventTypes.SupportReplyAdded
            && x.RelatedEntityId == submission.Id.ToString("D")));
    }

    [Fact]
    public async Task GoldenPath_TenantIsolation_Blocks_Cross_Org_Subscription_Read()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(
            client,
            $"hub12-a-{Guid.NewGuid():N}@example.com",
            "Alice",
            "Alice Org",
            "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(
            client,
            $"hub12-b-{Guid.NewGuid():N}@example.com",
            "Bob",
            "Bob Org",
            "Password12345!");
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        using HttpClient aliceClient = Authed(alice.AccessToken);
        CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(
            aliceClient,
            alice.DefaultOrganizationId,
            catalog.PlanId,
            catalog.PriceId);

        using HttpClient bobClient = Authed(bob.AccessToken);
        using HttpResponseMessage cross = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/subscriptions/{checkout.SubscriptionId}");
        Assert.True(
            cross.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound,
            $"Expected 403/404, got {cross.StatusCode}");
    }

    private async Task<CatalogSlice> EnsureTrialCapablePlanAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ProductPlan? plan = await db.ProductPlans.AsNoTracking()
            .Where(x => x.IsActive && x.TrialDays > 0)
            .OrderBy(x => x.Name)
            .FirstOrDefaultAsync();
        if (plan is null)
        {
            CatalogSlice baseCatalog = await LoadActiveCatalogAsync();
            ProductPlan entity = await db.ProductPlans.FirstAsync(x => x.Id == baseCatalog.PlanId);
            entity.TrialDays = 14;
            await db.SaveChangesAsync();
            return baseCatalog;
        }

        ProductPrice price = await db.ProductPrices.AsNoTracking()
            .Where(x => x.PlanId == plan.Id && x.Status == ProductPriceStatus.Active)
            .OrderBy(x => x.AmountMinor)
            .FirstAsync();
        return new CatalogSlice(plan.ProductId, plan.Id, price.Id, price.AmountMinor);
    }

    private async Task<CatalogSlice> LoadActiveCatalogAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Product product = await db.Products.AsNoTracking()
            .Where(x => x.Status == ProductCatalogStatus.Active)
            .OrderBy(x => x.Name)
            .FirstAsync();
        ProductPlan plan = await db.ProductPlans.AsNoTracking()
            .Where(x => x.ProductId == product.Id && x.IsActive)
            .OrderBy(x => x.Name)
            .FirstAsync();
        ProductPrice price = await db.ProductPrices.AsNoTracking()
            .Where(x => x.PlanId == plan.Id && x.Status == ProductPriceStatus.Active)
            .OrderBy(x => x.AmountMinor)
            .FirstAsync();
        return new CatalogSlice(product.Id, plan.Id, price.Id, price.AmountMinor);
    }

    [Fact]
    public async Task PlanCapabilities_ReachTheInstallationLicence()
    {
        HttpClient client = _factory.CreateClient();
        CatalogSlice catalog = await LoadActiveCatalogAsync();
        AdminAuthDto admin = await LoginDemoOperatorAsync(client);
        using HttpClient adminClient = Authed(admin.AccessToken);
        string[] features = ["umbfy.component.team", "umbfy.module.blog"];
        using (HttpResponseMessage set = await adminClient.PutAsJsonAsync(
                   $"/api/admin/v1/plans/{catalog.PlanId}/capabilities",
                   new { restrict = true, capabilities = features }))
        {
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            using JsonDocument plan = JsonDocument.Parse(await set.Content.ReadAsStringAsync());
            Assert.Equal(features, plan.RootElement.GetProperty("capabilities").EnumerateArray().Select(e => e.GetString()!).ToArray());
        }

        try
        {
            AuthDto auth = await RegisterVerifyLoginAsync(
                client,
                $"caps-{Guid.NewGuid():N}@example.com",
                "Caps User",
                "Caps Org",
                "Password12345!");
            using HttpClient portal = Authed(auth.AccessToken);
            CheckoutDto checkout = await StartAndCompletePaidCheckoutAsync(portal, auth.DefaultOrganizationId, catalog.PlanId, catalog.PriceId);
            using HttpResponseMessage ents = await portal.GetAsync($"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements");
            List<EntitlementDto> entitlements = (await ents.Content.ReadFromJsonAsync<List<EntitlementDto>>(JsonOptions))!;
            EntitlementDto entitlement = Assert.Single(entitlements, e => e.OrgSubscriptionId == checkout.SubscriptionId);

            InstallDto installation = await RegisterInstallationAsync(client);
            await ClaimInstallationViaActivationAsync(installation, auth);
            using HttpResponseMessage assign = await portal.PostAsJsonAsync(
                $"/api/portal/v1/organizations/{auth.DefaultOrganizationId}/entitlements/{entitlement.Id}/assignments",
                new { installationId = installation.InstallationId });
            Assert.Equal(HttpStatusCode.OK, assign.StatusCode);

            using HttpClient hub = _factory.CreateClient();
            hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", installation.InstallationKey.ToString("D"));
            hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", installation.Credential);
            using HttpResponseMessage licenses = await hub.GetAsync($"/api/v1/installations/{installation.InstallationId:D}/licenses");
            Assert.Equal(HttpStatusCode.OK, licenses.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await licenses.Content.ReadAsStringAsync());
            JsonElement license = Assert.Single(doc.RootElement.EnumerateArray());
            Assert.Equal(features, license.GetProperty("capabilities").EnumerateArray().Select(e => e.GetString()!).ToArray());
        }
        finally
        {
            // Other tests share the seeded plan: back to "every feature".
            using HttpResponseMessage reset = await adminClient.PutAsJsonAsync(
                $"/api/admin/v1/plans/{catalog.PlanId}/capabilities",
                new { restrict = false });
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
        }
    }

    [Fact]
    public async Task StarterKitPlan_OffersItsFeatureCatalogue_AndAcceptsOnlyThoseKeys()
    {
        Guid planId;
        Guid productId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            Product product = new()
            {
                Id = Guid.NewGuid(),
                Sku = "SK-" + Guid.NewGuid().ToString("N")[..8],
                Code = "starter-kit-" + Guid.NewGuid().ToString("N")[..8],
                Name = "Starter Kit",
                PackageId = "UMBFY.Umbraco.StarterKit",
                Status = ProductCatalogStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            ProductPlan plan = new()
            {
                Id = Guid.NewGuid(),
                ProductId = product.Id,
                Code = "business",
                Name = "Business",
                EntitlementType = "Subscription",
                Status = ProductPlanStatus.Active,
                IsActive = true,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            db.Products.Add(product);
            db.ProductPlans.Add(plan);
            await db.SaveChangesAsync();
            planId = plan.Id;
            productId = product.Id;
        }

        HttpClient client = _factory.CreateClient();
        AdminAuthDto admin = await LoginDemoOperatorAsync(client);
        using HttpClient adminClient = Authed(admin.AccessToken);

        using (HttpResponseMessage get = await adminClient.GetAsync($"/api/admin/v1/plans/{planId}"))
        {
            using JsonDocument plan = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
            Assert.Equal(JsonValueKind.Null, plan.RootElement.GetProperty("capabilities").ValueKind);
            JsonElement[] catalog = plan.RootElement.GetProperty("capabilityCatalog").EnumerateArray().ToArray();
            Assert.Contains(catalog, c => c.GetProperty("key").GetString() == "umbfy.component.team" && !c.GetProperty("core").GetBoolean());
            Assert.Contains(catalog, c => c.GetProperty("key").GetString() == "umbfy.core.layout" && c.GetProperty("core").GetBoolean());
            Assert.Contains(catalog, c => c.GetProperty("key").GetString() == "umbfy.kit.local-business" && c.GetProperty("requires").GetArrayLength() > 0);
        }

        using (HttpResponseMessage set = await adminClient.PutAsJsonAsync(
                   $"/api/admin/v1/plans/{planId}/capabilities",
                   new { restrict = true, capabilities = new[] { "umbfy.core.layout", "UMBFY.COMPONENT.TEAM" } }))
        {
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            using JsonDocument plan = JsonDocument.Parse(await set.Content.ReadAsStringAsync());
            Assert.Equal(["umbfy.component.team"], plan.RootElement.GetProperty("capabilities").EnumerateArray().Select(e => e.GetString()!).ToArray());
        }

        // Customers see which features the plan includes (the portal's plan cards and comparison table).
        AuthDto customer = await RegisterVerifyLoginAsync(client, $"plans-{Guid.NewGuid():N}@example.com", "Plans User", "Plans Org", "Password12345!");
        using HttpClient portal = Authed(customer.AccessToken);
        using (HttpResponseMessage plans = await portal.GetAsync($"/api/portal/v1/products/{productId}/plans"))
        {
            Assert.Equal(HttpStatusCode.OK, plans.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await plans.Content.ReadAsStringAsync());
            JsonElement[] capabilities = Assert.Single(doc.RootElement.EnumerateArray()).GetProperty("capabilities").EnumerateArray().ToArray();
            Assert.Contains(capabilities, c => c.GetProperty("key").GetString() == "umbfy.component.team" && c.GetProperty("included").GetBoolean());
            Assert.Contains(capabilities, c => c.GetProperty("key").GetString() == "umbfy.component.map" && !c.GetProperty("included").GetBoolean());
            Assert.Contains(capabilities, c => c.GetProperty("key").GetString() == "umbfy.core.layout" && c.GetProperty("included").GetBoolean());
        }

        using HttpResponseMessage bad = await adminClient.PutAsJsonAsync(
            $"/api/admin/v1/plans/{planId}/capabilities",
            new { restrict = true, capabilities = new[] { "umbfy.component.does-not-exist" } });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        Assert.Contains("Unknown feature", await bad.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private static async Task<CheckoutDto> StartAndCompletePaidCheckoutAsync(
        HttpClient authed,
        Guid organizationId,
        Guid planId,
        Guid priceId)
    {
        using HttpResponseMessage checkoutResponse = await authed.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{organizationId}/checkout",
            new { planId, priceId, startTrial = false });
        Assert.Equal(HttpStatusCode.OK, checkoutResponse.StatusCode);
        CheckoutDto? checkout = await checkoutResponse.Content.ReadFromJsonAsync<CheckoutDto>(JsonOptions);
        Assert.NotNull(checkout);

        using HttpResponseMessage complete = await authed.PostAsync(
            $"/api/portal/v1/organizations/{organizationId}/checkout/{checkout.CheckoutSessionId}/complete-test",
            null);
        Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
        return checkout;
    }

    private static async Task<InstallDto> RegisterInstallationAsync(HttpClient client)
    {
        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Hub12 Install Org",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.ContentGuard", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, installReg.StatusCode);
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);
        return installation;
    }

    private async Task ClaimInstallationViaActivationAsync(
        InstallDto installation,
        AuthDto auth)
    {
        using HttpClient hub = _factory.CreateClient();
        hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", installation.InstallationKey.ToString("D"));
        hub.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", installation.Credential);

        using HttpResponseMessage start = await hub.PostAsJsonAsync(
            "/api/v1/installations/activation/start",
            new { displayName = "Hub12 Production" });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using JsonDocument startDoc = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        string code = startDoc.RootElement.GetProperty("activationUrl").GetString()!.Split("/activation/")[^1];

        using HttpClient portal = Authed(auth.AccessToken);
        using HttpResponseMessage confirm = await portal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = auth.DefaultOrganizationId, displayName = "Hub12 Production" });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string organizationName,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string token = ExtractTokenFromLastEmail(email);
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

    private static async Task<AdminAuthDto> LoginDemoOperatorAsync(HttpClient client)
    {
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new
            {
                email = AdminOperatorSeeder.DemoEmail,
                password = AdminOperatorSeeder.DemoPassword,
            });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AdminAuthDto? auth = await login.Content.ReadFromJsonAsync<AdminAuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private HttpClient Authed(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private async Task<HttpResponseMessage> PostWebhookAsync(string body)
    {
        string signature = Convert.ToHexString(
                HMACSHA256.HashData(Encoding.UTF8.GetBytes(WebhookSecret), Encoding.UTF8.GetBytes(body)))
            .ToLowerInvariant();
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

    private static string ExtractTokenFromLastEmail(string email)
    {
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private sealed record CatalogSlice(Guid ProductId, Guid PlanId, Guid PriceId, long AmountMinor);

    private sealed class AuthDto
    {
        public Guid UserId { get; set; }
        public string AccessToken { get; set; } = string.Empty;
        public Guid DefaultOrganizationId { get; set; }
    }

    private sealed class AdminAuthDto
    {
        public string AccessToken { get; set; } = string.Empty;
    }

    private sealed class ProductDto
    {
        public Guid Id { get; set; }
    }

    private sealed class CheckoutDto
    {
        public Guid CheckoutSessionId { get; set; }
        public Guid? SubscriptionId { get; set; }
    }

    private sealed class SubscriptionDto
    {
        public Guid Id { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    private sealed class EntitlementDto
    {
        public Guid Id { get; set; }
        public Guid? OrgSubscriptionId { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    private sealed class AssignmentDto
    {
        public Guid? LicenseId { get; set; }
    }

    private sealed class InstallDto
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string Credential { get; set; } = string.Empty;
    }
}
