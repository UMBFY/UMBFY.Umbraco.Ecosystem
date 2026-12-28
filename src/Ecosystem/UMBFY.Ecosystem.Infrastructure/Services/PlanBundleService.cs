using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class PlanBundleService : IPlanBundleService
{
    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;

    public PlanBundleService(EcosystemDbContext db, IAdminAuditService audit)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public async Task<IReadOnlyList<AdminBundleItemDto>> GetContentsAsync(
        Guid bundlePlanId,
        CancellationToken cancellationToken = default)
    {
        return await (from item in _db.PlanBundleItems.AsNoTracking()
                      where item.BundlePlanId == bundlePlanId
                      join plan in _db.ProductPlans.AsNoTracking() on item.IncludedPlanId equals plan.Id
                      join product in _db.Products.AsNoTracking() on plan.ProductId equals product.Id
                      select new AdminBundleItemDto
                      {
                          PlanId = plan.Id,
                          ProductName = product.Name,
                          PlanName = plan.Name,
                          PackageId = product.PackageId,
                          PlanStatus = plan.Status.ToString(),
                          ProductStatus = product.Status.ToString(),
                          Deliverable = plan.Status == ProductPlanStatus.Active
                              && product.Status == ProductCatalogStatus.Active,
                      })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<AdminBundleCandidateDto>> GetCandidatesAsync(
        Guid bundlePlanId,
        CancellationToken cancellationToken = default)
    {
        List<Guid> alreadyIncluded = await _db.PlanBundleItems.AsNoTracking()
            .Where(x => x.BundlePlanId == bundlePlanId)
            .Select(x => x.IncludedPlanId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // A plan that is itself a bundle cannot go inside one: bundles are flat on purpose, so that
        // "what did this customer buy" stays a list rather than a graph walk.
        List<Guid> bundlePlanIds = await _db.PlanBundleItems.AsNoTracking()
            .Select(x => x.BundlePlanId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var rows = await (from plan in _db.ProductPlans.AsNoTracking()
                          join product in _db.Products.AsNoTracking() on plan.ProductId equals product.Id
                          where plan.Id != bundlePlanId && !alreadyIncluded.Contains(plan.Id)
                          orderby product.Name, plan.Name
                          select new
                          {
                              plan.Id,
                              ProductName = product.Name,
                              PlanName = plan.Name,
                              product.PackageId,
                              plan.BillingType,
                              PlanStatus = plan.Status,
                              ProductStatus = product.Status,
                          })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(row => new AdminBundleCandidateDto
        {
            PlanId = row.Id,
            ProductName = row.ProductName,
            PlanName = row.PlanName,
            PackageId = row.PackageId,
            UnavailableReason = bundlePlanIds.Contains(row.Id)
                ? "Already a bundle; bundles cannot contain bundles."
                : row.PlanStatus != ProductPlanStatus.Active
                    ? "The plan is not active."
                    : row.ProductStatus != ProductCatalogStatus.Active
                        ? "The product is not active."
                        : row.BillingType == BillingType.Free
                            ? "Free plans cannot be part of a bundle."
                            : null,
        }).ToList();
    }

    public async Task AddAsync(
        Guid operatorId,
        string operatorEmail,
        Guid bundlePlanId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default)
    {
        if (bundlePlanId == includedPlanId)
        {
            throw new InvalidOperationException("A plan cannot include itself.");
        }

        ProductPlan bundle = await _db.ProductPlans
            .FirstOrDefaultAsync(x => x.Id == bundlePlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Plan not found.");

        ProductPlan included = await _db.ProductPlans
            .FirstOrDefaultAsync(x => x.Id == includedPlanId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("The plan to include was not found.");

        if (included.Status != ProductPlanStatus.Active)
        {
            throw new InvalidOperationException("Only an active plan can be included in a bundle.");
        }

        if (included.BillingType == BillingType.Free || bundle.BillingType == BillingType.Free)
        {
            throw new InvalidOperationException("Free plans cannot be part of a bundle.");
        }

        bool includedProductActive = await _db.Products
            .AnyAsync(x => x.Id == included.ProductId && x.Status == ProductCatalogStatus.Active, cancellationToken)
            .ConfigureAwait(false);
        if (!includedProductActive)
        {
            throw new InvalidOperationException("The product of the plan to include is not active.");
        }

        // Flat by design, enforced from both ends: the plan being added must not be a bundle, and a
        // plan that is already inside one must not become a bundle itself.
        if (await _db.PlanBundleItems.AnyAsync(x => x.BundlePlanId == includedPlanId, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new InvalidOperationException("That plan is itself a bundle, and bundles cannot contain bundles.");
        }

        if (await _db.PlanBundleItems.AnyAsync(x => x.IncludedPlanId == bundlePlanId, cancellationToken)
                .ConfigureAwait(false))
        {
            throw new InvalidOperationException("This plan is already inside another bundle, so it cannot become one.");
        }

        if (await _db.PlanBundleItems
                .AnyAsync(x => x.BundlePlanId == bundlePlanId && x.IncludedPlanId == includedPlanId, cancellationToken)
                .ConfigureAwait(false))
        {
            return;
        }

        _db.PlanBundleItems.Add(new PlanBundleItem
        {
            Id = Guid.NewGuid(),
            BundlePlanId = bundle.Id,
            IncludedPlanId = included.Id,
            CreatedUtc = DateTimeOffset.UtcNow,
        });
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await AuditAsync(operatorId, operatorEmail, "BundleItemAdded", bundle.Id, included.Id, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RemoveAsync(
        Guid operatorId,
        string operatorEmail,
        Guid bundlePlanId,
        Guid includedPlanId,
        CancellationToken cancellationToken = default)
    {
        PlanBundleItem? item = await _db.PlanBundleItems
            .FirstOrDefaultAsync(
                x => x.BundlePlanId == bundlePlanId && x.IncludedPlanId == includedPlanId,
                cancellationToken)
            .ConfigureAwait(false);
        if (item is null)
        {
            return;
        }

        // Only the offer changes. Customers who already bought the bundle keep the entitlements it
        // gave them, because taking back something already sold is a commercial decision and not a
        // side effect of editing the catalogue.
        _db.PlanBundleItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await AuditAsync(operatorId, operatorEmail, "BundleItemRemoved", bundlePlanId, includedPlanId, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task AuditAsync(
        Guid operatorId,
        string operatorEmail,
        string action,
        Guid bundlePlanId,
        Guid includedPlanId,
        CancellationToken cancellationToken) =>
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                action,
                "ProductPlan",
                bundlePlanId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                detailJson: $$"""{"includedPlanId":"{{includedPlanId:D}}"}""",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
}
