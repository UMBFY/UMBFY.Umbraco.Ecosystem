using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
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

        // A website on a bought plan also keeps its free licence; only the one that counts is sent, because the Hub
        // holds one licence per package.
        IReadOnlyList<InstallationLicenseRow> rows = InstallationPlanResolver.Effective(
            await InstallationPlanResolver.LoadAsync(_db, installationId, cancellationToken).ConfigureAwait(false),
            now);

        return rows
            .Select(x =>
            {
                return new InstallationLicenseDto
                {
                    LicenseId = x.License.Id,
                    PackageId = x.PackageId,
                    ProductName = x.Product.Name,
                    PlanName = x.Plan?.Name,
                    Status = x.License.Status.ToString(),
                    HumanStatus = PortalLicenseHumanStatus.FromLicense(
                        x.License.Status,
                        x.License.ValidToUtc,
                        now),
                    ValidFromUtc = x.License.ValidFromUtc,
                    ValidToUtc = x.License.ValidToUtc,
                    ManageSubscriptionUrl = string.IsNullOrEmpty(portalBase)
                        ? "/subscriptions"
                        : $"{portalBase}/subscriptions",
                    Capabilities = AdminCatalogManagementService.DeserializeCapabilities(x.Plan?.CapabilitiesJson),
                    SiteAllowance = x.SiteAllowance,
                    Limits = AllowanceRules.Parse(x.Plan?.AllowancesJson),
                };
            })
            .ToList();
    }
}
