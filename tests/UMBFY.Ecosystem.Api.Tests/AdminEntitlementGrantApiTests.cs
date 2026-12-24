using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>
/// An operator granting an entitlement with no payment provider involved.
/// </summary>
/// <remarks>
/// Checkout always resolves a payment provider, and the only implemented ones are Stripe and Test —
/// the latter refused in Production. Without a grant an organization cannot hold an entitlement at
/// all unless Stripe is live, which blocks invoiced sales, comped partners and licensing one's own
/// sites.
/// </remarks>
[Collection(AdminApiTestCollection.Name)]
public sealed class AdminEntitlementGrantApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly AdminApiFactory _factory;

    public AdminEntitlementGrantApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Operator_Grants_An_Active_Entitlement_With_No_Payment_Provider()
    {
        using HttpClient authed = await AuthedAsync();
        (Guid productId, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 3);
        Guid organizationId = await SeedOrganizationAsync();

        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId, reason = "invoiced deal 1234" });

        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await grant.Content.ReadAsStringAsync());
        Assert.Equal("Active", doc.RootElement.GetProperty("status").GetString());
        Assert.Equal(3, doc.RootElement.GetProperty("installationLimit").GetInt32());
        Guid entitlementId = doc.RootElement.GetProperty("entitlementId").GetGuid();

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Entitlement stored = await db.Entitlements.AsNoTracking()
            .SingleAsync(x => x.Id == entitlementId);

        Assert.Equal(EntitlementSourceType.ManualGrant, stored.SourceType);
        Assert.Equal(EntitlementStatus.Active, stored.Status);
        Assert.Equal(organizationId, stored.OrganizationId);
        Assert.Equal(productId, stored.ProductId);
        Assert.Equal(planId, stored.PlanId);
        Assert.Equal(3, stored.InstallationLimit);
        Assert.Null(stored.ValidUntilUtc);

        // No subscription stands behind a grant; billing must not see one.
        Assert.False(await db.OrgSubscriptions.AnyAsync(x => x.OrganizationId == organizationId));
    }

    [Fact]
    public async Task A_Granted_Entitlement_Is_Not_Mistaken_For_A_Subscription()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1);
        Guid organizationId = await SeedOrganizationAsync();

        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });
        Assert.Equal(HttpStatusCode.OK, grant.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();

        // Every query that walks from a subscription to its entitlements filters on SourceType, so a
        // grant must not satisfy the Subscription or Trial shapes those queries look for.
        Assert.False(
            await db.Entitlements.AnyAsync(
                x => x.OrganizationId == organizationId
                    && (x.SourceType == EntitlementSourceType.Subscription
                        || x.SourceType == EntitlementSourceType.Trial)));
    }

    [Fact]
    public async Task Granting_The_Same_Plan_Twice_Is_Refused()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1);
        Guid organizationId = await SeedOrganizationAsync();

        using HttpResponseMessage first = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // Two live entitlements for one plan would silently double the installation allowance.
        using HttpResponseMessage second = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.Equal(
            1,
            await db.Entitlements.CountAsync(x => x.OrganizationId == organizationId && x.PlanId == planId));
    }

    [Fact]
    public async Task Granting_An_Inactive_Plan_Is_Refused()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1, activatePlan: false);
        Guid organizationId = await SeedOrganizationAsync();

        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });

        Assert.Equal(HttpStatusCode.Conflict, grant.StatusCode);
    }

    [Fact]
    public async Task An_Expiry_In_The_Past_Is_Rejected()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1);
        Guid organizationId = await SeedOrganizationAsync();

        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new
            {
                organizationId,
                planId,
                validUntilUtc = DateTimeOffset.UtcNow.AddDays(-1),
            });

        Assert.Equal(HttpStatusCode.BadRequest, grant.StatusCode);
    }

    [Fact]
    public async Task An_Unknown_Organization_Is_Refused()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1);

        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId = Guid.NewGuid(), planId });

        Assert.Equal(HttpStatusCode.Conflict, grant.StatusCode);
    }

    [Fact]
    public async Task Granting_Requires_Authentication()
    {
        HttpClient anonymous = _factory.CreateClient();

        using HttpResponseMessage grant = await anonymous.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId = Guid.NewGuid(), planId = Guid.NewGuid() });

        Assert.True(
            grant.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
            $"Expected 401 or 403 but got {(int)grant.StatusCode}.");
    }

    [Fact]
    public async Task An_organization_can_hold_grants_for_more_than_one_plan()
    {
        using HttpClient authed = await AuthedAsync();
        Guid organizationId = await SeedOrganizationAsync();
        (_, Guid firstPlanId) = await CreateActivePlanAsync(authed, installationLimit: 1);
        (_, Guid secondPlanId) = await CreateActivePlanAsync(authed, installationLimit: 1);

        using HttpResponseMessage first = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId = firstPlanId });
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);

        // (OrganizationId, SourceType, SourceId) is unique. While every grant shared one SourceId an
        // organization could hold exactly one for all time, and the second failed on a database
        // constraint rather than on anything an operator could act on. An agency selling two
        // products to one customer hits that on the second sale.
        using HttpResponseMessage second = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId = secondPlanId });
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        List<Entitlement> held = await db.Entitlements.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync();

        Assert.Equal(2, held.Count);
        Assert.Equal(2, held.Select(x => x.SourceId).Distinct().Count());
        Assert.All(held, x => Assert.Equal(x.Id, x.SourceId));
    }

    [Fact]
    public async Task A_free_plan_needs_no_price_takes_limits_and_is_not_granted_by_hand()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 1, billingType: "Free");
        Guid organizationId = await SeedOrganizationAsync();
        string url = $"/api/admin/v1/plans/{planId:D}/allowances";

        using HttpResponseMessage saved = await authed.PutAsJsonAsync(
            url,
            new { allowances = new[] { new { key = "content-studio.pages", limit = 5 } } });
        using HttpResponseMessage wrong = await authed.PutAsJsonAsync(
            url,
            new { allowances = new[] { new { key = "not a key", limit = 5 } } });
        using HttpResponseMessage grant = await authed.PostAsJsonAsync(
            "/api/admin/v1/entitlements/grant",
            new { organizationId, planId });
        using HttpResponseMessage price = await authed.PostAsJsonAsync(
            $"/api/admin/v1/plans/{planId:D}/prices",
            new { currency = "GBP", amountMinor = 0, billingInterval = "None" });
        using HttpResponseMessage anonymous = await _factory.CreateClient().PutAsJsonAsync(url, new { allowances = Array.Empty<object>() });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await saved.Content.ReadAsStringAsync());
        Assert.Equal(5, doc.RootElement.GetProperty("allowances")[0].GetProperty("limit").GetInt32());
        Assert.False(wrong.IsSuccessStatusCode);
        Assert.True((int)wrong.StatusCode < 500, $"{(int)wrong.StatusCode}");
        Assert.Equal(HttpStatusCode.Conflict, grant.StatusCode);
        Assert.False(price.IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using HttpResponseMessage usage = await authed.GetAsync("/api/admin/v1/usage/connected?days=30");
        Assert.Equal(HttpStatusCode.OK, usage.StatusCode);
    }

    [Fact]
    public async Task More_sites_on_a_plan_reach_customers_who_have_it_and_fewer_do_not()
    {
        using HttpClient authed = await AuthedAsync();
        (_, Guid planId) = await CreateActivePlanAsync(authed, installationLimit: 5);
        Guid organizationId = await SeedOrganizationAsync();
        (await authed.PostAsJsonAsync("/api/admin/v1/entitlements/grant", new { organizationId, planId })).EnsureSuccessStatusCode();

        await SetSitesAsync(8);
        Assert.Equal(8, await HeldAsync());

        await SetSitesAsync(3);
        Assert.Equal(8, await HeldAsync());

        async Task SetSitesAsync(int installationLimit)
        {
            using HttpResponseMessage response = await authed.PutAsJsonAsync(
                $"/api/admin/v1/plans/{planId:D}",
                new { name = "Granted", trialDays = 0, installationLimit, entitlementType = "granted", requiresManualProvisioning = true });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        async Task<int> HeldAsync()
        {
            using IServiceScope scope = _factory.Services.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<EcosystemDbContext>().Entitlements.AsNoTracking()
                .Where(x => x.OrganizationId == organizationId)
                .Select(x => x.InstallationLimit)
                .SingleAsync();
        }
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

    private static async Task<(Guid ProductId, Guid PlanId)> CreateActivePlanAsync(
        HttpClient authed,
        int installationLimit,
        bool activatePlan = true,
        string billingType = "Subscription")
    {
        string suffix = Guid.NewGuid().ToString("N")[..10];

        using HttpResponseMessage createProduct = await authed.PostAsJsonAsync(
            "/api/admin/v1/products",
            new
            {
                name = $"Grant Product {suffix}",
                code = $"grant-{suffix}",
                sku = $"GRANT-{suffix}",
                description = "entitlement grant test",
                packageId = $"UMBFY.Umbraco.Grant{suffix}",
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
                name = "Granted",
                code = $"granted-{suffix}",
                description = "granted plan",
                billingType,
                billingInterval = billingType == "Free" ? "None" : "Monthly",
                trialDays = 0,
                installationLimit,
                entitlementType = $"ent-{suffix}",
                // A manually provisioned plan needs no published price, which is the point: a grant
                // must not depend on a payment provider being reachable.
                requiresManualProvisioning = billingType != "Free",
                features = new[] { "Granted feature" },
            });
        Assert.Equal(HttpStatusCode.OK, createPlan.StatusCode);
        using JsonDocument planDoc = JsonDocument.Parse(await createPlan.Content.ReadAsStringAsync());
        Guid planId = planDoc.RootElement.GetProperty("id").GetGuid();

        if (activatePlan)
        {
            using HttpResponseMessage activate = await authed.PostAsJsonAsync(
                $"/api/admin/v1/plans/{planId:D}/activate",
                new { });
            Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
        }

        return (productId, planId);
    }

    private async Task<Guid> SeedOrganizationAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var organization = new Organization
        {
            Id = Guid.NewGuid(),
            Name = $"Grant Org {Guid.NewGuid():N}"[..28],
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Organizations.Add(organization);
        await db.SaveChangesAsync();
        return organization.Id;
    }
}
