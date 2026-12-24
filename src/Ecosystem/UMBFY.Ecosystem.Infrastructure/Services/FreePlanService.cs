using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class FreePlanService : IFreePlanService
{
    private readonly EcosystemDbContext _db;
    private readonly TimeProvider _time;
    private readonly ILogger<FreePlanService> _logger;

    public FreePlanService(EcosystemDbContext db, TimeProvider time, ILogger<FreePlanService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _time = time ?? throw new ArgumentNullException(nameof(time));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> EnsureAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        try
        {
            return await AddMissingAsync(installationId, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The caller's own work (a heartbeat, linking a website) is already saved, and the next heartbeat tries again.
            _db.ChangeTracker.Clear();
            _logger.LogError(ex, "Adding free licences to installation {InstallationId} failed.", installationId);
            return 0;
        }
    }

    private async Task<int> AddMissingAsync(Guid installationId, CancellationToken cancellationToken)
    {
        // Heartbeats call this for every website, so the usual answer (nothing to do) must not take a lock.
        if ((await MissingAsync(installationId, cancellationToken).ConfigureAwait(false)).Count == 0)
        {
            return 0;
        }

        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using IDbContextTransaction transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);

            Guid organizationId = await _db.Installations.AsNoTracking()
                .Where(x => x.Id == installationId)
                .Select(x => x.OrganizationId)
                .FirstAsync(cancellationToken)
                .ConfigureAwait(false);
            await OrganizationLock.TakeAsync(_db, organizationId, cancellationToken).ConfigureAwait(false);

            // Read again under the lock: another heartbeat may have added them meanwhile.
            IReadOnlyList<ProductPlan> missing = await MissingAsync(installationId, cancellationToken).ConfigureAwait(false);
            DateTimeOffset now = _time.GetUtcNow();
            int added = 0;
            foreach (ProductPlan plan in missing)
            {
                Entitlement? entitlement = await _db.Entitlements
                    .FirstOrDefaultAsync(
                        x => x.OrganizationId == organizationId
                            && x.SourceType == EntitlementSourceType.FreePlan
                            && x.SourceId == plan.Id,
                        cancellationToken)
                    .ConfigureAwait(false);
                if (entitlement is null)
                {
                    entitlement = new Entitlement
                    {
                        Id = Guid.NewGuid(),
                        OrganizationId = organizationId,
                        ProductId = plan.ProductId,
                        PlanId = plan.Id,
                        SourceType = EntitlementSourceType.FreePlan,
                        SourceId = plan.Id,
                        Status = EntitlementStatus.Active,
                        ValidFromUtc = now,
                        // Free covers any number of websites; each one has its own allowance.
                        InstallationLimit = int.MaxValue,
                        CreatedUtc = now,
                        UpdatedUtc = now,
                    };
                    _db.Entitlements.Add(entitlement);
                }
                else if (entitlement.Status != EntitlementStatus.Active)
                {
                    // An operator suspended or revoked it. A heartbeat must not undo that.
                    continue;
                }

                EntitlementAssignment assignment = new()
                {
                    Id = Guid.NewGuid(),
                    EntitlementId = entitlement.Id,
                    OrganizationId = organizationId,
                    InstallationId = installationId,
                    AssignedUtc = now,
                    CreatedUtc = now,
                };
                _db.EntitlementAssignments.Add(assignment);
                CommercialOutboxHelper.EnqueueAssignmentCreated(_db, assignment.Id, now);
                added++;
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return added;
        }).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<ProductPlan>> MissingAsync(Guid installationId, CancellationToken cancellationToken)
    {
        // Only a linked website: the placeholder organization of an unlinked one has no members.
        bool linked = await _db.Installations.AsNoTracking()
            .AnyAsync(
                x => x.Id == installationId
                    && x.Status == InstallationStatus.Active
                    && _db.OrganizationMemberships.Any(m => m.OrganizationId == x.OrganizationId),
                cancellationToken)
            .ConfigureAwait(false);
        if (!linked)
        {
            return [];
        }

        List<ProductPlan> plans = await (
            from plan in _db.ProductPlans.AsNoTracking()
            join product in _db.Products.AsNoTracking() on plan.ProductId equals product.Id
            join package in _db.InstallationPackages.AsNoTracking() on product.PackageId equals package.PackageId
            where package.InstallationId == installationId
                && package.ReportingStatus == InstallationPackageReportingStatus.Reported
                && product.Status == ProductCatalogStatus.Active
                && plan.Status == ProductPlanStatus.Active
                && plan.BillingType == BillingType.Free
            select plan)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (plans.Count == 0)
        {
            return [];
        }

        // A website keeps the free plan it has, so replacing a product's free plan never leaves it with two.
        List<Guid> productsWithFree = await (
            from assignment in _db.EntitlementAssignments.AsNoTracking()
            join entitlement in _db.Entitlements.AsNoTracking() on assignment.EntitlementId equals entitlement.Id
            where assignment.InstallationId == installationId
                && entitlement.SourceType == EntitlementSourceType.FreePlan
            select entitlement.ProductId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Ordered here because SQLite cannot order by a DateTimeOffset.
        return plans
            .Where(x => !productsWithFree.Contains(x.ProductId))
            .GroupBy(x => x.ProductId)
            .Select(g => g.OrderBy(x => x.CreatedUtc).ThenBy(x => x.Id).First())
            .ToList();
    }
}
