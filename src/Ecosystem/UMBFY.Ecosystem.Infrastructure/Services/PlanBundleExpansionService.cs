using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class PlanBundleExpansionService : IPlanBundleExpansionService
{
    private readonly EcosystemDbContext _db;

    public PlanBundleExpansionService(EcosystemDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<int> ExpandAsync(Guid entitlementId, CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using IDbContextTransaction transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            Entitlement? parent = await _db.Entitlements
                .FirstOrDefaultAsync(x => x.Id == entitlementId, cancellationToken)
                .ConfigureAwait(false);

            if (parent?.PlanId is not { } bundlePlanId
                || parent.Status is not (EntitlementStatus.Active or EntitlementStatus.Grace))
            {
                return 0;
            }

            // A bundle's parts are not themselves bundles, so a part never expands again and this
            // cannot recurse however the catalogue is edited.
            if (parent.ParentEntitlementId is not null)
            {
                return 0;
            }

            List<Guid> includedPlanIds = await _db.PlanBundleItems
                .Where(x => x.BundlePlanId == bundlePlanId)
                .Select(x => x.IncludedPlanId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (includedPlanIds.Count == 0)
            {
                return 0;
            }

            List<Guid> alreadyExpanded = await _db.Entitlements
                .Where(x => x.ParentEntitlementId == parent.Id && x.PlanId != null)
                .Select(x => x.PlanId!.Value)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            List<ProductPlan> plans = await _db.ProductPlans
                .Where(x => includedPlanIds.Contains(x.Id) && !alreadyExpanded.Contains(x.Id))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            if (plans.Count == 0)
            {
                return 0;
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            int created = 0;
            foreach (ProductPlan plan in plans)
            {
                if (plan.Status != ProductPlanStatus.Active)
                {
                    // Retired between sale and expansion. Skipping is right: the customer is not
                    // given something the catalogue has withdrawn, and the rest of the bundle still
                    // arrives rather than the whole purchase failing.
                    continue;
                }

                Guid childId = Guid.NewGuid();
                _db.Entitlements.Add(new Entitlement
                {
                    Id = childId,
                    OrganizationId = parent.OrganizationId,
                    ProductId = plan.ProductId,
                    PlanId = plan.Id,
                    SourceType = parent.SourceType,
                    // Its own id: (OrganizationId, SourceType, SourceId) is unique, so every part of
                    // one bundle sharing the parent's id would collide on the second.
                    SourceId = childId,
                    ParentEntitlementId = parent.Id,
                    Status = parent.Status,
                    ValidFromUtc = parent.ValidFromUtc ?? now,
                    // The parts live and die with the purchase, not with their own plan's terms.
                    ValidUntilUtc = parent.ValidUntilUtc,
                    // The bundle's site count is what the customer bought: "five sites" means five
                    // sites of each included package, not five of whatever each plan sells alone.
                    InstallationLimit = parent.InstallationLimit,
                    CreatedUtc = now,
                    UpdatedUtc = now,
                });

                // Each part activates in its own right, which is what puts it on the customer's
                // sites through the ordinary path.
                CommercialOutboxHelper.EnqueueEntitlementActivated(_db, childId, now);
                created++;
            }

            if (created > 0)
            {
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return created;
        }).ConfigureAwait(false);
    }
}
