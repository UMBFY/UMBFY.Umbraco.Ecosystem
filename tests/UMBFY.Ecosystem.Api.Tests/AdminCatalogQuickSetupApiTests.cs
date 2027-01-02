using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Catalog;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// Putting one sellable thing on the shelf in a single request.
/// </summary>
/// <remarks>
/// The per-step endpoints each refuse until the step before it is done, and the last of them —
/// publishing a price — cannot succeed without a live payment provider, although nothing about
/// licensing needs it. These tests pin the orderings this endpoint applies on the operator's behalf,
/// and that the result is a plan that can be granted straight away.
/// </remarks>
[Collection(AdminApiTestCollection.Name)]
public sealed class AdminCatalogQuickSetupApiTests
{
    private readonly AdminApiFactory _factory;

    public AdminCatalogQuickSetupApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Priced_Setup_Creates_Active_Product_Active_Plan_And_A_Draft_Price()
    {
        using HttpClient authed = await AuthedAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8];

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Priced {suffix}",
                packageId = "UMBFY.Umbraco.StarterKit",
                planName = "Pro",
                installationLimit = 3,
                invoicedOrInternal = false,
                amountMinor = 4900,
                currency = "GBP",
                billingInterval = "Monthly",
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Guid productId = doc.RootElement.GetProperty("productId").GetGuid();
        Guid planId = doc.RootElement.GetProperty("planId").GetGuid();
        Assert.True(doc.RootElement.GetProperty("readyToGrant").GetBoolean());
        Assert.True(doc.RootElement.GetProperty("needsPricePublishedToSellOnline").GetBoolean());
        Guid priceId = doc.RootElement.GetProperty("priceId").GetGuid();

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();

        Product product = await db.Products.AsNoTracking().SingleAsync(x => x.Id == productId);
        Assert.Equal(ProductCatalogStatus.Active, product.Status);
        Assert.Equal("UMBFY.Umbraco.StarterKit", product.PackageId);
        // Code and SKU are derived from the name, so the operator is never asked for them.
        Assert.Equal($"quick-priced-{suffix}".ToLowerInvariant(), product.Code);

        ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
        Assert.Equal(ProductPlanStatus.Active, plan.Status);
        Assert.True(plan.IsActive);
        Assert.Equal(3, plan.InstallationLimit);
        Assert.Equal(BillingType.Subscription, plan.BillingType);
        Assert.Equal(BillingInterval.Monthly, plan.BillingInterval);
        Assert.False(plan.RequiresManualProvisioning);
        // No capabilities asked for means the plan licenses the whole package.
        Assert.Null(plan.CapabilitiesJson);

