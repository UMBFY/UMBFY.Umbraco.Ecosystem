using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Seeding;

public static class CommercialCatalogSeeder
{
    private static readonly (string Code, string Sku, string PackageId, string Name, (string PlanCode, string PlanName, long PriceMinor, int TrialDays)[] Plans)[] Products =
    [
        (
            "content-guard",
            "UMB-CG",
            "UMBFY.Umbraco.ContentGuard",
            "UMBFY Content Guard",
            [
                ("starter", "Starter", 2900, 14),
                ("pro", "Pro", 7900, 0),
            ]),
        (
            "collaboration",
            "UMB-COL",
            "UMBFY.Umbraco.Collaboration",
            "UMBFY Collaboration",
            [
                ("starter", "Starter", 2900, 14),
                ("pro", "Pro", 7900, 0),
            ]),
    ];

    public static async Task SeedAsync(EcosystemDbContext db, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (var productSeed in Products)
        {
            Product? product = await db.Products
                .FirstOrDefaultAsync(x => x.Code == productSeed.Code, cancellationToken)
                .ConfigureAwait(false);
            if (product is null)
            {
                product = new Product
                {
                    Id = Guid.NewGuid(),
                    Code = productSeed.Code,
                    Sku = productSeed.Sku,
                    Name = productSeed.Name,
                    Description = $"{productSeed.Name} commercial product.",
                    Status = ProductCatalogStatus.Active,
                    PackageId = productSeed.PackageId,
                    CreatedUtc = now,
                    UpdatedUtc = now,
                };
                db.Products.Add(product);
            }
            else
            {
                product.Status = ProductCatalogStatus.Active;
                product.PackageId = productSeed.PackageId;
                product.UpdatedUtc = now;
            }

            foreach ((string planCode, string planName, long priceMinor, int trialDays) in productSeed.Plans)
            {
                ProductPlan? plan = await db.ProductPlans
                    .FirstOrDefaultAsync(
                        x => x.ProductId == product.Id && x.Code == planCode,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (plan is null)
                {
                    plan = new ProductPlan
                    {
                        Id = Guid.NewGuid(),
                        ProductId = product.Id,
                        Code = planCode,
                        Name = planName,
                        Description = $"{planName} plan for {product.Name}.",
                        BillingType = BillingType.Subscription,
                        BillingInterval = BillingInterval.Monthly,
                        TrialDays = trialDays,
                        InstallationLimit = planCode == "pro" ? 10 : 3,
                        EntitlementType = productSeed.Code,
                        CreatedUtc = now,
                        UpdatedUtc = now,
                    };
                    plan.ApplyStatus(ProductPlanStatus.Active);
                    db.ProductPlans.Add(plan);
                }
                else
                {
                    plan.ApplyStatus(ProductPlanStatus.Active);
                    plan.UpdatedUtc = now;
                }

                bool hasPrice = await db.ProductPrices
                    .AnyAsync(x => x.PlanId == plan.Id, cancellationToken)
                    .ConfigureAwait(false);
                if (!hasPrice)
                {
                    db.ProductPrices.Add(new ProductPrice
                    {
                        Id = Guid.NewGuid(),
                        PlanId = plan.Id,
                        Currency = "GBP",
                        AmountMinor = priceMinor,
                        BillingInterval = BillingInterval.Monthly,
                        Status = ProductPriceStatus.Active,
                        EffectiveFromUtc = now,
                        CreatedUtc = now,
                        UpdatedUtc = now,
                    });
                }
            }
        }

        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
