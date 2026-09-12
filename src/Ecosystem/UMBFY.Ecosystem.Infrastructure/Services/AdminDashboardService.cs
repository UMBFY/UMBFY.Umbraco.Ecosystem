using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminDashboardService : IAdminDashboardService
{
    private static readonly SupportSubmissionStatus[] OpenStatuses =
    [
        SupportSubmissionStatus.Received,
        SupportSubmissionStatus.Triaged,
        SupportSubmissionStatus.InProgress,
    ];

    private readonly EcosystemDbContext _db;
    private readonly EcosystemAdminOptions _options;
    private readonly IPackageUpdateEvaluator _updateEvaluator;

    public AdminDashboardService(
        EcosystemDbContext db,
        IOptions<EcosystemAdminOptions> options,
        IPackageUpdateEvaluator updateEvaluator)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _updateEvaluator = updateEvaluator ?? throw new ArgumentNullException(nameof(updateEvaluator));
    }

    public async Task<AdminDashboardDto> GetAsync(CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var attention = new List<AdminAttentionItemDto>();

        int pastDueCount = await _db.OrgSubscriptions
            .AsNoTracking()
            .CountAsync(x => x.Status == SubscriptionStatus.PastDue, cancellationToken)
            .ConfigureAwait(false);
        if (pastDueCount > 0)
        {
            attention.Add(new AdminAttentionItemDto
            {
                Kind = "PastDueSubscriptions",
                Message = $"{pastDueCount} subscription(s) are past due.",
                Severity = nameof(OperationalSeverity.High),
                TargetType = "Subscription",
                Count = pastDueCount,
            });
        }

        List<Installation> installations = await _db.Installations
            .AsNoTracking()
            .Where(x => x.Status == InstallationStatus.Active)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int staleCount = 0;
        int offlineCount = 0;
        foreach (Installation installation in installations)
        {
            InstallationHealthState health = AdminInstallationHealth.Evaluate(
                installation.LastSeenUtc,
                now,
                _options.InstallationStaleMinutes,
                _options.InstallationOfflineMinutes);
            if (health == InstallationHealthState.Stale)
            {
                staleCount++;
            }
            else if (health is InstallationHealthState.Offline or InstallationHealthState.Unknown)
            {
                offlineCount++;
            }
        }

        if (staleCount > 0)
        {
            attention.Add(new AdminAttentionItemDto
            {
                Kind = "StaleInstallations",
                Message = $"{staleCount} installation(s) are stale.",
                Severity = nameof(OperationalSeverity.Warning),
                TargetType = "Installation",
                Count = staleCount,
            });
        }

        if (offlineCount > 0)
        {
            attention.Add(new AdminAttentionItemDto
            {
                Kind = "OfflineInstallations",
                Message = $"{offlineCount} installation(s) are offline or never checked in.",
                Severity = nameof(OperationalSeverity.High),
                TargetType = "Installation",
                Count = offlineCount,
            });
        }

        int openSupport = await _db.SupportSubmissions
            .AsNoTracking()
            .CountAsync(x => OpenStatuses.Contains(x.Status), cancellationToken)
            .ConfigureAwait(false);
        if (openSupport > 0)
        {
            attention.Add(new AdminAttentionItemDto
            {
                Kind = "OpenSupport",
                Message = $"{openSupport} open support request(s).",
                Severity = nameof(OperationalSeverity.Warning),
                TargetType = "Support",
                Count = openSupport,
            });
        }

        int endOfSupportCount = await CountEndOfSupportPackagesAsync(cancellationToken).ConfigureAwait(false);
        if (endOfSupportCount > 0)
        {
            attention.Add(new AdminAttentionItemDto
            {
                Kind = "EndOfSupportPackages",
                Message = $"{endOfSupportCount} installed package version(s) are end of support.",
                Severity = nameof(OperationalSeverity.Warning),
                TargetType = "Package",
                Count = endOfSupportCount,
            });
        }

        int securityUpdateCount = await CountSecurityUpdatesAsync(installations, cancellationToken)
            .ConfigureAwait(false);
        if (securityUpdateCount > 0)
        {
            attention.Insert(0, new AdminAttentionItemDto
            {
                Kind = "SecurityUpdate",
                Message = $"{securityUpdateCount} security update(s) available across installations.",
                Severity = nameof(OperationalSeverity.Critical),
                TargetType = "Package",
                Count = securityUpdateCount,
            });
        }

        int activeOrganizations = await _db.Organizations
            .AsNoTracking()
            .CountAsync(x => x.Status == OrganizationStatus.Active, cancellationToken)
            .ConfigureAwait(false);
        int activeInstallations = installations.Count(x =>
            AdminInstallationHealth.Evaluate(
                x.LastSeenUtc,
                now,
                _options.InstallationStaleMinutes,
                _options.InstallationOfflineMinutes) == InstallationHealthState.Healthy);
        int activeSubscriptions = await _db.OrgSubscriptions
            .AsNoTracking()
            .CountAsync(
                x => x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Trialing,
                cancellationToken)
            .ConfigureAwait(false);
        int activeLicenses = await _db.Licenses
            .AsNoTracking()
            .CountAsync(
                x => x.Status == LicenseStatus.Active || x.Status == LicenseStatus.Trial || x.Status == LicenseStatus.Grace,
                cancellationToken)
            .ConfigureAwait(false);
        int publishedPackages = await _db.PackageReleases
            .AsNoTracking()
            .CountAsync(x => x.Status == ReleasePublicationStatus.Published, cancellationToken)
            .ConfigureAwait(false);

        List<AdminAuditEvent> recent = await _db.AdminAuditEvents
            .AsNoTracking()
            .OrderByDescending(x => x.TimestampUtc)
            .Take(10)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // SQLite-safe ordering fallback if provider ignored OrderBy on DateTimeOffset.
        recent = recent.OrderByDescending(x => x.TimestampUtc).Take(10).ToList();

        return new AdminDashboardDto
        {
            NeedsAttention = attention,
            ActiveOrganizations = activeOrganizations,
            ActiveInstallations = activeInstallations,
            ActiveSubscriptions = activeSubscriptions,
            ActiveLicenses = activeLicenses,
            OpenSupportRequests = openSupport,
            PublishedPackages = publishedPackages,
            RecentEvents = recent.Select(AdminAuditService.Map).ToList(),
            GeneratedUtc = now,
        };
    }

    private async Task<int> CountEndOfSupportPackagesAsync(CancellationToken cancellationToken)
    {
        List<InstallationPackage> packages = await _db.InstallationPackages
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (packages.Count == 0)
        {
            return 0;
        }

        HashSet<(string PackageId, string Version)> keys = packages
            .Select(x => (x.PackageId, x.Version))
            .ToHashSet();
        List<PackageRelease> eos = await _db.PackageReleases
            .AsNoTracking()
            .Where(x => x.SupportStatus == PackageSupportStatus.EndOfSupport)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return eos.Count(x => keys.Contains((x.PackageId, x.Version)));
    }

    private async Task<int> CountSecurityUpdatesAsync(
        List<Installation> installations,
        CancellationToken cancellationToken)
    {
        int count = 0;
        foreach (Installation installation in installations.Take(40))
        {
            try
            {
                InstallationUpdatesDto updates = await _updateEvaluator
                    .EvaluateInstallationAsync(installation.Id, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                count += updates.Packages.Count(x => x.SecurityUpdateAvailable);
            }
            catch
            {
                // Dashboard must remain available if evaluation fails for an installation.
            }
        }

        return count;
    }
}