        // Draft, deliberately: publishing pushes the price to the payment provider and is the one
        // step that fails without live keys.
        ProductPrice price = await db.ProductPrices.AsNoTracking().SingleAsync(x => x.Id == priceId);
        Assert.Equal(ProductPriceStatus.Draft, price.Status);
        Assert.Equal(4900, price.AmountMinor);
        Assert.Equal("GBP", price.Currency);
    }

    [Fact]
    public async Task Invoiced_Setup_Creates_No_Price_And_Is_Granted_Without_A_Payment_Provider()
    {
        using HttpClient authed = await AuthedAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8];

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Invoiced {suffix}",
                planName = "Agency",
                installationLimit = 10,
                invoicedOrInternal = true,
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Guid planId = doc.RootElement.GetProperty("planId").GetGuid();
        Assert.Equal(JsonValueKind.Null, doc.RootElement.GetProperty("priceId").ValueKind);
        Assert.True(doc.RootElement.GetProperty("readyToGrant").GetBoolean());
        Assert.False(doc.RootElement.GetProperty("needsPricePublishedToSellOnline").GetBoolean());

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
            Assert.Equal(ProductPlanStatus.Active, plan.Status);
            // What lets an invoiced plan be active with no price at all.
            Assert.True(plan.RequiresManualProvisioning);
            Assert.False(await db.ProductPrices.AnyAsync(x => x.PlanId == planId));
        }

        // The point of the whole exercise: the plan is immediately usable.
        Guid organizationId = await SeedOrganizationAsync();
        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
    }

    [Fact]
    public async Task Interval_None_Makes_It_A_One_Off_Purchase()
    {
        using HttpClient authed = await AuthedAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8];

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Perpetual {suffix}",
                planName = "Owned",
                installationLimit = 1,
                amountMinor = 19900,
                currency = "GBP",
                billingInterval = "None",
            });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Guid planId = doc.RootElement.GetProperty("planId").GetGuid();

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
        Assert.Equal(BillingType.PerpetualPurchase, plan.BillingType);
        Assert.Equal(BillingInterval.None, plan.BillingInterval);
    }

    [Fact]
    public async Task Selected_Capabilities_Restrict_The_Plan_And_Unknown_Ones_Are_Refused()
    {
        using HttpClient authed = await AuthedAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8];

        using HttpResponseMessage bad = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Caps Bad {suffix}",
                packageId = "UMBFY.Umbraco.StarterKit",
                planName = "Pro",
                installationLimit = 1,
                invoicedOrInternal = true,
                capabilities = new[] { "not.a.real.capability" },
            });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        // Nothing is written when validation fails: the rows are saved as one unit.
        using (IServiceScope failedScope = _factory.Services.CreateScope())
        {
            EcosystemDbContext failedDb = failedScope.ServiceProvider
                .GetRequiredService<EcosystemDbContext>();
            Assert.False(await failedDb.Products.AnyAsync(x => x.Name == $"Quick Caps Bad {suffix}"));
        }

        // Taken from the package's own generated catalogue, the same source the endpoint validates
        // against, so the test cannot drift from the shipped key list. A core key would not do: core
        // features are on whatever the plan, so they are accepted and then not stored.
        string knownKey = PackageCapabilityCatalog.For("UMBFY.Umbraco.StarterKit")
            .First(x => !x.Core)
            .Key;

        using HttpResponseMessage good = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Caps {suffix}",
                packageId = "UMBFY.Umbraco.StarterKit",
                planName = "Pro",
                installationLimit = 1,
                invoicedOrInternal = true,
                capabilities = new[] { knownKey },
            });
        Assert.Equal(HttpStatusCode.OK, good.StatusCode);
        using JsonDocument goodDoc = JsonDocument.Parse(await good.Content.ReadAsStringAsync());
        Guid planId = goodDoc.RootElement.GetProperty("planId").GetGuid();

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
        Assert.NotNull(plan.CapabilitiesJson);
        Assert.Contains(knownKey, plan.CapabilitiesJson);
    }

    [Theory]
    [InlineData("Monthly", BillingType.Subscription)]
    [InlineData("None", BillingType.PerpetualPurchase)]
    public async Task Inqivo_Pro_Requires_Explicit_Capabilities_In_Both_Billing_Models(string interval, BillingType billingType)
    {
        const string packageId = "UMBFY.Umbraco.Inqivo";
        string[] paid = ["inqivo.crm", "inqivo.advanced-workflows", "inqivo.webhooks", "inqivo.analytics"];
        using HttpClient authed = await AuthedAsync();
        string name = $"Inqivo {Guid.NewGuid():N}";
        object Request(string[]? capabilities) => new
        {
            productName = name,
            packageId,
            planName = "Pro",
            installationLimit = 1,
            amountMinor = 4900,
            currency = "GBP",
            billingInterval = interval,
            capabilities,
        };

        foreach (string[]? invalid in new string[]?[] { null, [], ["inqivo.crm"], ["*"] })
        {
            using HttpResponseMessage rejected = await authed.PostAsJsonAsync("/api/admin/v1/catalog/quick-setup", Request(invalid));
            Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        }

        using HttpResponseMessage created = await authed.PostAsJsonAsync("/api/admin/v1/catalog/quick-setup", Request(paid));
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await created.Content.ReadAsStringAsync());
        Guid productId = doc.RootElement.GetProperty("productId").GetGuid();
        Guid planId = doc.RootElement.GetProperty("planId").GetGuid();

        using HttpResponseMessage clear = await authed.PutAsJsonAsync($"/api/admin/v1/plans/{planId:D}/capabilities",
            new { restrict = false });
        Assert.Equal(HttpStatusCode.BadRequest, clear.StatusCode);

        // A second paid draft cannot become sellable until its explicit capabilities are saved.
        using HttpResponseMessage draft = await authed.PostAsJsonAsync($"/api/admin/v1/products/{productId:D}/plans", new
        {
            name = "Second Pro plan",
            code = "second-pro",
            billingType = billingType.ToString(),
            billingInterval = interval,
            trialDays = 0,
            installationLimit = 1,
            entitlementType = "Pro",
            requiresManualProvisioning = true,
        });
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);
        using JsonDocument draftDoc = JsonDocument.Parse(await draft.Content.ReadAsStringAsync());
        Guid draftId = draftDoc.RootElement.GetProperty("id").GetGuid();
        Assert.True(draftDoc.RootElement.GetProperty("requiresExplicitCapabilities").GetBoolean());
        Assert.Empty(draftDoc.RootElement.GetProperty("capabilities").EnumerateArray());

        using HttpResponseMessage refused = await authed.PostAsJsonAsync($"/api/admin/v1/plans/{draftId:D}/activate", new { });
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);

        using HttpResponseMessage configured = await authed.PutAsJsonAsync($"/api/admin/v1/plans/{draftId:D}/capabilities",
            new { restrict = true, capabilities = paid });
        Assert.Equal(HttpStatusCode.OK, configured.StatusCode);
        using HttpResponseMessage activated = await authed.PostAsJsonAsync($"/api/admin/v1/plans/{draftId:D}/activate", new { });
        Assert.Equal(HttpStatusCode.OK, activated.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ProductPlan plan = await db.ProductPlans.AsNoTracking().SingleAsync(x => x.Id == planId);
        Assert.Equal(billingType, plan.BillingType);
        Assert.Equal(paid, JsonSerializer.Deserialize<string[]>(plan.CapabilitiesJson!));
        Assert.Equal(1, await db.Products.CountAsync(x => x.Name == name));
        ICatalogService catalog = scope.ServiceProvider.GetRequiredService<ICatalogService>();
        PortalPlanDto portalPlan = (await catalog.ListPlansAsync(productId)).Single(x => x.Id == planId);
        Assert.Equal(10, portalPlan.Capabilities.Count);
        Assert.All(portalPlan.Capabilities, c => Assert.True(c.Included));

        using HttpResponseMessage free = await authed.PostAsJsonAsync($"/api/admin/v1/products/{productId:D}/plans", new
        {
            name = "Free",
            code = "free",
            billingType = "Free",
            billingInterval = "None",
            trialDays = 0,
            installationLimit = 1,
            entitlementType = "Free",
        });
        Assert.Equal(HttpStatusCode.OK, free.StatusCode);
        using JsonDocument freeDoc = JsonDocument.Parse(await free.Content.ReadAsStringAsync());
        Guid freeId = freeDoc.RootElement.GetProperty("id").GetGuid();
        using HttpResponseMessage freeActivated = await authed.PostAsJsonAsync($"/api/admin/v1/plans/{freeId:D}/activate", new { });
        Assert.Equal(HttpStatusCode.OK, freeActivated.StatusCode);
        using HttpResponseMessage freePaid = await authed.PutAsJsonAsync($"/api/admin/v1/plans/{freeId:D}/capabilities",
            new { restrict = true, capabilities = paid });
        Assert.Equal(HttpStatusCode.BadRequest, freePaid.StatusCode);
        PortalPlanDto freePlan = (await catalog.ListPlansAsync(productId)).Single(x => x.Id == freeId);
        Assert.Equal(10, freePlan.Capabilities.Count);
        Assert.All(freePlan.Capabilities, c => Assert.Equal(c.Core, c.Included));

        // A legacy/misconfigured active paid row with no explicit grant must not advertise Pro.
        await db.ProductPlans.Where(x => x.Id == planId).ExecuteUpdateAsync(s => s.SetProperty(x => x.CapabilitiesJson, (string?)null));
        try
        {
            PortalPlanDto legacy = (await catalog.ListPlansAsync(productId)).Single(x => x.Id == planId);
            Assert.All(legacy.Capabilities, c => Assert.Equal(c.Core, c.Included));
        }
        finally
        {
            await db.ProductPlans.Where(x => x.Id == planId).ExecuteUpdateAsync(s => s.SetProperty(x => x.CapabilitiesJson, plan.CapabilitiesJson));
        }
    }

    [Fact]
    public async Task A_Priced_Plan_Needs_An_Amount_Above_Zero()
    {
        using HttpClient authed = await AuthedAsync();

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick Zero {Guid.NewGuid():N}"[..24],
                planName = "Free",
                installationLimit = 1,
                invoicedOrInternal = false,
                amountMinor = 0,
                currency = "GBP",
                billingInterval = "Monthly",
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_Plan_Must_Cover_At_Least_One_Installation()
    {
        using HttpClient authed = await AuthedAsync();

        using HttpResponseMessage response = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new
            {
                productName = $"Quick NoSites {Guid.NewGuid():N}"[..26],
                planName = "Pro",
                installationLimit = 0,
                invoicedOrInternal = true,
            });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_Name_That_Collides_With_An_Existing_Code_Is_Refused_With_An_Explanation()
    {
        using HttpClient authed = await AuthedAsync();
        string suffix = Guid.NewGuid().ToString("N")[..8];
        object body = new
        {
            productName = $"Quick Dup {suffix}",
            planName = "Pro",
            installationLimit = 1,
            invoicedOrInternal = true,
        };

        using HttpResponseMessage first = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            body);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        using HttpResponseMessage second = await authed.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            body);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        string message = await second.Content.ReadAsStringAsync();
        Assert.Contains("already exists", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Quick_Setup_Requires_Authentication()
    {
        using HttpClient anonymous = _factory.CreateClient();

        using HttpResponseMessage response = await anonymous.PostAsJsonAsync(
            "/api/admin/v1/catalog/quick-setup",
            new { productName = "Nope", planName = "Nope", installationLimit = 1, invoicedOrInternal = true });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HttpClient> AuthedAsync()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email = AdminOperatorSeeder.DemoEmail, password = AdminOperatorSeeder.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        string token = doc.RootElement.GetProperty("accessToken").GetString()!;

        HttpClient authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return authed;
    }

    private async Task<Guid> SeedOrganizationAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = $"Quick Org {Guid.NewGuid():N}"[..28],
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        return organization.Id;
    }
}
