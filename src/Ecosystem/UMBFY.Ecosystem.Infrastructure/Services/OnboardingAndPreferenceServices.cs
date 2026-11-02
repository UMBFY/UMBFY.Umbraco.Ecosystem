using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class OnboardingStatusService : IOnboardingStatusService
{
    private readonly EcosystemDbContext _db;

    public OnboardingStatusService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<OnboardingStatusDto> GetAsync(
        Guid userId,
        Guid? organizationId,
        CancellationToken cancellationToken = default)
    {
        PortalUser? user = await _db.PortalUsers.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == userId, cancellationToken)
            .ConfigureAwait(false);

        bool emailVerified = user is not null
            && (user.EmailVerifiedUtc is not null || user.Status == PortalUserStatus.Active);

        Guid? orgId = organizationId;
        if (orgId is null)
        {
            List<OrganizationMembership> memberships = await _db.OrganizationMemberships.AsNoTracking()
                .Where(x => x.UserId == userId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            orgId = memberships
                .OrderBy(x => x.CreatedUtc)
                .Select(x => (Guid?)x.OrganizationId)
                .FirstOrDefault();
        }

        bool organizationExists = orgId is Guid oid
            && await _db.Organizations.AsNoTracking()
                .AnyAsync(x => x.Id == oid, cancellationToken)
                .ConfigureAwait(false);

        bool hasActiveEntitlement = false;
        bool hasRegisteredInstallation = false;
        bool hasAssignment = false;
        bool hasActiveLicense = false;

        if (orgId is Guid organization)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            List<Entitlement> entitlements = await _db.Entitlements.AsNoTracking()
                .Where(x => x.OrganizationId == organization)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            hasActiveEntitlement = entitlements.Any(x =>
                (x.Status == EntitlementStatus.Active || x.Status == EntitlementStatus.Grace)
                && (x.ValidUntilUtc is null || x.ValidUntilUtc > now));

            if (!hasActiveEntitlement)
            {
                hasActiveEntitlement = await _db.OrgSubscriptions.AsNoTracking()
                    .AnyAsync(
                        x => x.OrganizationId == organization
                            && (x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Trialing),
                        cancellationToken)
                    .ConfigureAwait(false);
            }

            hasRegisteredInstallation = await _db.Installations.AsNoTracking()
                .AnyAsync(x => x.OrganizationId == organization, cancellationToken)
                .ConfigureAwait(false);

            List<Guid> entitlementIds = entitlements.Select(x => x.Id).ToList();
            hasAssignment = entitlementIds.Count > 0
                && await _db.EntitlementAssignments.AsNoTracking()
                    .AnyAsync(x => entitlementIds.Contains(x.EntitlementId), cancellationToken)
                    .ConfigureAwait(false);

            List<License> licenses = await _db.Licenses.AsNoTracking()
                .Where(x => x.OrganizationId == organization)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            hasActiveLicense = licenses.Any(l =>
            {
                string human = PortalLicenseHumanStatus.FromLicense(l.Status, l.ValidToUtc, now);
                return human is PortalLicenseHumanStatus.Active
                    or PortalLicenseHumanStatus.Trial
                    or PortalLicenseHumanStatus.Grace
                    or PortalLicenseHumanStatus.ExpiringSoon;
            });
        }

        var steps = new List<OnboardingStepDto>
        {
            new()
            {
                Key = "EmailVerified",
                Title = "Verify email",
                Description = "Confirm the email address on your account.",
                Completed = emailVerified,
                Href = "/account",
            },
            new()
            {
                Key = "OrganizationExists",
                Title = "Organization ready",
                Description = "Your workspace organization is created.",
                Completed = organizationExists,
                Href = "/organization",
            },
            new()
            {
                Key = "HasActiveEntitlement",
                Title = "Start a plan or trial",
                Description = "Choose a product plan or start a trial.",
                Completed = hasActiveEntitlement,
                Href = "/products",
            },
            new()
            {
                Key = "HasRegisteredInstallation",
                Title = "Connect an installation",
                Description = "Register an Umbraco site with the UMBFY Hub.",
                Completed = hasRegisteredInstallation,
                Href = "/installations",
            },
            new()
            {
                Key = "HasAssignment",
                Title = "Assign entitlement",
                Description = "Assign a product entitlement to an installation.",
                Completed = hasAssignment,
                Href = "/licenses",
            },
            new()
            {
                Key = "HasActiveLicense",
                Title = "Activate a license",
                Description = "Confirm an active license is available.",
                Completed = hasActiveLicense,
                Href = "/licenses",
            },
        };

        int completed = steps.Count(x => x.Completed);
        return new OnboardingStatusDto
        {
            EmailVerified = emailVerified,
            OrganizationExists = organizationExists,
            HasActiveEntitlement = hasActiveEntitlement,
            HasRegisteredInstallation = hasRegisteredInstallation,
            HasAssignment = hasAssignment,
            HasActiveLicense = hasActiveLicense,
            CompletedCount = completed,
            TotalCount = steps.Count,
            IsComplete = completed == steps.Count,
            Steps = steps,
        };
    }
}

public sealed class NotificationPreferenceService : INotificationPreferenceService
{
    private readonly EcosystemDbContext _db;

    public NotificationPreferenceService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<NotificationPreferenceDto>> GetAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        List<NotificationPreference> stored = await _db.NotificationPreferences.AsNoTracking()
            .Where(x => x.UserId == userId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<NotificationCategory, NotificationPreference> map = stored
            .ToDictionary(x => x.Category);

        return Enum.GetValues<NotificationCategory>()
            .Select(category =>
            {
                bool mandatory = NotificationCatalog.IsMandatory(category);
                bool enabled = map.TryGetValue(category, out NotificationPreference? pref)
                    ? (mandatory || pref.EmailEnabled)
                    : NotificationCatalog.DefaultEmailEnabled(category);
                if (mandatory)
                {
                    enabled = true;
                }

                return new NotificationPreferenceDto
                {
                    Category = category.ToString(),
                    EmailEnabled = enabled,
                    Mandatory = mandatory,
                    UpdatedUtc = pref?.UpdatedUtc,
                };
            })
            .ToList();
    }

    public async Task<IReadOnlyList<NotificationPreferenceDto>> UpdateAsync(
        Guid userId,
        IReadOnlyList<NotificationPreferenceUpdateRequest> updates,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updates);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (NotificationPreferenceUpdateRequest update in updates)
        {
            if (!Enum.TryParse(update.Category, ignoreCase: true, out NotificationCategory category))
            {
                continue;
            }

            bool enabled = update.EmailEnabled;
            if (NotificationCatalog.IsMandatory(category))
            {
                enabled = true;
            }

            NotificationPreference? existing = await _db.NotificationPreferences
                .FirstOrDefaultAsync(x => x.UserId == userId && x.Category == category, cancellationToken)
                .ConfigureAwait(false);
            if (existing is null)
            {
                _db.NotificationPreferences.Add(new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    Category = category,
                    EmailEnabled = enabled,
                    UpdatedUtc = now,
                });
            }
            else
            {
                existing.EmailEnabled = enabled;
                existing.UpdatedUtc = now;
            }
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return await GetAsync(userId, cancellationToken).ConfigureAwait(false);
    }
}
