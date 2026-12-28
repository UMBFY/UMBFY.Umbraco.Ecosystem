using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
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
            select new { entitlement, product })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        rows = rows
            .OrderByDescending(x => x.entitlement.CreatedUtc)
            .ToList();

        Dictionary<Guid, int> assignedCounts = await _db.EntitlementAssignments.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .GroupBy(x => x.EntitlementId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, ProductPlan> plans = await _db.ProductPlans.AsNoTracking()
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);

        List<EntitlementAssignment> assignments = await _db.EntitlementAssignments.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Installation> installations = await _db.Installations.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);

        // A licence covers one package, so an installation legitimately holds several: a site with
        // Starter Kit, Media Order and Collaboration licensed has three. Keying by installation alone
        // threw "An item with the same key has already been added" as soon as a second one existed,
        // which a bundle purchase guarantees — one purchase issues a licence per included package
        // against the same site. Every product page calls this, so the whole catalogue broke at once.
        List<License> licenses = await _db.Licenses.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId && x.InstallationId != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // The licence belonging to an assignment is the one issued for its entitlement, so that pair
        // is the real key — and it is already the unique index on Licenses, so the grouping below can
        // never discard a row. Taking the newest only guards the ordering if that index is relaxed.
        Dictionary<(Guid Installation, Guid Entitlement), License> licensesByAssignment = licenses
            .Where(x => x.EntitlementId is not null)
            .GroupBy(x => (Installation: x.InstallationId!.Value, Entitlement: x.EntitlementId!.Value))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedUtc).First());

        // Licences issued before entitlements were stamped on them carry no EntitlementId. Falling
        // back to the product keeps their status visible without risking showing one package's licence
        // against another's assignment, which would be worse than showing none.
        Dictionary<(Guid Installation, Guid Product), License> licensesByProduct = licenses
            .Where(x => x.EntitlementId is null)
            .GroupBy(x => (Installation: x.InstallationId!.Value, Product: x.ProductId))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedUtc).First());

        Dictionary<Guid, Guid> productByEntitlement = rows
            .GroupBy(x => x.entitlement.Id)
            .ToDictionary(g => g.Key, g => g.First().entitlement.ProductId);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        Dictionary<Guid, List<PortalEntitlementAssignmentDto>> assignmentsByEntitlement = assignments
            .GroupBy(x => x.EntitlementId)
            .ToDictionary(
                g => g.Key,
                g => g.Select(a =>
                {
                    if (!licensesByAssignment.TryGetValue(
                            (a.InstallationId, a.EntitlementId),
                            out License? license)
                        && productByEntitlement.TryGetValue(a.EntitlementId, out Guid productId))
                    {
                        licensesByProduct.TryGetValue((a.InstallationId, productId), out license);
                    }

                    installations.TryGetValue(a.InstallationId, out Installation? installation);
                    return new PortalEntitlementAssignmentDto
                    {
                        Id = a.Id,
                        EntitlementId = a.EntitlementId,
                        InstallationId = a.InstallationId,
                        InstallationDisplayName = installation?.DisplayName,
                        LicenseId = license?.Id,
                        LicenseHumanStatus = license is null
                            ? null
                            : PortalLicenseHumanStatus.FromLicense(license.Status, license.ValidToUtc, now),
                        AssignedUtc = a.AssignedUtc,
                    };
                }).ToList());

        return rows
            .Select(x => Map(
                x.entitlement,
                x.product,
                x.entitlement.PlanId is Guid planId && plans.TryGetValue(planId, out ProductPlan? plan)
                    ? plan
                    : null,
                assignedCounts.GetValueOrDefault(x.entitlement.Id),
                assignmentsByEntitlement.GetValueOrDefault(x.entitlement.Id) ?? []))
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

        List<EntitlementAssignment> assignments = await _db.EntitlementAssignments.AsNoTracking()
            .Where(x => x.EntitlementId == entitlementId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Installation> installations = await _db.Installations.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);

        // Narrower form of the same defect. Scoped to one entitlement the unique index allows only one
        // licence per site, so assigned rows cannot collide — but `?? Guid.Empty` folded every
        // *unassigned* licence onto one key, and a unique index treats NULLs as distinct, so two of
        // those were permitted and threw. An unassigned licence can never match an assignment's
        // installation, so they are excluded rather than merged.
        Dictionary<Guid, License> licenses = (await _db.Licenses.AsNoTracking()
                .Where(x => x.EntitlementId == entitlementId && x.InstallationId != null)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .GroupBy(x => x.InstallationId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedUtc).First());

        DateTimeOffset now = DateTimeOffset.UtcNow;
        IReadOnlyList<PortalEntitlementAssignmentDto> mappedAssignments = assignments
            .Select(a =>
            {
                licenses.TryGetValue(a.InstallationId, out License? license);
                installations.TryGetValue(a.InstallationId, out Installation? installation);
                return new PortalEntitlementAssignmentDto
                {
                    Id = a.Id,
                    EntitlementId = a.EntitlementId,
                    InstallationId = a.InstallationId,
                    InstallationDisplayName = installation?.DisplayName,
                    LicenseId = license?.Id,
                    LicenseHumanStatus = license is null
                        ? null
                        : PortalLicenseHumanStatus.FromLicense(license.Status, license.ValidToUtc, now),
                    AssignedUtc = a.AssignedUtc,
                };
            })
            .ToList();

        return Map(row.entitlement, row.product, plan, assignments.Count, mappedAssignments);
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

        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        AssignedInstallationCommit commit = await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken)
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

            EntitlementAssignment? existing = await _db.EntitlementAssignments
                .FirstOrDefaultAsync(
                    x => x.EntitlementId == entitlementId && x.InstallationId == installationId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (existing is not null)
            {
                // Idempotent retry path: assignment already committed; do not create another.
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                return new AssignedInstallationCommit(
                    existing.Id,
                    installation.DisplayName,
                    existing.AssignedUtc);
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

            return new AssignedInstallationCommit(
                assignment.Id,
                installation.DisplayName,
                assignment.AssignedUtc);
        }).ConfigureAwait(false);

        // License issuance is intentionally outside the assignment execution-strategy delegate
        // so a post-commit transient failure cannot replay the Serializable assignment transaction.
        PortalCommerceLicenseDto license = await _licenseIssuance
            .EnsureLicenseForAssignmentAsync(commit.AssignmentId, cancellationToken)
            .ConfigureAwait(false);

        return new PortalEntitlementAssignmentDto
        {
            Id = commit.AssignmentId,
            EntitlementId = entitlementId,
            InstallationId = installationId,
            InstallationDisplayName = commit.InstallationDisplayName,
            LicenseId = license.Id,
            LicenseHumanStatus = license.HumanStatus,
            AssignedUtc = commit.AssignedUtc,
        };
    }

    private readonly record struct AssignedInstallationCommit(
        Guid AssignmentId,
        string? InstallationDisplayName,
        DateTimeOffset AssignedUtc);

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

        await RemoveAssignmentAsync(assignment, entitlementId, installationId, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task UnassignAsync(
        Guid userId,
        Guid organizationId,
        Guid entitlementId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        EntitlementAssignment assignment = await _db.EntitlementAssignments
            .FirstOrDefaultAsync(
                x => x.Id == assignmentId
                    && x.EntitlementId == entitlementId
                    && x.OrganizationId == organizationId,
                cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Assignment not found.");

        await RemoveAssignmentAsync(assignment, entitlementId, assignment.InstallationId, cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task RemoveAssignmentAsync(
        EntitlementAssignment assignment,
        Guid entitlementId,
        Guid installationId,
        CancellationToken cancellationToken)
    {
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
        int assignedCount,
        IReadOnlyList<PortalEntitlementAssignmentDto> assignments) => new()
    {
        Id = entitlement.Id,
        OrganizationId = entitlement.OrganizationId,
        ProductId = entitlement.ProductId,
        ProductName = product.Name,
        PlanId = entitlement.PlanId,
        PlanName = plan?.Name,
        OrgSubscriptionId = entitlement.SourceType is EntitlementSourceType.Subscription or EntitlementSourceType.Trial
            ? entitlement.SourceId
            : null,
        SourceType = entitlement.SourceType.ToString(),
        FeatureKey = plan?.EntitlementType ?? product.Code,
        Quantity = entitlement.InstallationLimit,
        AssignedQuantity = assignedCount,
        ValidFromUtc = entitlement.ValidFromUtc,
        ValidToUtc = entitlement.ValidUntilUtc,
        Status = entitlement.Status.ToString(),
        Assignments = assignments,
    };
}
