using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public interface IInstallationLicenseQueryService
{
    Task<IReadOnlyList<InstallationLicenseDto>> ListForInstallationAsync(
        Guid installationId,
        CancellationToken cancellationToken = default);
}

public sealed class InstallationLicenseQueryService : IInstallationLicenseQueryService
{
    private readonly EcosystemDbContext _db;
    private readonly EcosystemCommerceOptions _commerceOptions;

    public InstallationLicenseQueryService(
        EcosystemDbContext db,
        IOptions<EcosystemCommerceOptions> commerceOptions)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _commerceOptions = commerceOptions?.Value ?? throw new ArgumentNullException(nameof(commerceOptions));
    }

    public async Task<IReadOnlyList<InstallationLicenseDto>> ListForInstallationAsync(
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string portalBase = string.IsNullOrWhiteSpace(_commerceOptions.PublicPortalBaseUrl)
            ? string.Empty
            : _commerceOptions.PublicPortalBaseUrl.TrimEnd('/');

        var rows = await (
            from license in _db.Licenses.AsNoTracking()
            join product in _db.Products.AsNoTracking() on license.ProductId equals product.Id
            join plan in _db.ProductPlans.AsNoTracking() on license.PlanId equals plan.Id into planJoin
            from plan in planJoin.DefaultIfEmpty()
            where license.InstallationId == installationId
            select new { license, product, plan })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .Select(x =>
            {
                string packageId = x.license.PackageId ?? x.product.PackageId ?? x.product.Sku;
                return new InstallationLicenseDto
                {
                    LicenseId = x.license.Id,
                    PackageId = packageId,
                    ProductName = x.product.Name,
                    PlanName = x.plan?.Name,
                    Status = x.license.Status.ToString(),
                    HumanStatus = PortalLicenseHumanStatus.FromLicense(
                        x.license.Status,
                        x.license.ValidToUtc,
                        now),
                    ValidFromUtc = x.license.ValidFromUtc,
                    ValidToUtc = x.license.ValidToUtc,
                    ManageSubscriptionUrl = string.IsNullOrEmpty(portalBase)
                        ? "/subscriptions"
                        : $"{portalBase}/subscriptions",
                    Capabilities = AdminCatalogManagementService.DeserializeCapabilities(x.plan?.CapabilitiesJson),
                };
            })
            .ToList();
    }
}
