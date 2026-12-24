using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class EntitlementAutoAssignmentService : IEntitlementAutoAssignmentService
{
    private readonly EcosystemDbContext _db;

    public EntitlementAutoAssignmentService(EcosystemDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<EntitlementAutoAssignmentResult> AutoAssignAsync(
        Guid entitlementId,
        CancellationToken cancellationToken = default)
    {
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            // Serializable for the same reason the customer-facing assignment uses it: the capacity
            // check and the rows it allows must not race another assignment running beside it.
            await using IDbContextTransaction transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
                .ConfigureAwait(false);

            Entitlement? entitlement = await _db.Entitlements
                .FirstOrDefaultAsync(x => x.Id == entitlementId, cancellationToken)
                .ConfigureAwait(false);

            if (entitlement is null
                || entitlement.Status is not (EntitlementStatus.Active or EntitlementStatus.Grace))
            {
                return default;
            }

            // Free licences go only to the websites that have the package, one by one (FreePlanService).
            if (entitlement.SourceType == EntitlementSourceType.FreePlan)
            {
                return new EntitlementAutoAssignmentResult(0, 0, 0);
            }

            // A bundle entitlement is a container: what licenses a site is the entitlement for each
            // plan it includes, every one of them for a real package. Assigning the bundle itself
            // would spend a place and issue a licence whose product no installed package matches.
            if (entitlement.PlanId is { } planId
                && await _db.PlanBundleItems.AnyAsync(x => x.BundlePlanId == planId, cancellationToken)
                    .ConfigureAwait(false))
            {
                return new EntitlementAutoAssignmentResult(0, 0, 0);
            }

            List<Guid> alreadyAssigned = await _db.EntitlementAssignments
                .Where(x => x.EntitlementId == entitlementId)
                .Select(x => x.InstallationId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            int remaining = entitlement.InstallationLimit - alreadyAssigned.Count;
            if (remaining <= 0)
            {
                return new EntitlementAutoAssignmentResult(0, 0, 0);
            }

            // A site already covered for this product by any entitlement is not a candidate, so a
            // second plan for the same product does not quietly consume its capacity on a site that
            // is licensed already. A free licence does not count: a website on the free plan is exactly
            // the one a bought plan is for.
            List<Guid> coveredForProduct = await _db.EntitlementAssignments
                .Where(x => x.OrganizationId == entitlement.OrganizationId)
                .Join(
                    _db.Entitlements.Where(e => e.ProductId == entitlement.ProductId
                        && e.SourceType != EntitlementSourceType.FreePlan
                        && (e.Status == EntitlementStatus.Active || e.Status == EntitlementStatus.Grace)),
                    assignment => assignment.EntitlementId,
                    other => other.Id,
                    (assignment, _) => assignment.InstallationId)
                .Distinct()
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            List<Installation> candidates = await _db.Installations
                .Where(x => x.OrganizationId == entitlement.OrganizationId
                    && x.Status == InstallationStatus.Active
                    && !coveredForProduct.Contains(x.Id))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);

            // Ordered after loading, not in SQL: SQLite cannot ORDER BY a DateTimeOffset and this
            // has to behave the same on both providers. Candidates are taken all or none, so the
            // order only makes the result deterministic.
            candidates = [.. candidates.OrderBy(x => x.CreatedUtc).ThenBy(x => x.Id)];

            if (candidates.Count == 0)
            {
                return new EntitlementAutoAssignmentResult(0, remaining, 0);
            }

            if (candidates.Count > remaining)
            {
                // More sites than seats. Any pick would be a guess, and an entitlement spent on the
                // wrong site costs the customer more than one they still have to assign themselves.
                return new EntitlementAutoAssignmentResult(0, remaining, candidates.Count);
            }

            DateTimeOffset now = DateTimeOffset.UtcNow;
            foreach (Installation installation in candidates)
            {
                var assignment = new EntitlementAssignment
                {
                    Id = Guid.NewGuid(),
                    EntitlementId = entitlement.Id,
                    OrganizationId = entitlement.OrganizationId,
                    InstallationId = installation.Id,
                    AssignedUtc = now,
                    CreatedUtc = now,
                };
                _db.EntitlementAssignments.Add(assignment);

                // The licence is issued by the existing AssignmentCreated handler, so an auto
                // assignment reaches a site by exactly the same path as one made by hand.
                CommercialOutboxHelper.EnqueueAssignmentCreated(_db, assignment.Id, now);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new EntitlementAutoAssignmentResult(
                candidates.Count,
                remaining - candidates.Count,
                0);
        }).ConfigureAwait(false);
    }
}
