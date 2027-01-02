using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

[Collection(PortalApiTestCollection.Name)]
public sealed class PublicPricingApiTests
{
    private readonly PortalApiFactory _factory;

    public PublicPricingApiTests(PortalApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Pricing_IsAnonymous_ShowsOnlyActivePlansAndPrices_AndPublishesNoInternalFields()
    {
        string suffix = Guid.NewGuid().ToString("N")[..12];
        Guid productId = Guid.NewGuid(), draftProductId = Guid.NewGuid();
        Guid freePlanId = Guid.NewGuid(), paidPlanId = Guid.NewGuid(), retiredPlanId = Guid.NewGuid(), draftPlanId = Guid.NewGuid();
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            DateTimeOffset now = DateTimeOffset.UtcNow;
            db.Products.Add(Product(productId, $"pricing-{suffix}", "ZZ Public Pricing Test", ProductCatalogStatus.Active, now));
            db.Products.Add(Product(draftProductId, $"pricing-draft-{suffix}", "ZZ Public Pricing Draft", ProductCatalogStatus.Draft, now));
            db.ProductPlans.Add(Plan(freePlanId, productId, "free", "Free", BillingType.Free, ProductPlanStatus.Active, now));
            db.ProductPlans.Add(Plan(paidPlanId, productId, "pro", "Pro", BillingType.Subscription, ProductPlanStatus.Active, now));
            db.ProductPlans.Add(Plan(retiredPlanId, productId, "old", "Retired Plan", BillingType.Subscription, ProductPlanStatus.Retired, now));
            db.ProductPlans.Add(Plan(draftPlanId, draftProductId, "draft", "Draft Product Plan", BillingType.Subscription, ProductPlanStatus.Active, now));
            db.ProductPrices.Add(Price(paidPlanId, 4900, ProductPriceStatus.Active, "price_provider_secret_ref", now));
            db.ProductPrices.Add(Price(paidPlanId, 1, ProductPriceStatus.Draft, null, now));
            db.ProductPrices.Add(Price(retiredPlanId, 100, ProductPriceStatus.Active, null, now));
            await db.SaveChangesAsync();

            // Other tests in this collection may have filled the one-minute cache before these rows existed.
            scope.ServiceProvider.GetRequiredService<IMemoryCache>().Remove("umbfy:public-pricing");
        }

        try
        {
            await AssertPricingAsync(productId, draftProductId);
        }
        finally
        {
            // The API tests share one database: leave no extra active product for tests that pick "the first" one.
            using IServiceScope scope = _factory.Services.CreateScope();
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Guid[] planIds = [freePlanId, paidPlanId, retiredPlanId, draftPlanId];
            db.ProductPrices.RemoveRange(db.ProductPrices.Where(x => planIds.Contains(x.PlanId)));
            db.ProductPlans.RemoveRange(db.ProductPlans.Where(x => planIds.Contains(x.Id)));
            db.Products.RemoveRange(db.Products.Where(x => x.Id == productId || x.Id == draftProductId));
            await db.SaveChangesAsync();
            scope.ServiceProvider.GetRequiredService<IMemoryCache>().Remove("umbfy:public-pricing");
        }
    }

    private async Task AssertPricingAsync(Guid productId, Guid draftProductId)
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/api/public/v1/pricing");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("public", response.Headers.CacheControl?.ToString() ?? string.Empty, StringComparison.Ordinal);
        string json = await response.Content.ReadAsStringAsync();
        using JsonDocument doc = JsonDocument.Parse(json);
        JsonElement[] products = doc.RootElement.EnumerateArray().ToArray();

        Assert.DoesNotContain(products, p => p.GetProperty("id").GetGuid() == draftProductId);
        JsonElement product = Assert.Single(products, p => p.GetProperty("id").GetGuid() == productId);
        string[] plans = product.GetProperty("plans").EnumerateArray().Select(p => p.GetProperty("name").GetString()!).ToArray();
        Assert.Contains("Free", plans);
        Assert.Contains("Pro", plans);
        Assert.DoesNotContain("Retired Plan", plans);

        JsonElement pro = product.GetProperty("plans").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Pro");
        JsonElement price = Assert.Single(pro.GetProperty("prices").EnumerateArray());
        Assert.Equal(4900, price.GetProperty("amountMinorUnits").GetInt64());
        Assert.Equal(["amountMinorUnits", "billingInterval", "currency"], price.EnumerateObject().Select(x => x.Name).Order().ToArray());
        JsonElement free = product.GetProperty("plans").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "Free");
        Assert.Equal("Free", free.GetProperty("billingType").GetString());

        // Nothing internal: no provider references, SKUs, internal codes, statuses or entitlement wiring.
        Assert.DoesNotContain("price_provider_secret_ref", json, StringComparison.Ordinal);
        foreach (string field in new[] { "sku", "code", "status", "entitlementType", "providerPriceReference", "planId", "productId" })
        {
            Assert.False(product.TryGetProperty(field, out _), $"product exposes {field}");
            Assert.All(product.GetProperty("plans").EnumerateArray(), p => Assert.False(p.TryGetProperty(field, out _), $"plan exposes {field}"));
        }
    }

    private static Product Product(Guid id, string code, string name, ProductCatalogStatus status, DateTimeOffset now) => new()
    {
        Id = id,
        Code = code,
        Sku = $"UMB-{code}".ToUpperInvariant(),
        Name = name,
        Status = status,
        PackageId = "UMBFY.Umbraco.Pricing",
        CreatedUtc = now,
        UpdatedUtc = now,
    };

    private static ProductPlan Plan(Guid id, Guid productId, string code, string name, BillingType billing, ProductPlanStatus status, DateTimeOffset now) => new()
    {
        Id = id,
        ProductId = productId,
        Code = code,
        Name = name,
        BillingType = billing,
        BillingInterval = BillingInterval.Monthly,
        InstallationLimit = 3,
        EntitlementType = "Subscription",
        Status = status,
        IsActive = status == ProductPlanStatus.Active,
        CreatedUtc = now,
        UpdatedUtc = now,
    };

    private static ProductPrice Price(Guid planId, long amount, ProductPriceStatus status, string? providerReference, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        PlanId = planId,
        Currency = "GBP",
        AmountMinor = amount,
        BillingInterval = BillingInterval.Monthly,
        ProviderPriceReference = providerReference,
        Status = status,
        EffectiveFromUtc = now,
        CreatedUtc = now,
        UpdatedUtc = now,
    };
}
