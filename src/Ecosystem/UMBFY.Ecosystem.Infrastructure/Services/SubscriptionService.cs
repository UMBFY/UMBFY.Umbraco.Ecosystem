using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Payments;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class SubscriptionService : ISubscriptionService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly PaymentProviderFactory _paymentProviders;

    public SubscriptionService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        PaymentProviderFactory paymentProviders)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _paymentProviders = paymentProviders ?? throw new ArgumentNullException(nameof(paymentProviders));
    }

    public async Task<IReadOnlyList<PortalSubscriptionDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalSubscriptionDto>();
        }

        var rows = await (
            from sub in _db.OrgSubscriptions.AsNoTracking()
            join product in _db.Products.AsNoTracking() on sub.ProductId equals product.Id
            join plan in _db.ProductPlans.AsNoTracking() on sub.PlanId equals plan.Id
            where sub.OrganizationId == organizationId
            select new { sub, product, plan })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        rows = rows
            .OrderByDescending(x => x.sub.CreatedUtc)
            .ToList();

        Dictionary<Guid, int> assignedBySubscription = await LoadAssignedCountsAsync(
                organizationId,
                cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x => Map(
                x.sub,
                x.product,
                x.plan,
                assignedBySubscription.GetValueOrDefault(x.sub.Id))).ToList();
    }

    public async Task<PortalSubscriptionDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid subscriptionId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        var row = await (
            from sub in _db.OrgSubscriptions.AsNoTracking()
            join product in _db.Products.AsNoTracking() on sub.ProductId equals product.Id
            join plan in _db.ProductPlans.AsNoTracking() on sub.PlanId equals plan.Id
            where sub.Id == subscriptionId && sub.OrganizationId == organizationId
            select new { sub, product, plan })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return null;
        }

        Dictionary<Guid, int> assignedBySubscription = await LoadAssignedCountsAsync(
                organizationId,
                cancellationToken)
            .ConfigureAwait(false);

        return Map(row.sub, row.product, row.plan, assignedBySubscription.GetValueOrDefault(row.sub.Id));
    }

    public async Task<PortalSubscriptionDto> CancelAsync(
        Guid userId,
        Guid organizationId,
        Guid subscriptionId,
        bool cancelAtPeriodEnd = true,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        OrgSubscription subscription = await _db.OrgSubscriptions
            .FirstOrDefaultAsync(
                x => x.Id == subscriptionId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Subscription not found.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        subscription.CancelRequestedUtc = now;
        subscription.UpdatedUtc = now;

        if (!string.IsNullOrWhiteSpace(subscription.ProviderSubscriptionReference))
        {
            IPaymentProvider provider = _paymentProviders.Resolve();
            await provider.CancelSubscriptionAsync(
                new CancelProviderSubscriptionRequest
                {
                    ProviderSubscriptionReference = subscription.ProviderSubscriptionReference,
                    CancelAtPeriodEnd = cancelAtPeriodEnd,
                },
                cancellationToken).ConfigureAwait(false);
        }

        Entitlement? entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.SourceId == subscription.Id
                    && (x.SourceType == EntitlementSourceType.Subscription
                        || x.SourceType == EntitlementSourceType.Trial),
                cancellationToken)
            .ConfigureAwait(false);

        if (!cancelAtPeriodEnd)
        {
            subscription.Status = SubscriptionStatus.Canceled;
            subscription.CanceledUtc = now;
            subscription.EffectiveEndUtc = now;
            if (entitlement is not null)
            {
                entitlement.ValidUntilUtc = now;
                entitlement.Status = EntitlementStatus.Expired;
                entitlement.UpdatedUtc = now;
            }
        }
        else
        {
            subscription.EffectiveEndUtc = subscription.CurrentPeriodEndUtc ?? now;
            if (entitlement is not null)
            {
                entitlement.ValidUntilUtc = subscription.EffectiveEndUtc;
                entitlement.UpdatedUtc = now;
            }
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Product? product = await _db.Products.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscription.ProductId, cancellationToken)
            .ConfigureAwait(false);
        ProductPlan? plan = await _db.ProductPlans.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscription.PlanId, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, int> assignedBySubscription = await LoadAssignedCountsAsync(
                organizationId,
                cancellationToken)
            .ConfigureAwait(false);

        return Map(subscription, product, plan, assignedBySubscription.GetValueOrDefault(subscription.Id));
    }

    private async Task<Dictionary<Guid, int>> LoadAssignedCountsAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from entitlement in _db.Entitlements.AsNoTracking()
            join assignment in _db.EntitlementAssignments.AsNoTracking()
                on entitlement.Id equals assignment.EntitlementId
            where entitlement.OrganizationId == organizationId
                && (entitlement.SourceType == EntitlementSourceType.Subscription
                    || entitlement.SourceType == EntitlementSourceType.Trial)
            group assignment by entitlement.SourceId into g
            select new { SubscriptionId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.ToDictionary(x => x.SubscriptionId, x => x.Count);
    }

    private static PortalSubscriptionDto Map(
        OrgSubscription sub,
        Product? product,
        ProductPlan? plan,
        int assignedCount) => new()
    {
        Id = sub.Id,
        OrganizationId = sub.OrganizationId,
        ProductId = sub.ProductId,
        ProductName = product?.Name,
        PlanId = sub.PlanId,
        PlanName = plan?.Name,
        PriceId = sub.PriceId,
        Status = sub.Status.ToString(),
        CurrentPeriodStartUtc = sub.CurrentPeriodStartUtc,
        CurrentPeriodEndUtc = sub.CurrentPeriodEndUtc,
        CancelAtPeriodEnd = sub.CancelRequestedUtc is not null && sub.CanceledUtc is null,
        CancelRequestedUtc = sub.CancelRequestedUtc,
        EffectiveEndUtc = sub.EffectiveEndUtc,
        CanceledUtc = sub.CanceledUtc,
        TrialEndsUtc = sub.TrialEndsUtc,
        InstallationLimit = plan?.InstallationLimit ?? 0,
        AssignedInstallationCount = assignedCount,
        CreatedUtc = sub.CreatedUtc,
    };
}
