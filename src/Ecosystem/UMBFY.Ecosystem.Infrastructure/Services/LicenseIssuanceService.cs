using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class LicenseIssuanceService : ILicenseIssuanceService
{
    private readonly EcosystemDbContext _db;
    private readonly INotificationPublisher _notifications;

    public LicenseIssuanceService(EcosystemDbContext db, INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task<PortalCommerceLicenseDto> EnsureLicenseForAssignmentAsync(
        Guid entitlementAssignmentId,
        CancellationToken cancellationToken = default)
    {
        var row = await (
            from assignment in _db.EntitlementAssignments
            join entitlement in _db.Entitlements.AsNoTracking() on assignment.EntitlementId equals entitlement.Id
            join product in _db.Products on entitlement.ProductId equals product.Id
            where assignment.Id == entitlementAssignmentId
            select new { assignment, entitlement, product })
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Entitlement assignment not found.");

        DateTimeOffset now = DateTimeOffset.UtcNow;
        License? license = await _db.Licenses
            .FirstOrDefaultAsync(
                x => x.EntitlementId == row.entitlement.Id
                    && x.InstallationId == row.assignment.InstallationId,
                cancellationToken)
            .ConfigureAwait(false);

        LicenseStatus status = MapEntitlementStatus(row.entitlement);
        if (license is null)
        {
            license = new License
            {
                Id = Guid.NewGuid(),
                OrganizationId = row.entitlement.OrganizationId,
                ProductId = row.entitlement.ProductId,
                EntitlementId = row.entitlement.Id,
                InstallationId = row.assignment.InstallationId,
                PlanId = row.entitlement.PlanId,
                PackageId = row.product.PackageId,
                Status = status,
                ValidFromUtc = row.entitlement.ValidFromUtc ?? now,
                ValidToUtc = row.entitlement.ValidUntilUtc,
                GraceUntilUtc = status == LicenseStatus.Grace
                    ? now.AddDays(7)
                    : null,
                CreatedUtc = now,
                UpdatedUtc = now,
            };
            _db.Licenses.Add(license);
        }
        else
        {
            license.Status = status;
            license.PlanId = row.entitlement.PlanId;
            license.PackageId = row.product.PackageId;
            license.ValidFromUtc = row.entitlement.ValidFromUtc ?? license.ValidFromUtc;
            license.ValidToUtc = row.entitlement.ValidUntilUtc;
            license.UpdatedUtc = now;
        }

        bool created = license.CreatedUtc == now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (row.entitlement.SourceType == EntitlementSourceType.Purchase
            && await _db.Entitlements.AsNoTracking().AnyAsync(x => x.Id == row.entitlement.Id
                && x.Status == EntitlementStatus.Revoked, cancellationToken).ConfigureAwait(false))
        {
            license.Status = LicenseStatus.Revoked;
            license.GraceUntilUtc = null;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        try
        {
            if (created)
            {
                await _notifications.PublishAsync(
                    new NotificationPublishRequest(
                        NotificationEventTypes.LicenseIssued,
                        $"LicenseIssued:{license.Id:N}",
                        OrganizationId: license.OrganizationId,
                        InstallationId: license.InstallationId,
                        PackageId: license.PackageId,
                        RelatedEntityType: "License",
                        RelatedEntityId: license.Id.ToString("D")),
                    cancellationToken).ConfigureAwait(false);
            }

            if (license.Status is LicenseStatus.Active or LicenseStatus.Trial)
            {
                await _notifications.PublishAsync(
                    new NotificationPublishRequest(
                        NotificationEventTypes.LicenseActivated,
                        $"LicenseActivated:{license.Id:N}",
                        OrganizationId: license.OrganizationId,
                        InstallationId: license.InstallationId,
                        PackageId: license.PackageId,
                        RelatedEntityType: "License",
                        RelatedEntityId: license.Id.ToString("D")),
                    cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            // best effort
        }

        return Map(license, row.product, row.assignment.Id, now);
    }

    private static LicenseStatus MapEntitlementStatus(Entitlement entitlement)
    {
        if (entitlement.SourceType == EntitlementSourceType.Trial
            && entitlement.Status == EntitlementStatus.Active)
        {
            return LicenseStatus.Trial;
        }

        return entitlement.Status switch
        {
            EntitlementStatus.Active => LicenseStatus.Active,
            EntitlementStatus.Grace => LicenseStatus.Grace,
            EntitlementStatus.Suspended => LicenseStatus.Suspended,
            EntitlementStatus.Expired => LicenseStatus.Expired,
            EntitlementStatus.Revoked => LicenseStatus.Revoked,
            _ => LicenseStatus.Trial,
        };
    }

    private static PortalCommerceLicenseDto Map(
        License license,
        Product product,
        Guid assignmentId,
        DateTimeOffset now) => new()
    {
        Id = license.Id,
        OrganizationId = license.OrganizationId,
        ProductId = license.ProductId,
        ProductName = product.Name,
        ProductSku = product.Sku,
        PackageId = license.PackageId ?? product.PackageId,
        Status = license.Status.ToString(),
        HumanStatus = PortalLicenseHumanStatus.FromLicense(license.Status, license.ValidToUtc, now),
        ValidFromUtc = license.ValidFromUtc,
        ValidToUtc = license.ValidToUtc,
        EntitlementId = license.EntitlementId,
        EntitlementAssignmentId = assignmentId,
        InstallationId = license.InstallationId,
    };
}
