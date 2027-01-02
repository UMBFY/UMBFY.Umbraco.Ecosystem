using UMBFY.Ecosystem.Application.Catalog;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Commerce;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminCatalogManagementService : IAdminCatalogManagementService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;
    private readonly PaymentCatalogProviderFactory _catalogProviders;
    private readonly EcosystemCommerceOptions _commerce;
    private readonly IHostEnvironment _environment;

    public AdminCatalogManagementService(
        EcosystemDbContext db,
        IAdminAuditService audit,
        PaymentCatalogProviderFactory catalogProviders,
        IOptions<EcosystemCommerceOptions> commerce,
        IHostEnvironment environment)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _catalogProviders = catalogProviders ?? throw new ArgumentNullException(nameof(catalogProviders));
        _commerce = commerce?.Value ?? throw new ArgumentNullException(nameof(commerce));
        _environment = environment ?? throw new ArgumentNullException(nameof(environment));
    }

    public async Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(
        CancellationToken cancellationToken = default)
    {
        List<Product> products = await _db.Products.AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .ThenBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<ProductPlan> plans = await _db.ProductPlans.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, int> planCounts = plans
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => g.Count());

        return products.Select(p => new AdminProductSummaryDto
        {
            Id = p.Id,
            Name = p.Name,
            Sku = p.Sku,
            PackageId = p.PackageId,
            Status = p.Status.ToString(),
            PlanCount = planCounts.GetValueOrDefault(p.Id),
        }).ToList();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminCatalogPackageDto>> ListCatalogPackagesAsync(
        CancellationToken cancellationToken = default)
    {
        List<CatalogPackage> packages = await _db.CatalogPackages.AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        HashSet<string> licensed = (await _db.Products.AsNoTracking()
                .Where(x => x.PackageId != null)
                .Select(x => x.PackageId!)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        // Ordered after loading so SQLite and SQL Server agree on it.
        return packages
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new AdminCatalogPackageDto
            {
                PackageId = x.PackageId,
                Name = x.Name,
                LatestStableVersion = x.LatestStableVersion,
                HasProduct = licensed.Contains(x.PackageId),
            })
            .ToList();
    }

    public async Task<AdminProductDetailDto?> GetProductAsync(
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        Product? product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false);
        if (product is null)
        {
            return null;
        }

        List<ProductPlan> plans = await _db.ProductPlans.AsNoTracking()
            .Where(x => x.ProductId == productId)
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<Guid> planIds = plans.Select(x => x.Id).ToList();
        Dictionary<Guid, int> priceCounts = await _db.ProductPrices.AsNoTracking()
            .Where(x => planIds.Contains(x.PlanId))
            .GroupBy(x => x.PlanId)
            .Select(g => new { PlanId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.PlanId, x => x.Count, cancellationToken)
            .ConfigureAwait(false);

        return MapProductDetail(product, plans, priceCounts);
    }

    /// <summary>
    /// Creates an active product, an active plan and, unless the plan is invoiced or internal, a
    /// draft price, in one unit of work.
    /// </summary>
    /// <remarks>
    /// The per-step methods each enforce an ordering rule — a plan cannot activate before its
    /// product, a paid plan cannot activate without a usable price — which an operator working
    /// through the screens discovers one error at a time. Here the whole shape is known up front, so
    /// the rules are checked before anything is written and the three rows are saved together: a
    /// failure leaves no half-built product behind, which chaining the individual calls cannot
    /// promise.
    ///
    /// The price is deliberately left Draft. Publishing pushes it to the payment provider, and on a
    /// platform with no live provider that is the step that fails — yet nothing about licensing needs
    /// it, so it is not part of getting a plan ready to grant.
    /// </remarks>
    public async Task<AdminQuickSetupResultDto> QuickSetupProductAsync(
        Guid operatorId,
        string operatorEmail,
        AdminQuickSetupProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string productName = RequireName(request.ProductName);
        string planName = RequireName(request.PlanName);
        string productCode = Slug(productName, nameof(request.ProductName));
        string planCode = Slug(planName, nameof(request.PlanName));

        if (request.InstallationLimit < 1)
        {
            throw new ArgumentException("A plan must cover at least one installation.");
        }

        if (request.TrialDays < 0)
        {
            throw new ArgumentException("Trial days must be zero or greater.");
        }

        if (await _db.Products
                .AnyAsync(x => x.Code == productCode || x.Sku == productCode, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new InvalidOperationException(
                $"A product already exists with the code '{productCode}', derived from this name. "
                    + "Choose a different product name, or add the plan to the existing product.");
        }

        // Interval decides the billing type: a recurring charge is a subscription, a one-off is a
        // perpetual purchase. An invoiced plan is a subscription that no provider ever sees.
        BillingInterval interval = BillingInterval.None;
        long amountMinor = 0;
        string currency = string.Empty;
        if (!request.InvoicedOrInternal)
        {
            if (request.AmountMinor <= 0)
            {
                throw new ArgumentException(
                    "A priced plan needs an amount above zero. For a plan with no price, choose "
                        + "invoiced or internal instead.");
            }

            currency = RequireName(request.Currency).ToUpperInvariant();
            amountMinor = request.AmountMinor;
            Money.Validate(currency, amountMinor);
            interval = ParseBillingInterval(request.BillingInterval, allowNone: true);
        }

        BillingType billingType = request.InvoicedOrInternal || interval != BillingInterval.None
            ? BillingType.Subscription
            : BillingType.PerpetualPurchase;

        // Selected features are validated against the package's own catalogue. Inqivo paid
        // plans must explicitly include Pro keys; an omitted list never grants paid access.
        string? capabilitiesJson = request.Capabilities is { Count: > 0 }
            ? SerializeCapabilities(request.Capabilities, PackageCapabilityCatalog.For(TrimOrNull(request.PackageId)))
            : null;
        ValidateExplicitPlanCapabilities(request.PackageId, billingType, capabilitiesJson);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = productCode,
            Sku = productCode,
            Name = productName,
            Description = TrimOrNull(request.Description),
            PackageId = TrimOrNull(request.PackageId),
            SortOrder = 0,
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var plan = new ProductPlan
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = planCode,
            Name = planName,
            Description = null,
            BillingType = billingType,
            BillingInterval = interval,
            TrialDays = request.TrialDays,
            InstallationLimit = request.InstallationLimit,
            EntitlementType = planCode,
            CapabilitiesJson = capabilitiesJson,
            // An invoiced or internal plan is provisioned by an operator, which is also what lets it
            // be active with no price at all.
            RequiresManualProvisioning = request.InvoicedOrInternal,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        plan.ApplyStatus(ProductPlanStatus.Active);

        ProductPrice? price = null;
        if (!request.InvoicedOrInternal)
        {
            price = new ProductPrice
            {
                Id = Guid.NewGuid(),
                PlanId = plan.Id,
                Currency = currency,
                AmountMinor = amountMinor,
                BillingInterval = interval,
                Status = ProductPriceStatus.Draft,
                EffectiveFromUtc = now,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
        }

        _db.Products.Add(product);
        _db.ProductPlans.Add(plan);
        if (price is not null)
        {
            _db.ProductPrices.Add(price);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await AuditAsync(
                operatorId,
                operatorEmail,
                "CatalogQuickSetup",
                "Product",
                product.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return new AdminQuickSetupResultDto
        {
            ProductId = product.Id,
            PlanId = plan.Id,
            PriceId = price?.Id,
            ProductName = product.Name,
            PlanName = plan.Name,
            InstallationLimit = plan.InstallationLimit,
            ReadyToGrant = true,
            NeedsPricePublishedToSellOnline = price is not null,
        };
    }

    public async Task<AdminProductDetailDto> CreateProductAsync(
        Guid operatorId,
        string operatorEmail,
        CreateAdminProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string code = NormalizeCode(request.Code);
        string sku = NormalizeCode(request.Sku);
        if (await _db.Products.AnyAsync(x => x.Code == code || x.Sku == sku, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("A product with the same code or SKU already exists.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var product = new Product
        {
            Id = Guid.NewGuid(),
            Code = code,
            Sku = sku,
            Name = RequireName(request.Name),
            Description = TrimOrNull(request.Description),
            PackageId = TrimOrNull(request.PackageId),
            DocumentationUrl = TrimOrNull(request.DocumentationUrl),
            IconUrl = TrimOrNull(request.IconUrl),
            SortOrder = request.SortOrder,
            Status = ProductCatalogStatus.Draft,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        _db.Products.Add(product);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "ProductCreated",
                "Product",
                product.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetProductAsync(product.Id, cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AdminProductDetailDto> UpdateProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        UpdateAdminProductRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        string? packageId = TrimOrNull(request.PackageId);
        if (PackageCapabilityCatalog.RequiresExplicitCapabilities(packageId))
        {
            // Changing the package identity cannot bypass the active plan's capability contract.
            List<ProductPlan> activePlans = await _db.ProductPlans.AsNoTracking()
                .Where(x => x.ProductId == productId && (x.Status == ProductPlanStatus.Active
                    || (x.IsActive && x.Status != ProductPlanStatus.Retired)))
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            foreach (ProductPlan activePlan in activePlans)
            {
                ValidateExplicitPlanCapabilities(packageId, activePlan.BillingType, activePlan.CapabilitiesJson);
            }
        }

        product.Name = RequireName(request.Name);
        product.Description = TrimOrNull(request.Description);
        product.PackageId = packageId;
        product.DocumentationUrl = TrimOrNull(request.DocumentationUrl);
        product.IconUrl = TrimOrNull(request.IconUrl);
        product.SortOrder = request.SortOrder;
        product.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "ProductUpdated",
                "Product",
                product.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetProductAsync(product.Id, cancellationToken).ConfigureAwait(false))!;
    }

    public async Task ActivateProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");
        if (product.Status == ProductCatalogStatus.Retired)
        {
            throw new InvalidOperationException("Retired products cannot be reactivated. Create a new product.");
        }

        product.Status = ProductCatalogStatus.Active;
        product.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "ProductActivated",
                "Product",
                product.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RetireProductAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CancellationToken cancellationToken = default)
    {
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        product.Status = ProductCatalogStatus.Retired;
        product.UpdatedUtc = now;

        List<ProductPlan> plans = await _db.ProductPlans.Where(x => x.ProductId == productId).ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (ProductPlan plan in plans.Where(x => x.Status != ProductPlanStatus.Retired))
        {
            plan.ApplyStatus(ProductPlanStatus.Retired);
            plan.UpdatedUtc = now;
        }

        List<Guid> planIds = plans.Select(x => x.Id).ToList();
        List<ProductPrice> prices = await _db.ProductPrices
            .Where(x => planIds.Contains(x.PlanId) && x.Status != ProductPriceStatus.Retired)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (ProductPrice price in prices)
        {
            price.Status = ProductPriceStatus.Retired;
            price.EffectiveUntilUtc ??= now;
            price.UpdatedUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "ProductRetired",
                "Product",
                product.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminPlanDetailDto?> GetPlanAsync(Guid planId, CancellationToken cancellationToken = default)
    {
        ProductPlan? plan = await _db.ProductPlans.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false);
        if (plan is null)
        {
            return null;
        }

        Product? product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false);
        List<ProductPrice> prices = await _db.ProductPrices.AsNoTracking()
            .Where(x => x.PlanId == planId)
            .OrderBy(x => x.AmountMinor)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, PaymentProviderCatalogMapping> mappings = await LoadPriceMappingsAsync(
                prices.Select(x => x.Id).ToList(),
                cancellationToken)
            .ConfigureAwait(false);

        return MapPlanDetail(plan, product, prices, mappings);
    }

    public async Task<AdminPlanDetailDto> CreatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid productId,
        CreateAdminPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == productId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        string code = NormalizeCode(request.Code);
        if (await _db.ProductPlans.AnyAsync(x => x.ProductId == productId && x.Code == code, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new InvalidOperationException("A plan with the same code already exists for this product.");
        }

        ValidatePlanRules(request.TrialDays, request.InstallationLimit, request.BillingType);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var plan = new ProductPlan
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = code,
            Name = RequireName(request.Name),
            Description = TrimOrNull(request.Description),
            BillingType = ParseBillingType(request.BillingType),
            BillingInterval = ParseBillingInterval(request.BillingInterval, allowNone: true),
            TrialDays = request.TrialDays,
            InstallationLimit = request.InstallationLimit,
            EntitlementType = RequireName(request.EntitlementType),
            FeaturesJson = SerializeFeatures(request.Features),
            RequiresManualProvisioning = request.RequiresManualProvisioning,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        plan.ApplyStatus(ProductPlanStatus.Draft);
        _db.ProductPlans.Add(plan);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanCreated",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetPlanAsync(plan.Id, cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AdminPlanDetailDto> UpdatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        if (plan.Status == ProductPlanStatus.Retired)
        {
            throw new InvalidOperationException("Retired plans cannot be edited.");
        }

        ValidatePlanRules(request.TrialDays, request.InstallationLimit, plan.BillingType.ToString());

        plan.Name = RequireName(request.Name);
        plan.Description = TrimOrNull(request.Description);
        plan.TrialDays = request.TrialDays;
        bool moreSites = request.InstallationLimit > plan.InstallationLimit;
        plan.InstallationLimit = request.InstallationLimit;
        plan.EntitlementType = RequireName(request.EntitlementType);
        plan.FeaturesJson = SerializeFeatures(request.Features);
        plan.RequiresManualProvisioning = request.RequiresManualProvisioning;
        plan.UpdatedUtc = DateTimeOffset.UtcNow;
        if (moreSites && plan.BillingType != BillingType.Free)
        {
            await RaiseSiteLimitsAsync(plan, cancellationToken).ConfigureAwait(false);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanUpdated",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetPlanAsync(plan.Id, cancellationToken).ConfigureAwait(false))!;
    }

    /// <summary>
    /// Gives customers who already have the plan the extra sites too. Only ever up: a lower number is for new
    /// customers and renewals, never taken from someone in the middle of what they paid for.
    /// </summary>
    private async Task RaiseSiteLimitsAsync(ProductPlan plan, CancellationToken cancellationToken)
    {
        // Parts of a bundle follow the bundle's number, not the one of their own plan.
        List<Entitlement> held = await _db.Entitlements
            .Where(x => x.InstallationLimit < plan.InstallationLimit
                && (x.Status == EntitlementStatus.Active || x.Status == EntitlementStatus.Grace)
                && ((x.PlanId == plan.Id && x.ParentEntitlementId == null)
                    || _db.Entitlements.Any(parent => parent.Id == x.ParentEntitlementId && parent.PlanId == plan.Id)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (Entitlement entitlement in held)
        {
            entitlement.InstallationLimit = plan.InstallationLimit;
            entitlement.UpdatedUtc = now;
            // Sites that were waiting for a place get one the ordinary way.
            CommercialOutboxHelper.EnqueueEntitlementActivated(_db, entitlement.Id, now);
        }
    }

    public async Task<AdminPlanDetailDto> UpdatePlanCapabilitiesAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanCapabilitiesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        if (plan.Status == ProductPlanStatus.Retired)
        {
            throw new InvalidOperationException("Retired plans cannot be edited.");
        }

        Product? product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false);
        string? capabilitiesJson = request.Restrict
            ? SerializeCapabilities(request.Capabilities, PackageCapabilityCatalog.For(product?.PackageId))
            : null;
        if (plan.Status == ProductPlanStatus.Active || plan.IsActive)
        {
            ValidateExplicitPlanCapabilities(product?.PackageId, plan.BillingType, capabilitiesJson);
        }

        plan.CapabilitiesJson = capabilitiesJson;
        plan.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanCapabilitiesUpdated",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetPlanAsync(plan.Id, cancellationToken).ConfigureAwait(false))!;
    }

    public async Task<AdminPlanDetailDto> UpdatePlanAllowancesAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        UpdateAdminPlanAllowancesRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        if (plan.Status == ProductPlanStatus.Retired)
        {
            throw new InvalidOperationException("Retired plans cannot be edited.");
        }

        plan.AllowancesJson = AllowanceRules.Serialize(request.Allowances);
        plan.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanAllowancesUpdated",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return (await GetPlanAsync(plan.Id, cancellationToken).ConfigureAwait(false))!;
    }

    public async Task ActivatePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        if (product.Status != ProductCatalogStatus.Active)
        {
            throw new InvalidOperationException("Product must be Active before activating a plan.");
        }

        if (plan.Status == ProductPlanStatus.Retired)
        {
            throw new InvalidOperationException("Retired plans cannot be activated.");
        }

        if (plan.InstallationLimit < 0 || plan.TrialDays < 0)
        {
            throw new InvalidOperationException("Installation limit and trial days must be non-negative.");
        }

        ValidateExplicitPlanCapabilities(product.PackageId, plan.BillingType, plan.CapabilitiesJson);

        if (!plan.RequiresManualProvisioning
            && plan.BillingType is BillingType.Subscription or BillingType.PerpetualPurchase)
        {
            bool hasUsablePrice = await _db.ProductPrices.AnyAsync(
                    x => x.PlanId == plan.Id
                        && x.Status != ProductPriceStatus.Retired,
                    cancellationToken)
                .ConfigureAwait(false);
            if (!hasUsablePrice)
            {
                throw new InvalidOperationException(
                    "Paid plans require at least one usable (Draft or Active) price before activation.");
            }
        }

        plan.ApplyStatus(ProductPlanStatus.Active);
        plan.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanActivated",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RetirePlanAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CancellationToken cancellationToken = default)
    {
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        DateTimeOffset now = DateTimeOffset.UtcNow;
        plan.ApplyStatus(ProductPlanStatus.Retired);
        plan.UpdatedUtc = now;

        List<ProductPrice> prices = await _db.ProductPrices
            .Where(x => x.PlanId == planId && x.Status != ProductPriceStatus.Retired)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (ProductPrice price in prices)
        {
            price.Status = ProductPriceStatus.Retired;
            price.EffectiveUntilUtc ??= now;
            price.UpdatedUtc = now;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PlanRetired",
                "ProductPlan",
                plan.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminPriceSummaryDto> CreatePriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid planId,
        CreateAdminPriceRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        if (plan.Status == ProductPlanStatus.Retired)
        {
            throw new InvalidOperationException("Cannot add prices to a retired plan.");
        }

        if (plan.BillingType == BillingType.Free)
        {
            throw new InvalidOperationException("A free plan has no price. Add a separate plan to sell.");
        }

        string currency = request.Currency.Trim().ToUpperInvariant();
        Money.Validate(currency, request.AmountMinor);
        BillingInterval interval = ParseBillingInterval(request.BillingInterval, allowNone: request.AmountMinor == 0);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var price = new ProductPrice
        {
            Id = Guid.NewGuid(),
            PlanId = plan.Id,
            Currency = currency,
            AmountMinor = request.AmountMinor,
            BillingInterval = interval,
            Status = ProductPriceStatus.Draft,
            EffectiveFromUtc = request.EffectiveFromUtc ?? now,
            EffectiveUntilUtc = request.EffectiveUntilUtc,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        _db.ProductPrices.Add(price);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PriceCreated",
                "ProductPrice",
                price.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return await MapPriceAsync(price, plan.ProductId, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AdminPriceSummaryDto> PublishPriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default)
    {
        ProductPrice price = await _db.ProductPrices.FirstOrDefaultAsync(x => x.Id == priceId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Price not found.");
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == price.PlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        if (price.Status == ProductPriceStatus.Retired)
        {
            throw new InvalidOperationException("Retired prices cannot be published.");
        }

        if (product.Status != ProductCatalogStatus.Active || plan.Status != ProductPlanStatus.Active)
        {
            throw new InvalidOperationException("Product and plan must be Active before publishing a price.");
        }

        if (price.AmountMinor > 0 && !plan.RequiresManualProvisioning)
        {
            AdminPriceSummaryDto synced = await SyncPriceInternalAsync(
                    operatorId,
                    operatorEmail,
                    price,
                    plan,
                    product,
                    auditAction: "PricePublished",
                    cancellationToken)
                .ConfigureAwait(false);
            if (!string.Equals(synced.SyncStatus, nameof(ProviderCatalogSyncStatus.Synced), StringComparison.Ordinal)
                && !string.Equals(synced.SyncStatus, nameof(ProviderCatalogSyncStatus.NotRequired), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    synced.SyncError ?? "Provider sync failed. Price was not published.");
            }

            return synced;
        }

        price.Status = ProductPriceStatus.Active;
        price.UpdatedUtc = DateTimeOffset.UtcNow;
        await EnsureNotRequiredMappingAsync(price, plan.ProductId, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PricePublished",
                "ProductPrice",
                price.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);

        return await MapPriceAsync(price, plan.ProductId, cancellationToken).ConfigureAwait(false);
    }

    public async Task RetirePriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default)
    {
        ProductPrice price = await _db.ProductPrices.FirstOrDefaultAsync(x => x.Id == priceId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Price not found.");

        // Historical immutability: never mutate amount/currency; only retire.
        price.Status = ProductPriceStatus.Retired;
        price.EffectiveUntilUtc ??= DateTimeOffset.UtcNow;
        price.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(
                operatorId,
                operatorEmail,
                "PriceRetired",
                "ProductPrice",
                price.Id,
                AdminAuditOutcome.Succeeded,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminPriceSummaryDto> SyncPriceAsync(
        Guid operatorId,
        string operatorEmail,
        Guid priceId,
        CancellationToken cancellationToken = default)
    {
        ProductPrice price = await _db.ProductPrices.FirstOrDefaultAsync(x => x.Id == priceId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Price not found.");
        ProductPlan plan = await _db.ProductPlans.FirstOrDefaultAsync(x => x.Id == price.PlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");
        Product product = await _db.Products.FirstOrDefaultAsync(x => x.Id == plan.ProductId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Product not found.");

        return await SyncPriceInternalAsync(
                operatorId,
                operatorEmail,
                price,
                plan,
                product,
                auditAction: "ProviderSyncRetried",
                cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminPaymentProviderStatusDto> GetPaymentProviderStatusAsync(
        string provider,
        CancellationToken cancellationToken = default)
    {
        IPaymentCatalogProvider catalogProvider = _catalogProviders.Resolve(provider);
        PaymentProviderMode mode = catalogProvider.Mode;
        bool secretConfigured = !string.IsNullOrWhiteSpace(_commerce.StripeSecretKey);
        bool webhookConfigured = !string.IsNullOrWhiteSpace(_commerce.StripeWebhookSecret);
        bool publishableConfigured = !string.IsNullOrWhiteSpace(_commerce.StripePublishableKey);

        if (string.Equals(catalogProvider.ProviderName, "Test", StringComparison.OrdinalIgnoreCase))
        {
            secretConfigured = true;
            webhookConfigured = !string.IsNullOrWhiteSpace(_commerce.TestWebhookSecret);
            publishableConfigured = true;
        }

        List<DateTimeOffset> webhookTimes = await _db.ProcessedPaymentEvents.AsNoTracking()
            .Where(x => x.Provider == ToProviderKind(catalogProvider.ProviderName))
            .Select(x => x.ProcessedUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset? lastWebhook = webhookTimes.Count == 0 ? null : webhookTimes.Max();

        string status = "NotConfigured";
        string? issue = null;
        if (string.Equals(catalogProvider.ProviderName, "Test", StringComparison.OrdinalIgnoreCase))
        {
            status = _environment.IsProduction() ? "InvalidInProduction" : "Connected";
            if (_environment.IsProduction())
            {
                issue = "Test provider must never be active in Production commerce.";
            }
        }
        else if (secretConfigured && webhookConfigured)
        {
            status = "Connected";
            if (string.IsNullOrWhiteSpace(_commerce.PublicApiBaseUrl))
            {
                issue = "Set Ecosystem:Commerce:PublicApiBaseUrl so the Stripe webhook endpoint URL can be displayed and registered.";
            }
        }
        else if (secretConfigured)
        {
            status = "PartiallyConfigured";
            issue = string.IsNullOrWhiteSpace(_commerce.PublicApiBaseUrl)
                ? "Webhook signing secret is not configured. Also set Ecosystem:Commerce:PublicApiBaseUrl for the Stripe webhook endpoint URL."
                : "Webhook signing secret is not configured.";
        }
        else
        {
            issue = "Stripe secret key is not configured.";
        }

        string? webhookEndpoint = string.IsNullOrWhiteSpace(_commerce.PublicApiBaseUrl)
            ? null
            : $"{_commerce.PublicApiBaseUrl.TrimEnd('/')}/api/ecosystem/v1/payments/webhook";

        return new AdminPaymentProviderStatusDto
        {
            Provider = catalogProvider.ProviderName,
            Mode = mode.ToString(),
            Status = status,
            SecretKeyConfigured = secretConfigured,
            WebhookSecretConfigured = webhookConfigured,
            PublishableKeyConfigured = publishableConfigured,
            WebhookEndpoint = webhookEndpoint,
            LastWebhookUtc = lastWebhook,
            LastSuccessfulWebhookUtc = lastWebhook,
            RecentFailureCount = 0,
            ConfigurationIssue = issue,
        };
    }

    public async Task<AdminPaymentProviderTestResultDto> TestPaymentProviderAsync(
        Guid operatorId,
        string operatorEmail,
        string provider,
        CancellationToken cancellationToken = default)
    {
        IPaymentCatalogProvider catalogProvider = _catalogProviders.Resolve(provider);
        PaymentCatalogConnectionResult result = await catalogProvider
            .TestConnectionAsync(cancellationToken)
            .ConfigureAwait(false);

        await AuditAsync(
                operatorId,
                operatorEmail,
                "ProviderConnectionTested",
                "PaymentProvider",
                null,
                string.Equals(result.Result, "Connected", StringComparison.OrdinalIgnoreCase)
                    ? AdminAuditOutcome.Succeeded
                    : AdminAuditOutcome.Failed,
                cancellationToken,
                detailJson: JsonSerializer.Serialize(new { provider = catalogProvider.ProviderName, result = result.Result }, JsonOptions))
            .ConfigureAwait(false);

        return new AdminPaymentProviderTestResultDto
        {
            Provider = catalogProvider.ProviderName,
            Result = result.Result,
            Detail = result.Detail,
        };
    }

    public async Task<IReadOnlyList<AdminPaymentEventDto>> ListPaymentEventsAsync(
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 200);
        List<ProcessedPaymentEvent> events = await _db.ProcessedPaymentEvents.AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        events = events.OrderByDescending(x => x.ProcessedUtc).Take(take).ToList();

        List<PaymentRecord> recentPayments = await _db.PaymentRecords.AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        recentPayments = recentPayments.OrderByDescending(x => x.CreatedUtc).Take(take).ToList();

        List<AdminPaymentEventDto> rows = events.Select(e => new AdminPaymentEventDto
        {
            TimeUtc = e.ProcessedUtc,
            Type = e.EventType,
            Provider = e.Provider.ToString(),
            Status = "Processed",
            RelatedSubscriptionId = null,
            CorrelationId = e.ProviderEventId,
        }).ToList();

        rows.AddRange(recentPayments.Select(p => new AdminPaymentEventDto
        {
            TimeUtc = p.PaidUtc ?? p.CreatedUtc,
            Type = "payment.record",
            Provider = p.Provider.ToString(),
            Status = p.Status.ToString(),
            RelatedSubscriptionId = p.SubscriptionId,
            CorrelationId = p.ProviderPaymentReference,
        }));

        return rows.OrderByDescending(x => x.TimeUtc).Take(take).ToList();
    }

    private async Task<AdminPriceSummaryDto> SyncPriceInternalAsync(
        Guid operatorId,
        string operatorEmail,
        ProductPrice price,
        ProductPlan plan,
        Product product,
        string auditAction,
        CancellationToken cancellationToken)
    {
        IPaymentCatalogProvider provider = _catalogProviders.Resolve();
        PaymentProviderMode mode = provider.Mode;

        if (price.AmountMinor == 0 || plan.RequiresManualProvisioning)
        {
            price.Status = ProductPriceStatus.Active;
            price.UpdatedUtc = DateTimeOffset.UtcNow;
            await EnsureNotRequiredMappingAsync(price, product.Id, cancellationToken).ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await AuditAsync(operatorId, operatorEmail, auditAction, "ProductPrice", price.Id, AdminAuditOutcome.Succeeded, cancellationToken)
                .ConfigureAwait(false);
            return await MapPriceAsync(price, product.Id, cancellationToken).ConfigureAwait(false);
        }

        PaymentProviderCatalogMapping productMapping = await GetOrCreateProductMappingAsync(
                provider.ProviderName,
                mode,
                product,
                cancellationToken)
            .ConfigureAwait(false);

        if (productMapping.SyncStatus != ProviderCatalogSyncStatus.Synced
            || string.IsNullOrWhiteSpace(productMapping.ProviderProductReference))
        {
            PaymentCatalogEnsureProductResult productResult = await provider.EnsureProductAsync(
                    new PaymentCatalogEnsureProductRequest
                    {
                        ProductId = product.Id,
                        Code = product.Code,
                        Name = product.Name,
                        Description = product.Description,
                        IdempotencyKey = productMapping.IdempotencyKey,
                        ExistingProviderProductReference = productMapping.ProviderProductReference,
                    },
                    cancellationToken)
                .ConfigureAwait(false);

            if (!productResult.Succeeded || string.IsNullOrWhiteSpace(productResult.ProviderProductReference))
            {
                productMapping.SyncStatus = ProviderCatalogSyncStatus.Failed;
                productMapping.LastSyncError = productResult.SafeErrorMessage ?? productResult.ErrorCategory ?? "Provider rejected product.";
                productMapping.UpdatedUtc = DateTimeOffset.UtcNow;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                await AuditAsync(operatorId, operatorEmail, auditAction, "ProductPrice", price.Id, AdminAuditOutcome.Failed, cancellationToken)
                    .ConfigureAwait(false);
                return await MapPriceAsync(price, product.Id, cancellationToken).ConfigureAwait(false);
            }

            productMapping.ProviderProductReference = productResult.ProviderProductReference;
            productMapping.SyncStatus = ProviderCatalogSyncStatus.Synced;
            productMapping.LastSyncError = null;
            productMapping.LastSyncedUtc = DateTimeOffset.UtcNow;
            productMapping.UpdatedUtc = DateTimeOffset.UtcNow;
            await AuditAsync(
                    operatorId,
                    operatorEmail,
                    "ProviderMappingCreated",
                    "PaymentProviderCatalogMapping",
                    productMapping.Id,
                    AdminAuditOutcome.Succeeded,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        PaymentProviderCatalogMapping priceMapping = await GetOrCreatePriceMappingAsync(
                provider.ProviderName,
                mode,
                product.Id,
                price,
                cancellationToken)
            .ConfigureAwait(false);

        PaymentCatalogEnsurePriceResult priceResult = await provider.EnsurePriceAsync(
                new PaymentCatalogEnsurePriceRequest
                {
                    PriceId = price.Id,
                    ProductId = product.Id,
                    ProviderProductReference = productMapping.ProviderProductReference!,
                    Currency = price.Currency,
                    AmountMinor = price.AmountMinor,
                    BillingInterval = price.BillingInterval.ToString(),
                    IdempotencyKey = priceMapping.IdempotencyKey,
                    ExistingProviderPriceReference = priceMapping.ProviderPriceReference ?? price.ProviderPriceReference,
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (!priceResult.Succeeded || string.IsNullOrWhiteSpace(priceResult.ProviderPriceReference))
        {
            priceMapping.SyncStatus = ProviderCatalogSyncStatus.Failed;
            priceMapping.LastSyncError = priceResult.SafeErrorMessage ?? priceResult.ErrorCategory ?? "Provider rejected price.";
            priceMapping.UpdatedUtc = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await AuditAsync(operatorId, operatorEmail, auditAction, "ProductPrice", price.Id, AdminAuditOutcome.Failed, cancellationToken)
                .ConfigureAwait(false);
            return await MapPriceAsync(price, product.Id, cancellationToken).ConfigureAwait(false);
        }

        priceMapping.ProviderPriceReference = priceResult.ProviderPriceReference;
        priceMapping.ProviderProductReference = productMapping.ProviderProductReference;
        priceMapping.SyncStatus = ProviderCatalogSyncStatus.Synced;
        priceMapping.LastSyncError = null;
        priceMapping.LastSyncedUtc = DateTimeOffset.UtcNow;
        priceMapping.UpdatedUtc = DateTimeOffset.UtcNow;

        price.ProviderPriceReference = priceResult.ProviderPriceReference;
        price.Status = ProductPriceStatus.Active;
        price.UpdatedUtc = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await AuditAsync(operatorId, operatorEmail, auditAction, "ProductPrice", price.Id, AdminAuditOutcome.Succeeded, cancellationToken)
            .ConfigureAwait(false);
        return await MapPriceAsync(price, product.Id, cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureNotRequiredMappingAsync(
        ProductPrice price,
        Guid productId,
        CancellationToken cancellationToken)
    {
        IPaymentCatalogProvider provider = _catalogProviders.Resolve();
        PaymentProviderCatalogMapping mapping = await GetOrCreatePriceMappingAsync(
                provider.ProviderName,
                provider.Mode,
                productId,
                price,
                cancellationToken)
            .ConfigureAwait(false);
        mapping.SyncStatus = ProviderCatalogSyncStatus.NotRequired;
        mapping.LastSyncError = null;
        mapping.LastSyncedUtc = DateTimeOffset.UtcNow;
        mapping.UpdatedUtc = DateTimeOffset.UtcNow;
    }

    private async Task<PaymentProviderCatalogMapping> GetOrCreateProductMappingAsync(
        string provider,
        PaymentProviderMode mode,
        Product product,
        CancellationToken cancellationToken)
    {
        string key = $"product:{provider}:{mode}:{product.Id:D}";
        PaymentProviderCatalogMapping? mapping = await _db.PaymentProviderCatalogMappings
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken)
            .ConfigureAwait(false);
        if (mapping is not null)
        {
            if (mapping.ProviderMode != mode)
            {
                throw new InvalidOperationException("Test/Live provider mappings cannot be mixed.");
            }

            return mapping;
        }

        mapping = new PaymentProviderCatalogMapping
        {
            Id = Guid.NewGuid(),
            Provider = provider,
            ProviderMode = mode,
            ProductId = product.Id,
            IdempotencyKey = key,
            SyncStatus = ProviderCatalogSyncStatus.Pending,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        _db.PaymentProviderCatalogMappings.Add(mapping);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return mapping;
    }

    private async Task<PaymentProviderCatalogMapping> GetOrCreatePriceMappingAsync(
        string provider,
        PaymentProviderMode mode,
        Guid productId,
        ProductPrice price,
        CancellationToken cancellationToken)
    {
        string key = $"price:{provider}:{mode}:{price.Id:D}";
        PaymentProviderCatalogMapping? mapping = await _db.PaymentProviderCatalogMappings
            .FirstOrDefaultAsync(x => x.IdempotencyKey == key, cancellationToken)
            .ConfigureAwait(false);
        if (mapping is not null)
        {
            if (mapping.ProviderMode != mode)
            {
                throw new InvalidOperationException("Test/Live provider mappings cannot be mixed.");
            }

            return mapping;
        }

        mapping = new PaymentProviderCatalogMapping
        {
            Id = Guid.NewGuid(),
            Provider = provider,
            ProviderMode = mode,
            ProductId = productId,
            PriceId = price.Id,
            ProviderPriceReference = price.ProviderPriceReference,
            IdempotencyKey = key,
            SyncStatus = ProviderCatalogSyncStatus.Pending,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        _db.PaymentProviderCatalogMappings.Add(mapping);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return mapping;
    }

    private async Task<Dictionary<Guid, PaymentProviderCatalogMapping>> LoadPriceMappingsAsync(
        IReadOnlyList<Guid> priceIds,
        CancellationToken cancellationToken)
    {
        if (priceIds.Count == 0)
        {
            return new Dictionary<Guid, PaymentProviderCatalogMapping>();
        }

        List<PaymentProviderCatalogMapping> rows = await _db.PaymentProviderCatalogMappings.AsNoTracking()
            .Where(x => x.PriceId != null && priceIds.Contains(x.PriceId.Value))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .GroupBy(x => x.PriceId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedUtc).First());
    }

    private async Task<AdminPriceSummaryDto> MapPriceAsync(
        ProductPrice price,
        Guid productId,
        CancellationToken cancellationToken)
    {
        Dictionary<Guid, PaymentProviderCatalogMapping> mappings = await LoadPriceMappingsAsync([price.Id], cancellationToken)
            .ConfigureAwait(false);
        mappings.TryGetValue(price.Id, out PaymentProviderCatalogMapping? mapping);
        return MapPrice(price, productId, mapping);
    }

    private static AdminProductDetailDto MapProductDetail(
        Product product,
        IReadOnlyList<ProductPlan> plans,
        IReadOnlyDictionary<Guid, int> priceCounts) => new()
    {
        Id = product.Id,
        Name = product.Name,
        Code = product.Code,
        Sku = product.Sku,
        Description = product.Description,
        PackageId = product.PackageId,
        DocumentationUrl = product.DocumentationUrl,
        IconUrl = product.IconUrl,
        Status = product.Status.ToString(),
        SortOrder = product.SortOrder,
        PlanCount = plans.Count,
        CreatedUtc = product.CreatedUtc,
        UpdatedUtc = product.UpdatedUtc,
        Plans = plans.Select(p => new AdminPlanSummaryDto
        {
            Id = p.Id,
            ProductId = p.ProductId,
            Code = p.Code,
            Name = p.Name,
            Description = p.Description,
            BillingType = p.BillingType.ToString(),
            BillingInterval = p.BillingInterval.ToString(),
            TrialDays = p.TrialDays,
            InstallationLimit = p.InstallationLimit,
            EntitlementType = p.EntitlementType,
            Status = ResolvePlanStatus(p),
            RequiresManualProvisioning = p.RequiresManualProvisioning,
            Features = DeserializeFeatures(p.FeaturesJson),
            PriceCount = priceCounts.GetValueOrDefault(p.Id),
            CreatedUtc = p.CreatedUtc,
            UpdatedUtc = p.UpdatedUtc,
        }).ToList(),
    };

    private static AdminPlanDetailDto MapPlanDetail(
        ProductPlan plan,
        Product? product,
        IReadOnlyList<ProductPrice> prices,
        IReadOnlyDictionary<Guid, PaymentProviderCatalogMapping> mappings) => new()
    {
        Id = plan.Id,
        ProductId = plan.ProductId,
        ProductName = product?.Name,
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
        Capabilities = DeserializeCapabilities(plan.CapabilitiesJson)
            ?? (PackageCapabilityCatalog.RequiresExplicitCapabilities(product?.PackageId) ? [] : null),
        RequiresExplicitCapabilities = PackageCapabilityCatalog.RequiresExplicitCapabilities(product?.PackageId),
        CapabilityCatalog = PackageCapabilityCatalog.For(product?.PackageId),
        Allowances = AllowanceRules.Parse(plan.AllowancesJson)
            .Select(x => new AdminPlanAllowanceDto { Key = x.Key, Limit = x.Value })
            .ToList(),
        Prices = prices.Select(p => MapPrice(p, plan.ProductId, mappings.GetValueOrDefault(p.Id))).ToList(),
        CreatedUtc = plan.CreatedUtc,
        UpdatedUtc = plan.UpdatedUtc,
    };

    private static AdminPriceSummaryDto MapPrice(
        ProductPrice price,
        Guid productId,
        PaymentProviderCatalogMapping? mapping) => new()
    {
        Id = price.Id,
        PlanId = price.PlanId,
        ProductId = productId,
        Currency = price.Currency,
        AmountMinor = price.AmountMinor,
        BillingInterval = price.BillingInterval.ToString(),
        Status = price.Status.ToString(),
        EffectiveFromUtc = price.EffectiveFromUtc,
        EffectiveUntilUtc = price.EffectiveUntilUtc,
        ProviderPriceReference = mapping?.ProviderPriceReference ?? price.ProviderPriceReference,
        SyncStatus = mapping?.SyncStatus.ToString() ?? (price.Status == ProductPriceStatus.Draft ? "Pending" : "NotRequired"),
        SyncError = mapping?.LastSyncError,
        LastSyncedUtc = mapping?.LastSyncedUtc,
        ProviderMode = mapping?.ProviderMode.ToString(),
    };

    private static string ResolvePlanStatus(ProductPlan plan)
    {
        if (plan.Status is ProductPlanStatus.Draft or ProductPlanStatus.Active or ProductPlanStatus.Retired)
        {
            // Prefer explicit status when populated; fall back for legacy rows.
            if (plan.Status != ProductPlanStatus.Draft || !plan.IsActive)
            {
                if (plan.Status == ProductPlanStatus.Draft && plan.IsActive)
                {
                    return nameof(ProductPlanStatus.Active);
                }

                return plan.Status.ToString();
            }
        }

        return plan.IsActive ? nameof(ProductPlanStatus.Active) : nameof(ProductPlanStatus.Draft);
    }

    private async Task AuditAsync(
        Guid operatorId,
        string operatorEmail,
        string action,
        string targetType,
        Guid? targetId,
        AdminAuditOutcome outcome,
        CancellationToken cancellationToken,
        string? detailJson = null)
    {
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                action,
                targetType,
                targetId?.ToString("D"),
                outcome,
                detailJson: detailJson,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private static PaymentProviderKind ToProviderKind(string provider) =>
        string.Equals(provider, "Stripe", StringComparison.OrdinalIgnoreCase)
            ? PaymentProviderKind.Stripe
            : PaymentProviderKind.Test;

    private static void ValidatePlanRules(int trialDays, int installationLimit, string billingType)
    {
        if (trialDays < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(trialDays), "Trial days must be zero or greater.");
        }

        if (installationLimit < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(installationLimit), "Installation limit must be zero or greater.");
        }

        _ = ParseBillingType(billingType);
    }

    private static BillingType ParseBillingType(string value)
    {
        if (!Enum.TryParse(value, ignoreCase: true, out BillingType parsed))
        {
            throw new ArgumentException($"Unknown billing type '{value}'.", nameof(value));
        }

        return parsed;
    }

    private static BillingInterval ParseBillingInterval(string? value, bool allowNone)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return allowNone ? BillingInterval.None : throw new ArgumentException("Billing interval is required.");
        }

        if (!Enum.TryParse(value, ignoreCase: true, out BillingInterval parsed))
        {
            // Accept Annual as Yearly.
            if (string.Equals(value, "Annual", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "Year", StringComparison.OrdinalIgnoreCase))
            {
                return BillingInterval.Yearly;
            }

            throw new ArgumentException($"Unknown billing interval '{value}'.", nameof(value));
        }

        if (!allowNone && parsed == BillingInterval.None)
        {
            throw new ArgumentException("Billing interval is required for this price.");
        }

        return parsed;
    }

    private static string NormalizeCode(string value)
    {
        string code = RequireName(value).Trim().ToLowerInvariant().Replace(' ', '-');
        if (code.Length is < 2 or > 64)
        {
            throw new ArgumentException("Code must be between 2 and 64 characters.");
        }

        return code;
    }

    /// <summary>
    /// A code derived from a display name, so the operator is never asked for one. Stricter than
    /// <see cref="NormalizeCode"/>, which only lowercases and replaces spaces: a name may hold dots,
    /// ampersands or punctuation that have no business in a code.
    /// </summary>
    private static string Slug(string value, string field)
    {
        var builder = new System.Text.StringBuilder(value.Length);
        foreach (char c in value.Trim().ToLowerInvariant())
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                builder.Append(c);
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        string slug = builder.ToString().Trim('-');
        if (slug.Length is < 2 or > 64)
        {
            throw new ArgumentException(
                $"'{value}' does not give a usable code. Use at least two letters or digits.",
                field);
        }

        return slug;
    }

    private static string RequireName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("Name is required.");
        }

        return value.Trim();
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static string? SerializeFeatures(IReadOnlyList<string>? features)
    {
        if (features is null || features.Count == 0)
        {
            return null;
        }

        List<string> cleaned = features
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.Ordinal)
            .Take(32)
            .ToList();
        return cleaned.Count == 0 ? null : JsonSerializer.Serialize(cleaned);
    }

    private static void ValidateExplicitPlanCapabilities(string? packageId, BillingType billingType, string? capabilitiesJson)
    {
        if (!PackageCapabilityCatalog.RequiresExplicitCapabilities(packageId))
        {
            return;
        }

        HashSet<string> chosen = new(DeserializeCapabilities(capabilitiesJson) ?? [], StringComparer.OrdinalIgnoreCase);
        if (billingType == BillingType.Free)
        {
            if (chosen.Count > 0)
            {
                throw new ArgumentException("Inqivo Free plans cannot include paid capabilities.");
            }

            return;
        }

        // Both billing models sell the same Pro feature set in V1. Do not silently expand null,
        // empty, partial or foreign lists into paid access.
        string[] paid = PackageCapabilityCatalog.For(packageId).Where(c => !c.Core).Select(c => c.Key).ToArray();
        if (paid.Length == 0 || !chosen.SetEquals(paid))
        {
            throw new ArgumentException("Inqivo Pro plans must explicitly select every paid capability (CRM, advanced workflows, webhooks and analytics).");
        }
    }

    /// <summary>
    /// The plan's feature keys as JSON. With a package catalogue only its keys are accepted (Basics are always on, so
    /// they are not stored); without one, any key is kept as typed.
    /// </summary>
    internal static string SerializeCapabilities(IReadOnlyList<string>? capabilities, IReadOnlyList<AdminCapabilityOptionDto> catalog)
    {
        List<string> keys = (capabilities ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => x.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (catalog.Count > 0)
        {
            string[] unknown = keys.Where(k => !catalog.Any(c => string.Equals(c.Key, k, StringComparison.OrdinalIgnoreCase))).ToArray();
            if (unknown.Length > 0)
            {
                throw new ArgumentException("Unknown feature(s) for this product: " + string.Join(", ", unknown) + ".");
            }

            keys = catalog.Where(c => !c.Core && keys.Contains(c.Key, StringComparer.OrdinalIgnoreCase)).Select(c => c.Key).ToList();
        }

        if (keys.Count > 500)
        {
            throw new ArgumentException("A plan can include at most 500 features.");
        }

        return JsonSerializer.Serialize(keys);
    }

    internal static IReadOnlyList<string>? DeserializeCapabilities(string? json)
    {
        if (json is null)
        {
            return null;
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
