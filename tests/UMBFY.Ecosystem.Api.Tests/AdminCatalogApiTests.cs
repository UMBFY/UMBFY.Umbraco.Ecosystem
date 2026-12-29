using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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

[Collection(AdminApiTestCollection.Name)]
public sealed class AdminCatalogApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly AdminApiFactory _factory;

    public AdminCatalogApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task SuperAdmin_Can_Create_Product_Plan_Prices_And_Publish()
    {
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        string suffix = Guid.NewGuid().ToString("N")[..10];
        using HttpResponseMessage createProduct = await authed.PostAsJsonAsync(
            "/api/admin/v1/products",
            new
            {
                name = $"Catalog Product {suffix}",
                code = $"cat-{suffix}",
                sku = $"SKU-{suffix}",
                description = "admin catalog test",
                packageId = $"UMBFY.Umbraco.Cat{suffix}",
                sortOrder = 50,
            });
        Assert.Equal(HttpStatusCode.OK, createProduct.StatusCode);
        using JsonDocument productDoc = JsonDocument.Parse(await createProduct.Content.ReadAsStringAsync());
        Guid productId = productDoc.RootElement.GetProperty("id").GetGuid();

        using HttpResponseMessage activateProduct = await authed.PostAsJsonAsync(
            $"/api/admin/v1/products/{productId:D}/activate",
            new { });
        Assert.Equal(HttpStatusCode.OK, activateProduct.StatusCode);

        using HttpResponseMessage createPlan = await authed.PostAsJsonAsync(
            $"/api/admin/v1/products/{productId:D}/plans",
            new
            {
                name = "Standard",
                code = $"std-{suffix}",
                description = "Paid plan",
                billingType = "Subscription",
                billingInterval = "Monthly",
                trialDays = 7,
                installationLimit = 2,
                entitlementType = $"ent-{suffix}",
                requiresManualProvisioning = false,
                features = new[] { "Feature A", "Feature B" },
            });
        Assert.Equal(HttpStatusCode.OK, createPlan.StatusCode);
        using JsonDocument planDoc = JsonDocument.Parse(await createPlan.Content.ReadAsStringAsync());
        Guid planId = planDoc.RootElement.GetProperty("id").GetGuid();

        Guid monthlyId = await CreatePriceAsync(authed, planId, "GBP", 1900, "Monthly");
        Guid yearlyId = await CreatePriceAsync(authed, planId, "GBP", 19000, "Yearly");

        using HttpResponseMessage activatePlan = await authed.PostAsJsonAsync(
            $"/api/admin/v1/plans/{planId:D}/activate",
            new { });
        Assert.Equal(HttpStatusCode.OK, activatePlan.StatusCode);

        using HttpResponseMessage publishMonthly = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{monthlyId:D}/publish",
            new { });
        Assert.Equal(HttpStatusCode.OK, publishMonthly.StatusCode);
        using JsonDocument monthlyDoc = JsonDocument.Parse(await publishMonthly.Content.ReadAsStringAsync());
        Assert.Equal("Active", monthlyDoc.RootElement.GetProperty("status").GetString());
        Assert.False(string.IsNullOrWhiteSpace(monthlyDoc.RootElement.GetProperty("providerPriceReference").GetString()));

        using HttpResponseMessage publishYearly = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{yearlyId:D}/publish",
            new { });
        Assert.Equal(HttpStatusCode.OK, publishYearly.StatusCode);
        using JsonDocument yearlyDoc = JsonDocument.Parse(await publishYearly.Content.ReadAsStringAsync());
        Assert.Equal("Active", yearlyDoc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Price_Amount_Cannot_Be_Updated()
    {
        CatalogIds ids = await SeedPublishedCatalogAsync();
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        using HttpResponseMessage put = await authed.PutAsJsonAsync(
            $"/api/admin/v1/prices/{ids.MonthlyPriceId:D}",
            new { amountMinor = 1L, currency = "GBP" });
        Assert.True(
            put.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed or HttpStatusCode.BadRequest,
            $"Unexpected status {put.StatusCode}");

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            ProductPrice price = await db.ProductPrices.AsNoTracking().FirstAsync(x => x.Id == ids.MonthlyPriceId);
            Assert.Equal(1900, price.AmountMinor);
        }
    }

    [Fact]
    public async Task Retire_Price_Hides_From_Portal_But_Subscription_Keeps_Reference()
    {
        CatalogIds ids = await SeedPublishedCatalogAsync();
        Guid subscriptionId = Guid.NewGuid();
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            var org = new Organization
            {
                Id = Guid.NewGuid(),
                Name = $"Retire Org {Guid.NewGuid():N}"[..28],
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            db.Organizations.Add(org);
            db.OrgSubscriptions.Add(new OrgSubscription
            {
                Id = subscriptionId,
                OrganizationId = org.Id,
                ProductId = ids.ProductId,
                PlanId = ids.PlanId,
                PriceId = ids.MonthlyPriceId,
                Status = SubscriptionStatus.Active,
                Provider = PaymentProviderKind.Test,
                StartedUtc = now,
                CurrentPeriodStartUtc = now,
                CurrentPeriodEndUtc = now.AddMonths(1),
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            await db.SaveChangesAsync();
        }

        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);
        using HttpResponseMessage retire = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{ids.MonthlyPriceId:D}/retire",
            new { });
        Assert.Equal(HttpStatusCode.OK, retire.StatusCode);

        string portalEmail = $"retire-cat-{Guid.NewGuid():N}@example.com";
        await RegisterAndVerifyPortalAsync(client, portalEmail, "Retire User", "Retire Org", "Password12345!");
        using HttpResponseMessage portalLogin = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = portalEmail, password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, portalLogin.StatusCode);
        using JsonDocument portalAuth = JsonDocument.Parse(await portalLogin.Content.ReadAsStringAsync());
        string portalToken = portalAuth.RootElement.GetProperty("accessToken").GetString()!;

        using HttpClient portalClient = AuthedClient(portalToken);
        using HttpResponseMessage plans = await portalClient.GetAsync($"/api/portal/v1/products/{ids.ProductId:D}/plans");
        Assert.Equal(HttpStatusCode.OK, plans.StatusCode);
        using JsonDocument plansDoc = JsonDocument.Parse(await plans.Content.ReadAsStringAsync());
        bool monthlyListed = plansDoc.RootElement.EnumerateArray()
            .SelectMany(p => p.GetProperty("prices").EnumerateArray())
            .Any(price => price.GetProperty("id").GetGuid() == ids.MonthlyPriceId);
        Assert.False(monthlyListed);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            OrgSubscription subscription = await db.OrgSubscriptions.AsNoTracking()
                .FirstAsync(x => x.Id == subscriptionId);
            Assert.Equal(ids.MonthlyPriceId, subscription.PriceId);
        }
    }

    [Fact]
    public async Task ReadOnly_And_Support_Denied_On_Catalog_Mutations()
    {
        await EnsureOperatorAsync("readonly-cat@umbfy.local", "ReadOnlyPass12!", OperatorRole.ReadOnly);
        await EnsureOperatorAsync("support-cat@umbfy.local", "SupportPass12!", OperatorRole.Support);

        HttpClient client = _factory.CreateClient();
        AdminAuthDto readOnly = await LoginOperatorAsync(client, "readonly-cat@umbfy.local", "ReadOnlyPass12!");
        using HttpClient readClient = AuthedClient(readOnly.AccessToken);
        using HttpResponseMessage readCreate = await readClient.PostAsJsonAsync(
            "/api/admin/v1/products",
            new { name = "Nope", code = "nope-ro", sku = "NOPE-RO" });
        Assert.Equal(HttpStatusCode.Forbidden, readCreate.StatusCode);

        AdminAuthDto support = await LoginOperatorAsync(client, "support-cat@umbfy.local", "SupportPass12!");
        using HttpClient supportClient = AuthedClient(support.AccessToken);
        using HttpResponseMessage supportCreate = await supportClient.PostAsJsonAsync(
            "/api/admin/v1/products",
            new { name = "Nope", code = "nope-sup", sku = "NOPE-SUP" });
        Assert.Equal(HttpStatusCode.Forbidden, supportCreate.StatusCode);
    }

    [Fact]
    public async Task Portal_Jwt_Cannot_Call_Admin_Catalog_Post()
    {
        HttpClient client = _factory.CreateClient();
        string email = $"portal-admin-cat-{Guid.NewGuid():N}@example.com";
        await RegisterAndVerifyPortalAsync(client, email, "Portal", "Portal Org", "Password12345!");
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        string portalToken = doc.RootElement.GetProperty("accessToken").GetString()!;

        using HttpClient portalClient = AuthedClient(portalToken);
        using HttpResponseMessage create = await portalClient.PostAsJsonAsync(
            "/api/admin/v1/products",
            new { name = "Blocked", code = "blocked", sku = "BLOCKED" });
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task Provider_Status_Exposes_Flags_Not_Secrets_And_Test_Connection_Works()
    {
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        using HttpResponseMessage status = await authed.GetAsync("/api/admin/v1/payment-providers/Test/status");
        Assert.Equal(HttpStatusCode.OK, status.StatusCode);
        string body = await status.Content.ReadAsStringAsync();
        Assert.DoesNotContain("sk_", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("whsec_", body, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("test-webhook-secret", body, StringComparison.OrdinalIgnoreCase);

        using JsonDocument doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.GetProperty("secretKeyConfigured").GetBoolean());
        Assert.Equal("Test", doc.RootElement.GetProperty("provider").GetString());

        using HttpResponseMessage test = await authed.PostAsJsonAsync(
            "/api/admin/v1/payment-providers/Test/test",
            new { });
        Assert.Equal(HttpStatusCode.OK, test.StatusCode);
        using JsonDocument testDoc = JsonDocument.Parse(await test.Content.ReadAsStringAsync());
        Assert.Equal("Connected", testDoc.RootElement.GetProperty("result").GetString());
    }

    [Fact]
    public async Task Publish_And_Sync_Are_Idempotent()
    {
        CatalogIds ids = await SeedPublishedCatalogAsync();
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        using HttpResponseMessage first = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{ids.MonthlyPriceId:D}/publish",
            new { });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using JsonDocument firstDoc = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        string? firstRef = firstDoc.RootElement.GetProperty("providerPriceReference").GetString();
        Assert.False(string.IsNullOrWhiteSpace(firstRef));

        using HttpResponseMessage second = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{ids.MonthlyPriceId:D}/publish",
            new { });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        using JsonDocument secondDoc = JsonDocument.Parse(await second.Content.ReadAsStringAsync());
        Assert.Equal(firstRef, secondDoc.RootElement.GetProperty("providerPriceReference").GetString());

        using HttpResponseMessage sync = await authed.PostAsJsonAsync(
            $"/api/admin/v1/prices/{ids.MonthlyPriceId:D}/sync",
            new { });
        Assert.Equal(HttpStatusCode.OK, sync.StatusCode);
        using JsonDocument syncDoc = JsonDocument.Parse(await sync.Content.ReadAsStringAsync());
        Assert.Equal(firstRef, syncDoc.RootElement.GetProperty("providerPriceReference").GetString());
    }

    [Fact]
    public async Task Plan_Activate_Fails_Without_Usable_Price_For_Paid_Subscription()
    {
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        string suffix = Guid.NewGuid().ToString("N")[..10];
        using HttpResponseMessage createProduct = await authed.PostAsJsonAsync(
            "/api/admin/v1/products",
            new { name = $"NoPrice {suffix}", code = $"np-{suffix}", sku = $"NP-{suffix}" });
        Assert.Equal(HttpStatusCode.OK, createProduct.StatusCode);
        Guid productId = JsonDocument.Parse(await createProduct.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        Assert.Equal(HttpStatusCode.OK, (await authed.PostAsJsonAsync(
            $"/api/admin/v1/products/{productId:D}/activate", new { })).StatusCode);

        using HttpResponseMessage createPlan = await authed.PostAsJsonAsync(
            $"/api/admin/v1/products/{productId:D}/plans",
            new
            {
                name = "Paid",
                code = $"paid-{suffix}",
                billingType = "Subscription",
                billingInterval = "Monthly",
                trialDays = 0,
                installationLimit = 1,
                entitlementType = $"paid-{suffix}",
                requiresManualProvisioning = false,
            });
        Assert.Equal(HttpStatusCode.OK, createPlan.StatusCode);
        Guid planId = JsonDocument.Parse(await createPlan.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        using HttpResponseMessage activate = await authed.PostAsJsonAsync(
            $"/api/admin/v1/plans/{planId:D}/activate",
            new { });
        Assert.Equal(HttpStatusCode.BadRequest, activate.StatusCode);
        string body = await activate.Content.ReadAsStringAsync();
        Assert.Contains("usable", body, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<CatalogIds> SeedPublishedCatalogAsync()
    {
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using HttpClient authed = AuthedClient(auth.AccessToken);

        string suffix = Guid.NewGuid().ToString("N")[..10];
        using HttpResponseMessage createProduct = await authed.PostAsJsonAsync(
            "/api/admin/v1/products",
            new { name = $"Seed {suffix}", code = $"seed-{suffix}", sku = $"SEED-{suffix}" });
        createProduct.EnsureSuccessStatusCode();
        Guid productId = JsonDocument.Parse(await createProduct.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();
        (await authed.PostAsJsonAsync($"/api/admin/v1/products/{productId:D}/activate", new { })).EnsureSuccessStatusCode();

        using HttpResponseMessage createPlan = await authed.PostAsJsonAsync(
            $"/api/admin/v1/products/{productId:D}/plans",
            new
            {
                name = "Seed Plan",
                code = $"sp-{suffix}",
                billingType = "Subscription",
                billingInterval = "Monthly",
                trialDays = 0,
                installationLimit = 1,
                entitlementType = $"seed-{suffix}",
            });
        createPlan.EnsureSuccessStatusCode();
        Guid planId = JsonDocument.Parse(await createPlan.Content.ReadAsStringAsync()).RootElement.GetProperty("id").GetGuid();

        Guid monthlyId = await CreatePriceAsync(authed, planId, "GBP", 1900, "Monthly");
        (await authed.PostAsJsonAsync($"/api/admin/v1/plans/{planId:D}/activate", new { })).EnsureSuccessStatusCode();
        (await authed.PostAsJsonAsync($"/api/admin/v1/prices/{monthlyId:D}/publish", new { })).EnsureSuccessStatusCode();

        return new CatalogIds(productId, planId, monthlyId);
    }

    private static async Task<Guid> CreatePriceAsync(
        HttpClient authed,
        Guid planId,
        string currency,
        long amountMinor,
        string billingInterval)
    {
        using HttpResponseMessage create = await authed.PostAsJsonAsync(
            $"/api/admin/v1/plans/{planId:D}/prices",
            new { currency, amountMinor, billingInterval });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await create.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private HttpClient AuthedClient(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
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

    private async Task EnsureOperatorAsync(string email, string password, OperatorRole role)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        string normalized = email.Trim().ToLowerInvariant();
        UmbfyOperator? existing = await db.UmbfyOperators.FirstOrDefaultAsync(x => x.Email == normalized);
        if (existing is not null)
        {
            existing.Role = role;
            existing.Status = OperatorStatus.Active;
            (string hash, string salt) = hasher.Hash(password);
            existing.PasswordHash = hash;
            existing.PasswordSalt = salt;
            existing.UpdatedUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string h, string s) = hasher.Hash(password);
        db.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = normalized,
            DisplayName = role.ToString(),
            PasswordHash = h,
            PasswordSalt = s,
            Role = role,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
    }

    private static async Task RegisterAndVerifyPortalAsync(
        HttpClient client,
        string email,
        string displayName,
        string orgName,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName = orgName });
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
    }

    private sealed record CatalogIds(Guid ProductId, Guid PlanId, Guid MonthlyPriceId);

    private sealed class AdminAuthDto
    {
        public Guid OperatorId { get; set; }

        public string Email { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        public string AccessToken { get; set; } = string.Empty;

        public string RefreshToken { get; set; } = string.Empty;
    }
}
