using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalLicenseService : IPortalLicenseService
{
    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;

    public PortalLicenseService(EcosystemDbContext db, IPortalAuthorizationService authz)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
    }

    public async Task<IReadOnlyList<PortalLicenseDto>> ListByOrgAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return Array.Empty<PortalLicenseDto>();
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var licenses = await (
            from license in _db.Licenses.AsNoTracking()
            join product in _db.Products.AsNoTracking() on license.ProductId equals product.Id into products
            from product in products.DefaultIfEmpty()
            where license.OrganizationId == organizationId
            orderby license.ValidToUtc descending, license.CreatedUtc descending
            select new { license, product })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return licenses.Select(x => Map(x.license, x.product, now)).ToList();
    }

    internal static PortalLicenseDto Map(License license, Product? product, DateTimeOffset utcNow) => new()
    {
        Id = license.Id,
        ProductId = license.ProductId,
        ProductName = product?.Name,
        ProductSku = product?.Sku,
        Status = license.Status.ToString(),
        HumanStatus = PortalLicenseHumanStatus.FromLicense(license.Status, license.ValidToUtc, utcNow),
        ValidFromUtc = license.ValidFromUtc,
        ValidToUtc = license.ValidToUtc,
    };
}
