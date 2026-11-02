using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class CommercialReconciliationService : ICommercialReconciliationService
{
    private readonly EcosystemDbContext _db;
    private readonly IBillingReconciliationService _billingReconciliation;

    public CommercialReconciliationService(
        EcosystemDbContext db,
        IBillingReconciliationService billingReconciliation)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _billingReconciliation = billingReconciliation ?? throw new ArgumentNullException(nameof(billingReconciliation));
    }

    public async Task ReconcileAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        await EnsureEntitlementsForActiveSubscriptionsAsync(now, cancellationToken).ConfigureAwait(false);
        await ExpireStaleEntitlementsAsync(now, cancellationToken).ConfigureAwait(false);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _billingReconciliation.ReconcileAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task EnsureEntitlementsForActiveSubscriptionsAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        List<OrgSubscription> activeSubscriptions = await _db.OrgSubscriptions
            .Where(x => x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Trialing)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (OrgSubscription subscription in activeSubscriptions)
        {
            bool hasEntitlement = await _db.Entitlements
                .AnyAsync(
                    x => x.SourceType == EntitlementSourceType.Subscription
                        && x.SourceId == subscription.Id,
                    cancellationToken)
                .ConfigureAwait(false);
            if (hasEntitlement)
            {
                continue;
            }

            ProductPlan? plan = await _db.ProductPlans.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == subscription.PlanId, cancellationToken)
                .ConfigureAwait(false);

            _db.Entitlements.Add(new Entitlement
            {
                Id = Guid.NewGuid(),
                OrganizationId = subscription.OrganizationId,
                ProductId = subscription.ProductId,
                PlanId = subscription.PlanId,
                SourceType = EntitlementSourceType.Subscription,
                SourceId = subscription.Id,
                Status = EntitlementStatus.Active,
                ValidFromUtc = subscription.CurrentPeriodStartUtc ?? now,
                ValidUntilUtc = subscription.CurrentPeriodEndUtc,
                InstallationLimit = plan?.InstallationLimit ?? 1,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        }
    }

    private async Task ExpireStaleEntitlementsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        List<Entitlement> expired = await _db.Entitlements
            .Where(x => x.Status == EntitlementStatus.Active
                && x.ValidUntilUtc != null
                && x.ValidUntilUtc < now)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (Entitlement entitlement in expired)
        {
            entitlement.Status = EntitlementStatus.Expired;
            entitlement.UpdatedUtc = now;

            List<License> licenses = await _db.Licenses
                .Where(x => x.EntitlementId == entitlement.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (License license in licenses)
            {
                license.Status = LicenseStatus.Expired;
                license.UpdatedUtc = now;
            }
        }
    }
}
