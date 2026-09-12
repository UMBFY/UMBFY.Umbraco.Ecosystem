using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PortalDashboardService : IPortalDashboardService
{
    private static readonly SupportSubmissionStatus[] OpenStatuses =
    [
        SupportSubmissionStatus.Received,
        SupportSubmissionStatus.Triaged,
        SupportSubmissionStatus.InProgress,
    ];

    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly IPackageUpdateEvaluator _updateEvaluator;
    private readonly IOnboardingStatusService _onboarding;

    public PortalDashboardService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        IPackageUpdateEvaluator updateEvaluator,
        IOnboardingStatusService onboarding)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _updateEvaluator = updateEvaluator ?? throw new ArgumentNullException(nameof(updateEvaluator));
        _onboarding = onboarding ?? throw new ArgumentNullException(nameof(onboarding));
    }

    public async Task<PortalDashboardDto?> GetDashboardAsync(
        Guid userId,
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            return null;
        }

        Organization? organization = await _db.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (organization is null)
        {
            return null;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        DateTimeOffset staleBefore = now.AddDays(-3);

        List<Installation> installations = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        installations = installations
            .OrderByDescending(x => x.LastSeenUtc)
            .ThenBy(x => x.CreatedUtc)
            .ToList();

        List<License> licenses = await _db.Licenses
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<SupportSubmission> recentSupport = await _db.SupportSubmissions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        recentSupport = recentSupport
            .OrderByDescending(x => x.CreatedUtc)
            .Take(10)
            .ToList();

        int openSupportCount = await _db.SupportSubmissions
            .AsNoTracking()
            .CountAsync(
                x => x.OrganizationId == organizationId && OpenStatuses.Contains(x.Status),
                cancellationToken)
            .ConfigureAwait(false);

        var attention = new List<PortalAttentionItemDto>();

        foreach (License license in licenses)
        {
            string human = PortalLicenseHumanStatus.FromLicense(license.Status, license.ValidToUtc, now);
            if (human == PortalLicenseHumanStatus.ExpiringSoon)
            {
                attention.Add(new PortalAttentionItemDto
                {
                    Kind = "LicenseExpiring",
                    Severity = "Warning",
                    Message = $"License ends within 30 days ({license.ValidToUtc:u}).",
                    RelatedId = license.Id,
                });
            }
            else if (human == PortalLicenseHumanStatus.Expired)
            {
                attention.Add(new PortalAttentionItemDto
                {
                    Kind = "LicenseExpired",
                    Severity = "Error",
                    Message = "License has expired.",
                    RelatedId = license.Id,
                });
            }
        }

        foreach (Installation installation in installations)
        {
            if (installation.LastSeenUtc is null || installation.LastSeenUtc < staleBefore)
            {
                attention.Add(new PortalAttentionItemDto
                {
                    Kind = "StaleCheckIn",
                    Severity = "Warning",
                    Message = installation.LastSeenUtc is null
                        ? "Installation has never checked in."
                        : $"Installation last seen more than 3 days ago ({installation.LastSeenUtc:u}).",
                    RelatedId = installation.Id,
                });
            }
        }

        if (openSupportCount > 0)
        {
            attention.Add(new PortalAttentionItemDto
            {
                Kind = "OpenSupport",
                Severity = "Info",
                Message = $"{openSupportCount} open support request(s) need attention.",
                RelatedId = null,
            });
        }

        List<OrgSubscription> subscriptions = await _db.OrgSubscriptions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int activeSubscriptionCount = subscriptions.Count(x =>
            x.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing);
        int trialsEndingSoon = subscriptions.Count(x =>
            x.Status == SubscriptionStatus.Trialing
            && x.TrialEndsUtc is { } ends
            && ends <= now.AddDays(7)
            && ends > now);
        int paymentAttention = subscriptions.Count(x =>
            x.Status is SubscriptionStatus.PastDue or SubscriptionStatus.Suspended);

        foreach (OrgSubscription subscription in subscriptions.Where(x => x.Status == SubscriptionStatus.PastDue))
        {
            attention.Add(new PortalAttentionItemDto
            {
                Kind = "PaymentAttention",
                Severity = "Warning",
                Message = "A subscription payment needs attention.",
                RelatedId = subscription.Id,
            });
        }

        foreach (OrgSubscription subscription in subscriptions.Where(x =>
                     x.Status == SubscriptionStatus.Trialing
                     && x.TrialEndsUtc is { } ends
                     && ends <= now.AddDays(7)
                     && ends > now))
        {
            attention.Add(new PortalAttentionItemDto
            {
                Kind = "TrialEnding",
                Severity = "Info",
                Message = $"Trial ends {subscription.TrialEndsUtc:u}.",
                RelatedId = subscription.Id,
            });
        }

        int packageUpdateCount = 0;
        int securityUpdateCount = 0;
        int unsupportedCount = 0;
        foreach (Installation installation in installations)
        {
            try
            {
                InstallationUpdatesDto updates = await _updateEvaluator
                    .EvaluateInstallationAsync(installation.Id, cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
                foreach (PackageUpdateEvaluationDto pkg in updates.Packages)
                {
                    if (pkg.SecurityUpdateAvailable || pkg.CriticalUpdateAvailable)
                    {
                        securityUpdateCount++;
                    }

                    if (pkg.Status is nameof(PackageUpdateStatus.UpdateAvailable)
                        or nameof(PackageUpdateStatus.PreviewAvailable)
                        or nameof(PackageUpdateStatus.Unsupported))
                    {
                        packageUpdateCount++;
                    }

                    if (pkg.Status == nameof(PackageUpdateStatus.Unsupported))
                    {
                        unsupportedCount++;
                    }
                }
            }
            catch
            {
                // Dashboard must not fail if an installation evaluation errors.
            }
        }

        if (securityUpdateCount > 0)
        {
            attention.Insert(0, new PortalAttentionItemDto
            {
                Kind = "SecurityUpdate",
                Severity = "Error",
                Message = $"{securityUpdateCount} security update{(securityUpdateCount == 1 ? "" : "s")} available.",
                RelatedId = null,
            });
        }

        if (unsupportedCount > 0)
        {
            attention.Insert(securityUpdateCount > 0 ? 1 : 0, new PortalAttentionItemDto
            {
                Kind = "UnsupportedPackage",
                Severity = "Warning",
                Message = $"{unsupportedCount} installed package version{(unsupportedCount == 1 ? " is" : "s are")} no longer supported.",
                RelatedId = null,
            });
        }

        if (packageUpdateCount > 0)
        {
            attention.Add(new PortalAttentionItemDto
            {
                Kind = "PackageUpdates",
                Severity = "Info",
                Message = $"{packageUpdateCount} package update{(packageUpdateCount == 1 ? "" : "s")} available.",
                RelatedId = null,
            });
        }

        string healthStatus = attention.Count == 0 ? "Healthy" : "NeedsAttention";

        int activePackageCount = installations
            .SelectMany(x => x.Packages)
            .Select(x => x.PackageId)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count();

        int activeLicenseCount = licenses.Count(l =>
        {
            string human = PortalLicenseHumanStatus.FromLicense(l.Status, l.ValidToUtc, now);
            return human is PortalLicenseHumanStatus.Active
                or PortalLicenseHumanStatus.Trial
                or PortalLicenseHumanStatus.Grace
                or PortalLicenseHumanStatus.ExpiringSoon;
        });

        string licenseHealth = "Healthy";
        if (licenses.Any(l =>
            {
                string human = PortalLicenseHumanStatus.FromLicense(l.Status, l.ValidToUtc, now);
                return human is PortalLicenseHumanStatus.Expired
                    or PortalLicenseHumanStatus.Suspended
                    or PortalLicenseHumanStatus.Revoked
                    or PortalLicenseHumanStatus.Invalid;
            }))
        {
            licenseHealth = "Unhealthy";
        }
        else if (licenses.Any(l =>
                     PortalLicenseHumanStatus.FromLicense(l.Status, l.ValidToUtc, now)
                     == PortalLicenseHumanStatus.ExpiringSoon)
                 || paymentAttention > 0)
        {
            licenseHealth = "ExpiringSoon";
        }
        else if (licenses.Count == 0)
        {
            licenseHealth = "None";
        }

        OnboardingStatusDto onboarding = await _onboarding
            .GetAsync(userId, organizationId, cancellationToken)
            .ConfigureAwait(false);

        return new PortalDashboardDto
        {
            OrganizationId = organization.Id,
            OrganizationName = organization.Name,
            HealthStatus = healthStatus,
            Metrics = new PortalDashboardMetricsDto
            {
                InstallationCount = installations.Count,
                ActiveInstallationCount = installations.Count(x => x.Status == InstallationStatus.Active),
                ActivePackageCount = activePackageCount,
                LicenseCount = licenses.Count,
                LicenseHealth = licenseHealth,
                OpenSupportCount = openSupportCount,
                ActiveSubscriptionCount = activeSubscriptionCount,
                ActiveLicenseCount = activeLicenseCount,
                TrialsEndingSoonCount = trialsEndingSoon,
                PaymentAttentionCount = paymentAttention,
            },
            AttentionItems = attention,
            Installations = installations.Select(PortalInstallationService.Map).ToList(),
            RecentSupport = recentSupport.Select(PortalSupportService.Map).ToList(),
            Onboarding = onboarding,
        };
    }
}
