using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class EntitlementService : IEntitlementService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly ILicenseIssuanceService _licenseIssuance;

    public EntitlementService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        ILicenseIssuanceService licenseIssuance)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _licenseIssuance = licenseIssuance ?? throw new ArgumentNullException(nameof(licenseIssuance));
    }

    public async Task<IReadOnlyList<PortalEntitlementDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalEntitlementDto>();
        }

        var rows = await (
            from entitlement in _db.Entitlements.AsNoTracking()
            join product in _db.Products.AsNoTracking() on entitlement.ProductId equals product.Id
            where entitlement.OrganizationId == organizationId
            orderby entitlement.CreatedUtc descending
            select new { entitlement, product })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, int> assignedCounts = await _db.EntitlementAssignments.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .GroupBy(x => x.EntitlementId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, ProductPlan> plans = await _db.ProductPlans.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);

        return rows
            .Select(x => Map(
                x.entitlement,
                x.product,
                x.entitlement.PlanId is Guid planId && plans.TryGetValue(planId, out ProductPlan? plan)
                    ? plan
                    : null,
                assignedCounts.GetValueOrDefault(x.entitlement.Id)))
            .ToList();
    }

    public async Task<PortalEntitlementDto?> GetAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        var row = await (
            from entitlement in _db.Entitlements.AsNoTracking()
            join product in _db.Products.AsNoTracking() on entitlement.ProductId equals product.Id
            where entitlement.Id == entitlementId && entitlement.OrganizationId == organizationId
            select new { entitlement, product })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        ProductPlan? plan = row.entitlement.PlanId is Guid planId
            ? await _db.ProductPlans.AsNoTracking().FirstOrDefaultAsync(x => x.Id == planId, cancellationToken)
                .ConfigureAwait(false)
            : null;
        int assigned = await _db.EntitlementAssignments.AsNoTracking()
            .CountAsync(x => x.EntitlementId == entitlementId, cancellationToken)
            .ConfigureAwait(false);

        return Map(row.entitlement, row.product, plan, assigned);
    }

    public async Task<PortalEntitlementAssignmentDto> AssignInstallationAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(cancellationToken)
            .ConfigureAwait(false);

        Entitlement entitlement = await _db.Entitlements
            .FirstOrDefaultAsync(
                x => x.Id == entitlementId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Entitlement not found.");

        if (entitlement.Status is not (EntitlementStatus.Active or EntitlementStatus.Grace))
        {
            throw new InvalidOperationException("Entitlement is not active.");
        }

        Installation installation = await _db.Installations
            .FirstOrDefaultAsync(
                x => x.Id == installationId && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Installation does not belong to this organization.");

        bool duplicate = await _db.EntitlementAssignments
            .AnyAsync(
                x => x.EntitlementId == entitlementId && x.InstallationId == installationId,
                cancellationToken)
            .ConfigureAwait(false);
        if (duplicate)
        {
            throw new InvalidOperationException("Installation is already assigned to this entitlement.");
        }

        int assignedCount = await _db.EntitlementAssignments
            .CountAsync(x => x.EntitlementId == entitlementId, cancellationToken)
            .ConfigureAwait(false);
        if (assignedCount >= entitlement.InstallationLimit)
        {
            throw new InvalidOperationException("Installation limit reached for this entitlement.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var assignment = new EntitlementAssignment
        {
            Id = Guid.NewGuid(),
            EntitlementId = entitlementId,
            OrganizationId = organizationId,
            InstallationId = installationId,
            AssignedUtc = now,
            CreatedUtc = now,
        };
        _db.EntitlementAssignments.Add(assignment);
        CommercialOutboxHelper.EnqueueAssignmentCreated(_db, assignment.Id, now);

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

        PortalCommerceLicenseDto license = await _licenseIssuance
            .EnsureLicenseForAssignmentAsync(assignment.Id, cancellationToken)
            .ConfigureAwait(false);

        return new PortalEntitlementAssignmentDto
        {
            Id = assignment.Id,
            EntitlementId = entitlementId,
            InstallationId = installationId,
            InstallationDisplayName = installation.DisplayName,
            LicenseId = license.Id,
            AssignedUtc = assignment.AssignedUtc,
        };
    }

    public async Task UnassignInstallationAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        EntitlementAssignment? assignment = await _db.EntitlementAssignments
            .FirstOrDefaultAsync(
                x => x.EntitlementId == entitlementId
                    && x.InstallationId == installationId
                    && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Assignment not found.");

        List<License> licenses = await _db.Licenses
            .Where(x => x.EntitlementId == entitlementId && x.InstallationId == installationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (License license in licenses)
        {
            license.Status = LicenseStatus.Revoked;
            license.UpdatedUtc = now;
        }

        _db.EntitlementAssignments.Remove(assignment);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static PortalEntitlementDto Map(
        Entitlement entitlement,
        Product product,
        ProductPlan? plan,
        int assignedCount) => new()
    {
        Id = entitlement.Id,
        OrganizationId = entitlement.OrganizationId,
        ProductId = entitlement.ProductId,
        ProductName = product.Name,
        OrgSubscriptionId = entitlement.SourceType == EntitlementSourceType.Subscription
            ? entitlement.SourceId
            : null,
        FeatureKey = plan?.EntitlementType ?? product.Code,
        Quantity = entitlement.InstallationLimit,
        AssignedQuantity = assignedCount,
        ValidFromUtc = entitlement.ValidFromUtc,
        ValidToUtc = entitlement.ValidUntilUtc,
        Status = entitlement.Status.ToString(),
    };
}
