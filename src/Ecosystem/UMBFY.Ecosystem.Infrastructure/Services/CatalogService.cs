using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class CatalogService : ICatalogService
{
    private readonly EcosystemDbContext _db;

    public CatalogService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<PortalProductDto>> ListActiveProductsAsync(
        CancellationToken cancellationToken = default)
    {
        List<Product> products = await _db.Products.AsNoTracking()
            .Where(x => x.Status == ProductCatalogStatus.Active)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return products.Select(MapProduct).ToList();
    }

    public async Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        Product? product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false);
        return product is null ? null : MapProduct(product);
    }

    public async Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        List<ProductPlan> plans = await _db.ProductPlans.AsNoTracking()
            .Where(x => x.ProductId == productId && x.IsActive)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return plans.Select(MapPlan).ToList();
    }

    public async Task<PortalPriceDto?> GetPriceAsync(Guid priceId, CancellationToken cancellationToken = default)
    {
        var row = await (
            from price in _db.ProductPrices.AsNoTracking()
            join plan in _db.ProductPlans.AsNoTracking() on price.PlanId equals plan.Id
            where price.Id == priceId
            select new { price, plan })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return row is null ? null : MapPrice(row.price, row.plan);
    }

    private static PortalProductDto MapProduct(Product product) => new()
    {
        Id = product.Id,
        Sku = product.Sku,
        Name = product.Name,
        Description = product.Description,
        Status = product.Status.ToString(),
    };

    private static PortalPlanDto MapPlan(ProductPlan plan) => new()
    {
        Id = plan.Id,
        ProductId = plan.ProductId,
        Name = plan.Name,
        Description = plan.Description,
        BillingInterval = plan.BillingInterval.ToString(),
        Status = plan.IsActive ? "Active" : "Inactive",
    };

    private static PortalPriceDto MapPrice(ProductPrice price, ProductPlan plan) => new()
    {
        Id = price.Id,
        PlanId = price.PlanId,
        ProductId = plan.ProductId,
        AmountMinorUnits = price.AmountMinor,
        Currency = price.Currency,
        BillingInterval = price.BillingInterval.ToString(),
        Status = price.Status.ToString(),
    };
}
