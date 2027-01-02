using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>A licence with what it was issued from. No site allowance means any number of sites.</summary>
internal sealed record InstallationLicenseRow(License License, Product Product, ProductPlan? Plan, bool IsFree, int? SiteAllowance = null)
{
    public string PackageId => License.PackageId ?? Product.PackageId ?? Product.Sku;

    public bool IsUsable(DateTimeOffset now) =>
        License.Status is LicenseStatus.Active or LicenseStatus.Trial or LicenseStatus.Grace
        && (License.ValidToUtc is null || License.ValidToUtc > now || License.Status == LicenseStatus.Grace);
}

/// <summary>
/// Which licences count for a website. A website keeps its free licence when it buys a plan, so there can be two for
/// one package: the bought one wins while it can be used, and the free one takes over again when it ends.
/// </summary>
internal static class InstallationPlanResolver
{
    public static async Task<IReadOnlyList<InstallationLicenseRow>> LoadAsync(
        EcosystemDbContext db,
        Guid installationId,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from license in db.Licenses.AsNoTracking()
            join product in db.Products.AsNoTracking() on license.ProductId equals product.Id
            join plan in db.ProductPlans.AsNoTracking() on license.PlanId equals plan.Id into planJoin
            from plan in planJoin.DefaultIfEmpty()
            join entitlement in db.Entitlements.AsNoTracking() on license.EntitlementId equals entitlement.Id into entitlementJoin
            from entitlement in entitlementJoin.DefaultIfEmpty()
            where license.InstallationId == installationId
            select new
            {
                license,
                product,
                plan,
                isFree = entitlement != null && entitlement.SourceType == EntitlementSourceType.FreePlan,
                purchaseRevoked = entitlement != null && entitlement.SourceType == EntitlementSourceType.Purchase
                    && entitlement.Status == EntitlementStatus.Revoked,
                sites = entitlement == null ? (int?)null : entitlement.InstallationLimit,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.Select(x =>
        {
            // The revoked source is authoritative even if a delayed issuance wrote a stale licence.
            if (x.purchaseRevoked)
            {
                x.license.Status = LicenseStatus.Revoked;
                x.license.GraceUntilUtc = null;
            }

            return new InstallationLicenseRow(x.license, x.product, x.plan, x.isFree, x.isFree ? null : x.sites);
        }).ToList();
    }

    /// <summary>Drops the licence that does not count, for packages that have both a free and a bought one.</summary>
    public static IReadOnlyList<InstallationLicenseRow> Effective(IReadOnlyList<InstallationLicenseRow> rows, DateTimeOffset now) =>
        rows.GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .SelectMany(group =>
            {
                bool usableFree = group.Any(x => x.IsFree && x.IsUsable(now));
                bool usableBought = group.Any(x => !x.IsFree && x.IsUsable(now));
                return usableBought
                    ? group.Where(x => !x.IsFree)
                    : usableFree
                        ? group.Where(x => x.IsFree)
                        : group;
            })
            .ToList();
}
