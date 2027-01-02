using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Catalog;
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
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, ProductPrice?> fromPrices = await LoadLowestActivePricesAsync(
                products.Select(x => x.Id).ToList(),
                cancellationToken)
            .ConfigureAwait(false);

        return products.Select(p => MapProduct(p, fromPrices.GetValueOrDefault(p.Id))).ToList();
    }

    public async Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default)
    {
        Product? product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false);
        if (product is null)
        {
            return null;
        }

        Dictionary<Guid, ProductPrice?> fromPrices = await LoadLowestActivePricesAsync(
                [product.Id],
                cancellationToken)
            .ConfigureAwait(false);
        return MapProduct(product, fromPrices.GetValueOrDefault(product.Id));
    }

    public async Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        List<ProductPlan> plans = await _db.ProductPlans.AsNoTracking()
            .Where(x => x.ProductId == productId
                && (x.Status == ProductPlanStatus.Active
                    || (x.IsActive && x.Status != ProductPlanStatus.Retired)))
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<Guid> planIds = plans.Select(x => x.Id).ToList();
        List<ProductPrice> prices = await _db.ProductPrices.AsNoTracking()
            .Where(x => planIds.Contains(x.PlanId) && x.Status == ProductPriceStatus.Active)
            .OrderBy(x => x.AmountMinor)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        string? packageId = await _db.Products.AsNoTracking()
            .Where(x => x.Id == productId)
            .Select(x => x.PackageId)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<AdminCapabilityOptionDto> capabilityCatalog = PackageCapabilityCatalog.For(packageId);

        Dictionary<Guid, List<ProductPrice>> pricesByPlan = prices
            .GroupBy(x => x.PlanId)
            .ToDictionary(g => g.Key, g => g.ToList());

        return plans.Select(plan => MapPlan(
                plan,
                pricesByPlan.TryGetValue(plan.Id, out List<ProductPrice>? planPrices)
                    ? planPrices
                    : [],
                capabilityCatalog,
                PackageCapabilityCatalog.RequiresExplicitCapabilities(packageId))).ToList();
    }

    public async Task<IReadOnlyList<PortalPriceDto>> ListPricesForPlanAsync(
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        var rows = await (
            from price in _db.ProductPrices.AsNoTracking()
            join plan in _db.ProductPlans.AsNoTracking() on price.PlanId equals plan.Id
            where price.PlanId == planId && price.Status == ProductPriceStatus.Active
            orderby price.AmountMinor
            select new { price, plan })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x => MapPrice(x.price, x.plan)).ToList();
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

    private async Task<Dictionary<Guid, ProductPrice?>> LoadLowestActivePricesAsync(
        IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken)
    {
        if (productIds.Count == 0)
        {
            return new Dictionary<Guid, ProductPrice?>();
        }

        var rows = await (
            from price in _db.ProductPrices.AsNoTracking()
            join plan in _db.ProductPlans.AsNoTracking() on price.PlanId equals plan.Id
            where productIds.Contains(plan.ProductId)
                && (plan.Status == ProductPlanStatus.Active
                    || (plan.IsActive && plan.Status != ProductPlanStatus.Retired))
                && price.Status == ProductPriceStatus.Active
            select new { plan.ProductId, price })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(x => x.ProductId)
            .ToDictionary(
                g => g.Key,
                g => (ProductPrice?)g.OrderBy(x => x.price.AmountMinor).First().price);
    }

    private static PortalProductDto MapProduct(Product product, ProductPrice? fromPrice) => new()
    {
        Id = product.Id,
        Code = product.Code,
        Sku = product.Sku,
        Name = product.Name,
        Description = product.Description,
        Status = product.Status.ToString(),
        PackageId = product.PackageId,
        DocumentationUrl = product.DocumentationUrl,
        IconUrl = product.IconUrl,
        FromAmountMinorUnits = fromPrice?.AmountMinor,
        FromCurrency = fromPrice?.Currency,
        FromBillingInterval = fromPrice?.BillingInterval.ToString(),
    };

    private static PortalPlanDto MapPlan(
        ProductPlan plan,
        IReadOnlyList<ProductPrice> prices,
        IReadOnlyList<AdminCapabilityOptionDto> capabilityCatalog,
        bool requiresExplicitCapabilities) => new()
    {
        Id = plan.Id,
        ProductId = plan.ProductId,
        Code = plan.Code,
        Name = plan.Name,
        Description = plan.Description,
        BillingType = plan.BillingType.ToString(),
        BillingInterval = plan.BillingInterval.ToString(),
        TrialDays = plan.TrialDays,
        InstallationLimit = plan.InstallationLimit,
        EntitlementType = plan.EntitlementType,
        Status = ResolvePlanStatus(plan),
        RequiresManualProvisioning = plan.RequiresManualProvisioning,
        Features = DeserializeFeatures(plan.FeaturesJson),
        Prices = prices.Select(p => MapPrice(p, plan)).ToList(),
        Capabilities = MapCapabilities(plan, capabilityCatalog, requiresExplicitCapabilities),
    };

    /// <summary>Every feature of the package and whether the plan includes it, respecting the package's null-list policy.</summary>
    private static IReadOnlyList<PortalPlanCapabilityDto> MapCapabilities(
        ProductPlan plan,
        IReadOnlyList<AdminCapabilityOptionDto> capabilityCatalog,
        bool requiresExplicitCapabilities)
    {
        if (capabilityCatalog.Count == 0)
        {
            return [];
        }

        IReadOnlyList<string>? chosen = AdminCatalogManagementService.DeserializeCapabilities(plan.CapabilitiesJson);
        HashSet<string>? included = chosen is null ? null : new HashSet<string>(chosen, StringComparer.OrdinalIgnoreCase);
        return capabilityCatalog
            .Select(c => new PortalPlanCapabilityDto
            {
                Key = c.Key,
                Name = c.Name,
                Group = c.Group,
                Core = c.Core,
                Included = c.Core || ((!requiresExplicitCapabilities || plan.BillingType != BillingType.Free)
                    && (included?.Contains(c.Key) ?? !requiresExplicitCapabilities)),
            })
            .ToList();
    }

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

    private static string ResolvePlanStatus(ProductPlan plan) =>
        plan.Status == ProductPlanStatus.Active || plan.IsActive
            ? nameof(ProductPlanStatus.Active)
            : plan.Status.ToString();

    private static IReadOnlyList<string> DeserializeFeatures(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
