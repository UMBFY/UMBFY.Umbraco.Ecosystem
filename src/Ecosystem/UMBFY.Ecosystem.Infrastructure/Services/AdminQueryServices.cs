using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Operations;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class AdminOrganizationQueryService : IAdminOrganizationQueryService
{
    private static readonly SupportSubmissionStatus[] OpenStatuses =
    [
        SupportSubmissionStatus.Received,
        SupportSubmissionStatus.Triaged,
        SupportSubmissionStatus.InProgress,
    ];

    private readonly EcosystemDbContext _db;
    private readonly EcosystemAdminOptions _options;
    private readonly IAdminInternalNoteService _notes;
    private readonly IOnboardingStatusService _onboarding;

    public AdminOrganizationQueryService(
        EcosystemDbContext db,
        IOptions<EcosystemAdminOptions> options,
        IAdminInternalNoteService notes,
        IOnboardingStatusService onboarding)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
        _onboarding = onboarding ?? throw new ArgumentNullException(nameof(onboarding));
    }

    public async Task<AdminPagedResultDto<AdminOrganizationSummaryDto>> SearchAsync(
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        IQueryable<Organization> q = _db.Organizations.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query))
        {
            string term = query.Trim().ToLowerInvariant();
            q = q.Where(x => x.Name.ToLower().Contains(term));
        }

        List<Organization> all = await q.ToListAsync(cancellationToken).ConfigureAwait(false);
        all = all.OrderBy(x => x.Name).ToList();
        int total = all.Count;
        List<Organization> page = all.Skip(skip).Take(take).ToList();
        List<AdminOrganizationSummaryDto> items = [];
        foreach (Organization org in page)
        {
            items.Add(await BuildSummaryAsync(org, cancellationToken).ConfigureAwait(false));
        }

        return new AdminPagedResultDto<AdminOrganizationSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminOrganizationDetailDto?> GetAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default)
    {
        Organization? org = await _db.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (org is null)
        {
            return null;
        }

        AdminOrganizationSummaryDto summary = await BuildSummaryAsync(org, cancellationToken)
            .ConfigureAwait(false);

        List<OrganizationMembership> memberships = await _db.OrganizationMemberships
            .AsNoTracking()
            .Include(x => x.User)
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AdminMemberDto> members = memberships
            .Where(x => x.User is not null)
            .Select(x => new AdminMemberDto
            {
                UserId = x.UserId,
                Email = x.User!.Email,
                DisplayName = x.User.DisplayName,
                Role = x.Role.ToString(),
                Status = x.User.Status.ToString(),
                EmailVerified = x.User.IsEmailVerified,
                LastLoginUtc = x.User.LastLoginUtc,
            })
            .OrderBy(x => x.Email)
            .ToList();

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<Installation> installations = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, string> orgNames = new() { [org.Id] = org.Name };
        List<License> orgLicenses = await _db.Licenses
            .AsNoTracking()
            .Where(l => l.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<AdminInstallationSummaryDto> installationDtos = installations
            .Select(x => AdminMapping.ToInstallationSummary(
                x,
                org.Name,
                now,
                _options,
                InstallationLicenseEvaluator.Evaluate(x, orgLicenses, now)))
            .ToList();

        List<OrgSubscription> subscriptions = await _db.OrgSubscriptions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<AdminSubscriptionSummaryDto> subscriptionDtos = await AdminMapping
            .MapSubscriptionsAsync(_db, subscriptions, orgNames, cancellationToken)
            .ConfigureAwait(false);

        List<License> licenses = await _db.Licenses
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<AdminLicenseSummaryDto> licenseDtos = await AdminMapping
            .MapLicensesAsync(_db, licenses, orgNames, cancellationToken)
            .ConfigureAwait(false);

        List<SupportSubmission> support = await _db.SupportSubmissions
            .AsNoTracking()
            .Where(x => x.OrganizationId == organizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        support = support.OrderByDescending(x => x.UpdatedUtc).Take(50).ToList();
        List<AdminSupportSummaryDto> supportDtos = await AdminMapping
            .MapSupportAsync(_db, support, orgNames, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AdminInternalNoteDto> notes = await _notes
            .ListAsync("Organization", organizationId.ToString("D"), cancellationToken)
            .ConfigureAwait(false);

        var warnings = new List<string>();
        if (org.Status != OrganizationStatus.Active)
        {
            warnings.Add($"Organization status is {org.Status}.");
        }

        if (subscriptionDtos.Any(x => x.Status == nameof(SubscriptionStatus.PastDue)))
        {
            warnings.Add("One or more subscriptions are past due.");
        }

        if (installationDtos.Any(x => x.Health is nameof(InstallationHealthState.Offline)
                or nameof(InstallationHealthState.Unknown)))
        {
            warnings.Add("One or more installations are offline or have never checked in.");
        }

        Guid? ownerUserId = members
            .Where(m => string.Equals(m.Role, nameof(OrganizationMembershipRole.Owner), StringComparison.OrdinalIgnoreCase)
                || string.Equals(m.Role, "Owner", StringComparison.OrdinalIgnoreCase))
            .Select(m => (Guid?)m.UserId)
            .FirstOrDefault()
            ?? members.Select(m => (Guid?)m.UserId).FirstOrDefault();

        OnboardingStatusDto? onboarding = null;
        if (ownerUserId is Guid uid)
        {
            onboarding = await _onboarding
                .GetAsync(uid, organizationId, cancellationToken)
                .ConfigureAwait(false);
        }

        return new AdminOrganizationDetailDto
        {
            Summary = summary,
            Members = members,
            Installations = installationDtos,
            Subscriptions = subscriptionDtos,
            Licenses = licenseDtos,
            Support = supportDtos,
            InternalNotes = notes,
            Warnings = warnings,
            Onboarding = onboarding,
        };
    }

    private async Task<AdminOrganizationSummaryDto> BuildSummaryAsync(
        Organization org,
        CancellationToken cancellationToken)
    {
        int memberCount = await _db.OrganizationMemberships
            .AsNoTracking()
            .CountAsync(x => x.OrganizationId == org.Id, cancellationToken)
            .ConfigureAwait(false);
        int installationCount = await _db.Installations
            .AsNoTracking()
            .CountAsync(x => x.OrganizationId == org.Id, cancellationToken)
            .ConfigureAwait(false);
        int openSupport = await _db.SupportSubmissions
            .AsNoTracking()
            .CountAsync(
                x => x.OrganizationId == org.Id && OpenStatuses.Contains(x.Status),
                cancellationToken)
            .ConfigureAwait(false);
        int activeSubs = await _db.OrgSubscriptions
            .AsNoTracking()
            .CountAsync(
                x => x.OrganizationId == org.Id
                    && (x.Status == SubscriptionStatus.Active || x.Status == SubscriptionStatus.Trialing),
                cancellationToken)
            .ConfigureAwait(false);
        int activeLicenses = await _db.Licenses
            .AsNoTracking()
            .CountAsync(
                x => x.OrganizationId == org.Id
                    && (x.Status == LicenseStatus.Active
                        || x.Status == LicenseStatus.Trial
                        || x.Status == LicenseStatus.Grace),
                cancellationToken)
            .ConfigureAwait(false);

        return new AdminOrganizationSummaryDto
        {
            Id = org.Id,
            Name = org.Name,
            Status = org.Status.ToString(),
            CreatedUtc = org.CreatedUtc,
            MemberCount = memberCount,
            InstallationCount = installationCount,
            OpenSupportCount = openSupport,
            ActiveSubscriptionCount = activeSubs,
            ActiveLicenseCount = activeLicenses,
        };
    }
}

public sealed class AdminInstallationQueryService : IAdminInstallationQueryService
{
    private readonly EcosystemDbContext _db;
    private readonly EcosystemAdminOptions _options;
    private readonly IPackageUpdateEvaluator _updateEvaluator;
    private readonly IAdminInternalNoteService _notes;

    public AdminInstallationQueryService(
        EcosystemDbContext db,
        IOptions<EcosystemAdminOptions> options,
        IPackageUpdateEvaluator updateEvaluator,
        IAdminInternalNoteService notes)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _updateEvaluator = updateEvaluator ?? throw new ArgumentNullException(nameof(updateEvaluator));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
    }

    public Task<AdminPagedResultDto<AdminInstallationSummaryDto>> ListAsync(
        string? health,
        string? environment,
        string? query,
        int skip,
        int take,
        CancellationToken cancellationToken = default) =>
        ListAsync(health, environment, query, license: null, packageId: null, skip, take, cancellationToken);

    public async Task<AdminPagedResultDto<AdminInstallationSummaryDto>> ListAsync(
        string? health,
        string? environment,
        string? query,
        string? license,
        string? packageId,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        List<Installation> rows = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .Include(x => x.Organization)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        IEnumerable<Installation> filtered = rows;
        if (!string.IsNullOrWhiteSpace(environment)
            && Enum.TryParse(environment, ignoreCase: true, out InstallationEnvironment env))
        {
            filtered = filtered.Where(x => x.Environment == env);
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            string term = query.Trim();
            filtered = filtered.Where(x =>
                (x.DisplayName is not null && x.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase))
                || (x.Domain is not null && x.Domain.Contains(term, StringComparison.OrdinalIgnoreCase))
                || (x.Organization?.Name is not null
                    && x.Organization.Name.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(packageId))
        {
            string wanted = packageId.Trim();
            filtered = filtered.Where(x => x.Packages.Any(p => string.Equals(p.PackageId, wanted, StringComparison.OrdinalIgnoreCase)));
        }

        List<Installation> candidates = filtered.ToList();
        HashSet<Guid> orgIds = candidates.Select(x => x.OrganizationId).ToHashSet();
        HashSet<Guid> installationIds = candidates.Select(x => x.Id).ToHashSet();
        List<License> licenses = await _db.Licenses
            .AsNoTracking()
            .Where(l => (l.InstallationId != null && installationIds.Contains(l.InstallationId.Value))
                || (l.InstallationId == null && orgIds.Contains(l.OrganizationId)))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        List<AdminInstallationSummaryDto> mapped = candidates
            .Select(x => AdminMapping.ToInstallationSummary(
                x,
                x.Organization?.Name,
                now,
                _options,
                InstallationLicenseEvaluator.Evaluate(x, licenses, now)))
            .ToList();

        if (!string.IsNullOrWhiteSpace(license))
        {
            string wantedLicense = license.Trim();
            mapped = string.Equals(wantedLicense, "Unlicensed", StringComparison.OrdinalIgnoreCase)
                ? mapped.Where(x => x.LicenseState is "None" or "Expired").ToList()
                : mapped.Where(x => string.Equals(x.LicenseState, wantedLicense, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (!string.IsNullOrWhiteSpace(health)
            && Enum.TryParse(health, ignoreCase: true, out InstallationHealthState healthFilter))
        {
            mapped = mapped.Where(x => x.Health == healthFilter.ToString()).ToList();
        }

        mapped = mapped
            .OrderByDescending(x => x.LastSeenUtc)
            .ThenBy(x => x.DisplayName)
            .ToList();
        int total = mapped.Count;
        return new AdminPagedResultDto<AdminInstallationSummaryDto>
        {
            Items = mapped.Skip(skip).Take(take).ToList(),
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminInstallationDetailDto?> GetAsync(
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        Installation? installation = await _db.Installations
            .AsNoTracking()
            .Include(x => x.Packages)
            .Include(x => x.Organization)
            .FirstOrDefaultAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);
        if (installation is null)
        {
            return null;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<License> coveringLicenses = await _db.Licenses
            .AsNoTracking()
            .Where(l => l.InstallationId == installation.Id
                || (l.InstallationId == null && l.OrganizationId == installation.OrganizationId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        AdminInstallationSummaryDto summary = AdminMapping.ToInstallationSummary(
            installation,
            installation.Organization?.Name,
            now,
            _options,
            InstallationLicenseEvaluator.Evaluate(installation, coveringLicenses, now));

        Dictionary<string, string> packageNames = await _db.CatalogPackages
            .AsNoTracking()
            .ToDictionaryAsync(x => x.PackageId, x => x.Name, cancellationToken)
            .ConfigureAwait(false);

        InstallationUpdatesDto? updates = null;
        try
        {
            updates = await _updateEvaluator
                .EvaluateInstallationAsync(installationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            updates = null;
        }

        Dictionary<string, PackageUpdateEvaluationDto> byPackage = updates?.Packages
            .ToDictionary(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            ?? new Dictionary<string, PackageUpdateEvaluationDto>(StringComparer.OrdinalIgnoreCase);

        List<AdminInstallationPackageDto> packages = installation.Packages
            .OrderBy(x => x.PackageId)
            .Select(p =>
            {
                byPackage.TryGetValue(p.PackageId, out PackageUpdateEvaluationDto? eval);
                packageNames.TryGetValue(p.PackageId, out string? name);
                return new AdminInstallationPackageDto
                {
                    PackageId = p.PackageId,
                    PackageName = name ?? eval?.PackageName,
                    InstalledVersion = p.Version,
                    LatestCompatibleVersion = eval?.LatestCompatibleVersion,
                    ReportingStatus = p.ReportingStatus.ToString(),
                    UpdateStatus = eval?.Status ?? nameof(PackageUpdateStatus.Unavailable),
                };
            })
            .ToList();

        List<License> licenses = await _db.Licenses
            .AsNoTracking()
            .Where(x => x.InstallationId == installationId || x.OrganizationId == installation.OrganizationId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        licenses = licenses
            .Where(x => x.InstallationId == installationId
                || (x.InstallationId is null && x.OrganizationId == installation.OrganizationId))
            .ToList();

        Dictionary<Guid, string> orgNames = installation.Organization is null
            ? []
            : new Dictionary<Guid, string> { [installation.OrganizationId] = installation.Organization.Name };
        List<AdminLicenseSummaryDto> licenseDtos = await AdminMapping
            .MapLicensesAsync(_db, licenses, orgNames, cancellationToken)
            .ConfigureAwait(false);

        List<AdminPackageUpdateEvaluationDto> updateDtos = (updates?.Packages ?? [])
            .Select(AdminMapping.ToAdminUpdate)
            .ToList();

        IReadOnlyList<AdminInternalNoteDto> notes = await _notes
            .ListAsync("Installation", installationId.ToString("D"), cancellationToken)
            .ConfigureAwait(false);

        return new AdminInstallationDetailDto
        {
            Summary = summary,
            Packages = packages,
            Licenses = licenseDtos,
            Updates = updateDtos,
            InternalNotes = notes,
        };
    }
}

public sealed class AdminCommerceQueryService : IAdminCommerceQueryService
{
    private readonly EcosystemDbContext _db;
    private readonly ICommercialReconciliationService _reconciliation;
    private readonly IAdminAuditService _audit;

    public AdminCommerceQueryService(
        EcosystemDbContext db,
        ICommercialReconciliationService reconciliation,
        IAdminAuditService audit)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _reconciliation = reconciliation ?? throw new ArgumentNullException(nameof(reconciliation));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public async Task<AdminPagedResultDto<AdminSubscriptionSummaryDto>> ListSubscriptionsAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        List<OrgSubscription> rows = await _db.OrgSubscriptions
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out SubscriptionStatus parsed))
        {
            rows = rows.Where(x => x.Status == parsed).ToList();
        }

        rows = rows.OrderByDescending(x => x.UpdatedUtc).ToList();
        int total = rows.Count;
        List<OrgSubscription> page = rows.Skip(skip).Take(take).ToList();
        Dictionary<Guid, string> orgNames = await AdminMapping
            .LoadOrgNamesAsync(_db, page.Select(x => x.OrganizationId), cancellationToken)
            .ConfigureAwait(false);
        List<AdminSubscriptionSummaryDto> items = await AdminMapping
            .MapSubscriptionsAsync(_db, page, orgNames, cancellationToken)
            .ConfigureAwait(false);

        return new AdminPagedResultDto<AdminSubscriptionSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminSubscriptionSummaryDto?> GetSubscriptionAsync(
        Guid subscriptionId,
        CancellationToken cancellationToken = default)
    {
        OrgSubscription? row = await _db.OrgSubscriptions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == subscriptionId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        Dictionary<Guid, string> orgNames = await AdminMapping
            .LoadOrgNamesAsync(_db, [row.OrganizationId], cancellationToken)
            .ConfigureAwait(false);
        List<AdminSubscriptionSummaryDto> mapped = await AdminMapping
            .MapSubscriptionsAsync(_db, [row], orgNames, cancellationToken)
            .ConfigureAwait(false);
        return mapped.FirstOrDefault();
    }

    public async Task RetryReconciliationAsync(
        Guid operatorId,
        string operatorEmail,
        Guid? subscriptionId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        await _reconciliation.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Commerce.Reconcile",
                "Subscription",
                subscriptionId?.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class AdminLicenseOpsService : IAdminLicenseOpsService
{
    private readonly EcosystemDbContext _db;
    private readonly ICommercialReconciliationService _reconciliation;
    private readonly IAdminAuditService _audit;

    public AdminLicenseOpsService(
        EcosystemDbContext db,
        ICommercialReconciliationService reconciliation,
        IAdminAuditService audit)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _reconciliation = reconciliation ?? throw new ArgumentNullException(nameof(reconciliation));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public async Task<AdminPagedResultDto<AdminLicenseSummaryDto>> ListAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        List<License> rows = await _db.Licenses.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out LicenseStatus parsed))
        {
            rows = rows.Where(x => x.Status == parsed).ToList();
        }

        rows = rows.OrderByDescending(x => x.UpdatedUtc).ToList();
        int total = rows.Count;
        List<License> page = rows.Skip(skip).Take(take).ToList();
        Dictionary<Guid, string> orgNames = await AdminMapping
            .LoadOrgNamesAsync(_db, page.Select(x => x.OrganizationId), cancellationToken)
            .ConfigureAwait(false);
        List<AdminLicenseSummaryDto> items = await AdminMapping
            .MapLicensesAsync(_db, page, orgNames, cancellationToken)
            .ConfigureAwait(false);

        return new AdminPagedResultDto<AdminLicenseSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminLicenseSummaryDto?> GetAsync(
        Guid licenseId,
        CancellationToken cancellationToken = default)
    {
        License? row = await _db.Licenses.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == licenseId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        Dictionary<Guid, string> orgNames = await AdminMapping
            .LoadOrgNamesAsync(_db, [row.OrganizationId], cancellationToken)
            .ConfigureAwait(false);
        List<AdminLicenseSummaryDto> mapped = await AdminMapping
            .MapLicensesAsync(_db, [row], orgNames, cancellationToken)
            .ConfigureAwait(false);
        return mapped.FirstOrDefault();
    }

    public Task RevokeAsync(
        Guid operatorId,
        string operatorEmail,
        Guid licenseId,
        string reason,
        CancellationToken cancellationToken = default) =>
        MutateStatusAsync(
            operatorId,
            operatorEmail,
            licenseId,
            LicenseStatus.Revoked,
            "Admin.License.Revoke",
            reason,
            cancellationToken);

    public Task SuspendAsync(
        Guid operatorId,
        string operatorEmail,
        Guid licenseId,
        string reason,
        CancellationToken cancellationToken = default) =>
        MutateStatusAsync(
            operatorId,
            operatorEmail,
            licenseId,
            LicenseStatus.Suspended,
            "Admin.License.Suspend",
            reason,
            cancellationToken);

    public async Task ResumeAsync(
        Guid operatorId,
        string operatorEmail,
        Guid licenseId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        License license = await _db.Licenses
            .FirstAsync(x => x.Id == licenseId, cancellationToken)
            .ConfigureAwait(false);

        if (license.Status is not (LicenseStatus.Suspended or LicenseStatus.Grace))
        {
            throw new InvalidOperationException(
                $"License {licenseId:D} cannot be resumed from status {license.Status}.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        license.Status = license.ValidToUtc is { } end && end < now
            ? LicenseStatus.Expired
            : LicenseStatus.Active;
        license.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.License.Resume",
                "License",
                licenseId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                detailJson: $"{{\"status\":\"{license.Status}\"}}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task ReconcileAsync(
        Guid operatorId,
        string operatorEmail,
        Guid licenseId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        await _reconciliation.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.License.Reconcile",
                "License",
                licenseId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task MutateStatusAsync(
        Guid operatorId,
        string operatorEmail,
        Guid licenseId,
        LicenseStatus status,
        string action,
        string reason,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        License license = await _db.Licenses
            .FirstAsync(x => x.Id == licenseId, cancellationToken)
            .ConfigureAwait(false);

        if (status == LicenseStatus.Suspended
            && license.Status is LicenseStatus.Revoked or LicenseStatus.Expired)
        {
            throw new InvalidOperationException(
                $"License {licenseId:D} cannot be suspended from status {license.Status}.");
        }

        if (status == LicenseStatus.Revoked && license.Status == LicenseStatus.Revoked)
        {
            return;
        }

        license.Status = status;
        license.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                action,
                "License",
                licenseId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                detailJson: $"{{\"status\":\"{status}\"}}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}

public sealed class AdminReleaseOpsService : IAdminReleaseOpsService
{
    private readonly EcosystemDbContext _db;
    private readonly IPackageReleasePublisher _publisher;
    private readonly IAdminAuditService _audit;

    public AdminReleaseOpsService(
        EcosystemDbContext db,
        IPackageReleasePublisher publisher,
        IAdminAuditService audit)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _publisher = publisher ?? throw new ArgumentNullException(nameof(publisher));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
    }

    public async Task<AdminPagedResultDto<AdminReleaseSummaryDto>> ListAsync(
        string? packageId,
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        IQueryable<PackageRelease> q = _db.PackageReleases.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(packageId))
        {
            string id = packageId.Trim();
            q = q.Where(x => x.PackageId == id);
        }

        List<PackageRelease> rows = await q.ToListAsync(cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out ReleasePublicationStatus parsed))
        {
            rows = rows.Where(x => x.Status == parsed).ToList();
        }

        rows = rows
            .OrderByDescending(x => x.ReleasedUtc ?? x.UpdatedUtc)
            .ThenBy(x => x.PackageId)
            .ToList();
        int total = rows.Count;
        List<AdminReleaseSummaryDto> items = rows.Skip(skip).Take(take).Select(AdminMapping.ToRelease).ToList();
        return new AdminPagedResultDto<AdminReleaseSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminReleaseSummaryDto> UpsertDraftOrPublishAsync(
        Guid operatorId,
        string operatorEmail,
        PublishPackageReleaseRequest request,
        CancellationToken cancellationToken = default)
    {
        PackageReleaseDto dto = await _publisher
            .UpsertDraftOrPublishAsync(request, cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Release.Upsert",
                "PackageRelease",
                dto.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                detailJson: $"{{\"packageId\":\"{dto.PackageId}\",\"version\":\"{dto.Version}\",\"status\":\"{dto.Status}\"}}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        return await LoadReleaseAsync(dto.Id, cancellationToken).ConfigureAwait(false);
    }

    public async Task PublishAsync(
        Guid operatorId,
        string operatorEmail,
        Guid releaseId,
        CancellationToken cancellationToken = default)
    {
        PackageReleaseDto dto = await _publisher.PublishAsync(releaseId, cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Release.Publish",
                "PackageRelease",
                dto.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task DeprecateAsync(
        Guid operatorId,
        string operatorEmail,
        Guid releaseId,
        string? reason,
        CancellationToken cancellationToken = default)
    {
        PackageReleaseDto dto = await _publisher.DeprecateAsync(releaseId, cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Release.Deprecate",
                "PackageRelease",
                dto.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task WithdrawAsync(
        Guid operatorId,
        string operatorEmail,
        Guid releaseId,
        string reason,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        PackageReleaseDto dto = await _publisher.WithdrawAsync(releaseId, cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Release.Withdraw",
                "PackageRelease",
                dto.Id.ToString("D"),
                AdminAuditOutcome.Succeeded,
                reason: reason,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<AdminReleaseSummaryDto> LoadReleaseAsync(Guid id, CancellationToken cancellationToken)
    {
        PackageRelease release = await _db.PackageReleases.AsNoTracking()
            .FirstAsync(x => x.Id == id, cancellationToken)
            .ConfigureAwait(false);
        return AdminMapping.ToRelease(release);
    }
}

public sealed class AdminSupportOpsService : IAdminSupportOpsService
{
    private readonly EcosystemDbContext _db;
    private readonly IAdminAuditService _audit;
    private readonly IAdminInternalNoteService _notes;
    private readonly INotificationPublisher _notifications;

    public AdminSupportOpsService(
        EcosystemDbContext db,
        IAdminAuditService audit,
        IAdminInternalNoteService notes,
        INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _notes = notes ?? throw new ArgumentNullException(nameof(notes));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<AdminOperatorSummaryDto>> ListOperatorsAsync(
        CancellationToken cancellationToken = default)
    {
        List<UmbfyOperator> operators = await _db.UmbfyOperators.AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Ordered by name after loading: this is a short list of colleagues, and SQLite cannot
        // order by every column type the way SQL Server can, so the two providers agree this way.
        return operators
            .OrderBy(x => x.DisplayName, StringComparer.OrdinalIgnoreCase)
            .Select(x => new AdminOperatorSummaryDto
            {
                Id = x.Id,
                DisplayName = x.DisplayName,
                Email = x.Email,
                Role = x.Role.ToString(),
                Status = x.Status.ToString(),
                // A disabled or locked account should not collect new work, but it still has to be
                // nameable: tickets already assigned to it must show who holds them.
                Assignable = x.Status == OperatorStatus.Active,
            })
            .ToList();
    }

    public async Task<AdminPagedResultDto<AdminSupportSummaryDto>> ListAsync(
        string? status,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        List<SupportSubmission> rows = await _db.SupportSubmissions
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(status)
            && Enum.TryParse(status, ignoreCase: true, out SupportSubmissionStatus parsed))
        {
            rows = rows.Where(x => x.Status == parsed).ToList();
        }

        rows = rows.OrderByDescending(x => x.UpdatedUtc).ToList();
        int total = rows.Count;
        List<SupportSubmission> page = rows.Skip(skip).Take(take).ToList();
        Dictionary<Guid, string> orgNames = await AdminMapping
            .LoadOrgNamesAsync(
                _db,
                page.Where(x => x.OrganizationId is not null).Select(x => x.OrganizationId!.Value),
                cancellationToken)
            .ConfigureAwait(false);
        List<AdminSupportSummaryDto> items = await AdminMapping
            .MapSupportAsync(_db, page, orgNames, cancellationToken)
            .ConfigureAwait(false);
        return new AdminPagedResultDto<AdminSupportSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<AdminSupportDetailDto?> GetAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        SupportSubmission? row = await _db.SupportSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == submissionId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            return null;
        }

        Dictionary<Guid, string> orgNames = row.OrganizationId is null
            ? []
            : await AdminMapping
                .LoadOrgNamesAsync(_db, [row.OrganizationId.Value], cancellationToken)
                .ConfigureAwait(false);
        AdminSupportSummaryDto summary = (await AdminMapping
            .MapSupportAsync(_db, [row], orgNames, cancellationToken)
            .ConfigureAwait(false))[0];
        IReadOnlyList<AdminInternalNoteDto> notes = await _notes
            .ListAsync("Support", submissionId.ToString("D"), cancellationToken)
            .ConfigureAwait(false);
        List<SupportPublicReply> replies = (await _db.SupportPublicReplies.AsNoTracking()
                .Where(x => x.SupportSubmissionId == submissionId)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .OrderBy(x => x.CreatedUtc)
            .ToList();

        return new AdminSupportDetailDto
        {
            Summary = summary,
            Description = row.Description,
            DiagnosticsIncluded = row.DiagnosticsIncluded,
            InternalNotes = notes,
            PublicReplies = replies.Select(r => new SupportPublicReplyDto
            {
                Id = r.Id,
                SupportSubmissionId = r.SupportSubmissionId,
                Body = r.Body,
                AuthorOperatorId = r.AuthorOperatorId,
                AuthorOperatorEmail = r.AuthorOperatorEmail,
                CreatedUtc = r.CreatedUtc,
            }).ToList(),
        };
    }

    public async Task SetStatusAsync(
        Guid operatorId,
        string operatorEmail,
        Guid submissionId,
        string status,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse(status, ignoreCase: true, out SupportSubmissionStatus parsed))
        {
            throw new ArgumentException($"Unknown support status '{status}'.", nameof(status));
        }

        SupportSubmission row = await _db.SupportSubmissions
            .FirstAsync(x => x.Id == submissionId, cancellationToken)
            .ConfigureAwait(false);
        row.Status = parsed;
        row.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            string eventType = parsed == SupportSubmissionStatus.Resolved
                ? NotificationEventTypes.SupportResolved
                : NotificationEventTypes.SupportStatusChanged;
            await _notifications.PublishAsync(
                    new NotificationPublishRequest(
                        eventType,
                        $"{eventType}:{submissionId:N}:{parsed}",
                        OrganizationId: row.OrganizationId,
                        InstallationId: row.InstallationId,
                        RelatedEntityType: "SupportSubmission",
                        RelatedEntityId: submissionId.ToString("D"),
                        PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                        {
                            SupportTitle = row.Title,
                            Status = parsed.ToString(),
                        })),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // best effort
        }

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Support.SetStatus",
                "Support",
                submissionId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                detailJson: $"{{\"status\":\"{parsed}\"}}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task AssignAsync(
        Guid operatorId,
        string operatorEmail,
        Guid submissionId,
        Guid assigneeOperatorId,
        CancellationToken cancellationToken = default)
    {
        bool assigneeExists = await _db.UmbfyOperators
            .AsNoTracking()
            .AnyAsync(x => x.Id == assigneeOperatorId, cancellationToken)
            .ConfigureAwait(false);
        if (!assigneeExists)
        {
            throw new InvalidOperationException($"Operator {assigneeOperatorId:D} was not found.");
        }

        SupportSubmission row = await _db.SupportSubmissions
            .FirstAsync(x => x.Id == submissionId, cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        row.AssignedOperatorId = assigneeOperatorId;
        row.AssignedUtc = now;
        row.UpdatedUtc = now;
        if (row.Status == SupportSubmissionStatus.Received)
        {
            row.Status = SupportSubmissionStatus.Triaged;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Support.Assign",
                "Support",
                submissionId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                detailJson: $"{{\"assigneeOperatorId\":\"{assigneeOperatorId:D}\"}}",
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<SupportPublicReplyDto> AddPublicReplyAsync(
        Guid operatorId,
        string operatorEmail,
        Guid submissionId,
        string body,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        SupportSubmission row = await _db.SupportSubmissions
            .FirstAsync(x => x.Id == submissionId, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var reply = new SupportPublicReply
        {
            Id = Guid.NewGuid(),
            SupportSubmissionId = submissionId,
            Body = body.Trim(),
            AuthorOperatorId = operatorId,
            AuthorOperatorEmail = operatorEmail,
            CreatedUtc = now,
        };
        _db.SupportPublicReplies.Add(reply);
        row.UpdatedUtc = now;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            await _notifications.PublishAsync(
                    new NotificationPublishRequest(
                        NotificationEventTypes.SupportReplyAdded,
                        $"SupportReply:{reply.Id:N}",
                        OrganizationId: row.OrganizationId,
                        InstallationId: row.InstallationId,
                        RelatedEntityType: "SupportSubmission",
                        RelatedEntityId: submissionId.ToString("D"),
                        PayloadJson: System.Text.Json.JsonSerializer.Serialize(new { SupportTitle = row.Title })),
                    cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            // best effort
        }

        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Support.PublicReply",
                "Support",
                submissionId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        return new SupportPublicReplyDto
        {
            Id = reply.Id,
            SupportSubmissionId = reply.SupportSubmissionId,
            Body = reply.Body,
            AuthorOperatorId = reply.AuthorOperatorId,
            AuthorOperatorEmail = reply.AuthorOperatorEmail,
            CreatedUtc = reply.CreatedUtc,
        };
    }
}

public sealed class AdminFeedbackQueryService : IAdminFeedbackQueryService
{
    private static readonly SupportSubmissionType[] FeedbackTypes =
    [
        SupportSubmissionType.FeatureRequest,
        SupportSubmissionType.GeneralFeedback,
        SupportSubmissionType.DocumentationIssue,
    ];

    private readonly EcosystemDbContext _db;

    public AdminFeedbackQueryService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<AdminPagedResultDto<AdminFeedbackSummaryDto>> ListAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        (skip, take) = AdminPaging.Normalize(skip, take);
        List<SupportSubmission> rows = await _db.SupportSubmissions
            .AsNoTracking()
            .Where(x => FeedbackTypes.Contains(x.Type))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        rows = rows.OrderByDescending(x => x.CreatedUtc).ToList();
        int total = rows.Count;
        List<AdminFeedbackSummaryDto> items = rows.Skip(skip).Take(take)
            .Select(x => new AdminFeedbackSummaryDto
            {
                Id = x.Id,
                Type = x.Type.ToString(),
                Title = x.Title,
                Status = x.Status.ToString(),
                PackageId = x.PackageId,
                OrganizationId = x.OrganizationId,
                CreatedUtc = x.CreatedUtc,
            })
            .ToList();
        return new AdminPagedResultDto<AdminFeedbackSummaryDto>
        {
            Items = items,
            Total = total,
            Skip = skip,
            Take = take,
        };
    }

    public async Task<IReadOnlyList<AdminRatingSummaryDto>> RatingsAsync(
        CancellationToken cancellationToken = default)
    {
        List<Rating> ratings = await _db.Ratings.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return ratings
            .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .OrderBy(x => x.Key)
            .Select(g => new AdminRatingSummaryDto
            {
                PackageId = g.Key,
                AverageScore = Math.Round(g.Average(x => x.Score), 2),
                ResponseCount = g.Count(),
            })
            .ToList();
    }
}

public sealed class AdminCatalogQueryService : IAdminCatalogQueryService
{
    private readonly EcosystemDbContext _db;

    public AdminCatalogQueryService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<AdminProductSummaryDto>> ListProductsAsync(
        CancellationToken cancellationToken = default)
    {
        List<Product> products = await _db.Products.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        List<ProductPlan> plans = await _db.ProductPlans.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, int> planCounts = plans
            .GroupBy(x => x.ProductId)
            .ToDictionary(g => g.Key, g => g.Count());

        return products
            .OrderBy(x => x.Name)
            .Select(p => new AdminProductSummaryDto
            {
                Id = p.Id,
                Name = p.Name,
                Sku = p.Sku,
                PackageId = p.PackageId,
                Status = p.Status.ToString(),
                PlanCount = planCounts.GetValueOrDefault(p.Id),
            })
            .ToList();
    }
}

public sealed class AdminOperationsService : IAdminOperationsService
{
    private readonly EcosystemDbContext _db;
    private readonly ICommercialOutboxProcessor _outbox;
    private readonly ICommercialReconciliationService _reconciliation;
    private readonly IAdminAuditService _audit;
    private readonly IDatabaseBackupService _backups;
    private readonly EcosystemDatabaseOptions _databaseOptions;
    private readonly IOperationalAlertSink _alerts;
    private readonly StartupValidationState _startup;

    public AdminOperationsService(
        EcosystemDbContext db,
        ICommercialOutboxProcessor outbox,
        ICommercialReconciliationService reconciliation,
        IAdminAuditService audit,
        IDatabaseBackupService backups,
        Microsoft.Extensions.Options.IOptions<EcosystemDatabaseOptions> databaseOptions,
        IOperationalAlertSink alerts,
        StartupValidationState startup)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _outbox = outbox ?? throw new ArgumentNullException(nameof(outbox));
        _reconciliation = reconciliation ?? throw new ArgumentNullException(nameof(reconciliation));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _backups = backups ?? throw new ArgumentNullException(nameof(backups));
        _databaseOptions = databaseOptions?.Value ?? throw new ArgumentNullException(nameof(databaseOptions));
        _alerts = alerts ?? throw new ArgumentNullException(nameof(alerts));
        _startup = startup ?? throw new ArgumentNullException(nameof(startup));
    }

    public async Task<IReadOnlyList<AdminOperationJobDto>> ListJobsAsync(
        CancellationToken cancellationToken = default)
    {
        List<CommercialOutboxMessage> messages = await _db.CommercialOutboxMessages
            .AsNoTracking()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        int pending = messages.Count(x => x.Status == CommercialOutboxStatus.Pending);
        int failed = messages.Count(x =>
            x.Status is CommercialOutboxStatus.Failed or CommercialOutboxStatus.DeadLetter);
        int dead = messages.Count(x => x.Status == CommercialOutboxStatus.DeadLetter);
        DateTimeOffset? lastOutbox = messages
            .Select(x => x.ProcessedUtc ?? x.LastAttemptUtc ?? x.CreatedUtc)
            .DefaultIfEmpty()
            .Max();
        string? lastError = messages
            .Where(x => x.Status is CommercialOutboxStatus.Failed or CommercialOutboxStatus.DeadLetter)
            .OrderByDescending(x => x.LastAttemptUtc ?? x.CreatedUtc)
            .Select(x => x.ErrorCategory == OperationalErrorCategory.None
                ? x.LastError
                : x.ErrorCategory.ToString())
            .FirstOrDefault();

        return
        [
            new AdminOperationJobDto
            {
                JobType = "CommercialOutbox",
                Status = dead > 0 ? "DeadLetter" : failed > 0 ? "Failed" : pending > 0 ? "Pending" : "Idle",
                LastRunUtc = lastOutbox == default(DateTimeOffset) ? null : lastOutbox,
                PendingCount = pending,
                FailedCount = failed,
                DeadLetterCount = dead,
                LastErrorCategory = lastError,
                CanRetry = pending > 0 || failed > 0,
            },
            new AdminOperationJobDto
            {
                JobType = "CommercialReconciliation",
                Status = "Idle",
                LastRunUtc = null,
                PendingCount = 0,
                FailedCount = 0,
                DeadLetterCount = 0,
                LastErrorCategory = null,
                CanRetry = true,
            },
        ];
    }

    public async Task<AdminDatabaseStatusDto> GetDatabaseStatusAsync(
        CancellationToken cancellationToken = default)
    {
        DatabaseBackupCapabilityDto capability =
            await _backups.GetCapabilityAsync(cancellationToken).ConfigureAwait(false);
        DatabaseBackupStatusDto status =
            await _backups.GetStatusAsync(cancellationToken).ConfigureAwait(false);

        bool canConnect = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);

        return new AdminDatabaseStatusDto
        {
            Provider = _databaseOptions.Provider.ToString(),
            Status = canConnect ? "Healthy" : "Unavailable",
            BackupMode = capability.BackupMode,
            SupportsAppInitiatedBackup = capability.SupportsAppInitiatedBackup,
            SupportsManagedPointInTimeRestore = capability.SupportsManagedPointInTimeRestore,
            Notes = capability.Notes ?? status.Notes,
            LastSuccessfulBackupUtc = status.LastSuccessfulBackupUtc,
            LastFailedBackupUtc = status.LastFailedBackupUtc,
            LastBackupFileName = status.LastBackupFileName,
            LastBackupVerificationUtc = status.LastVerificationUtc,
            LastBackupVerificationSucceeded = status.LastVerificationSucceeded,
        };
    }

    public async Task<AdminOperationalStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        bool dbOk = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
        List<CommercialOutboxMessage> open = await _db.CommercialOutboxMessages
            .AsNoTracking()
            .Where(x => x.Status != CommercialOutboxStatus.Completed)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        int pending = open.Count(x => x.Status == CommercialOutboxStatus.Pending);
        int dead = open.Count(x => x.Status == CommercialOutboxStatus.DeadLetter);
        DateTimeOffset? oldest = open
            .Where(x => x.Status == CommercialOutboxStatus.Pending)
            .Select(x => (DateTimeOffset?)x.CreatedUtc)
            .DefaultIfEmpty()
            .Min();
        DatabaseBackupCapabilityDto capability =
            await _backups.GetCapabilityAsync(cancellationToken).ConfigureAwait(false);
        DatabaseBackupStatusDto backup = await _backups.GetStatusAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<OperationalAlertStateDto> alerts = await _alerts.ListActiveAsync(cancellationToken)
            .ConfigureAwait(false);

        string outboxStatus = dead > 0 ? "degraded" : pending > 0 ? "busy" : "healthy";
        string backupStatus = capability.SupportsManagedPointInTimeRestore
            ? "managed"
            : backup.LastFailedBackupUtc > backup.LastSuccessfulBackupUtc
                ? "failed"
                : backup.LastSuccessfulBackupUtc is null ? "unknown" : "healthy";

        return new AdminOperationalStatusDto
        {
            ApiStatus = _startup.IsValid ? "healthy" : "unhealthy",
            DatabaseStatus = dbOk ? "healthy" : "unavailable",
            DatabaseProvider = _databaseOptions.Provider.ToString(),
            OutboxStatus = outboxStatus,
            OutboxPending = pending,
            OutboxDeadLetter = dead,
            OutboxOldestPendingSeconds = oldest is null
                ? 0
                : Math.Max(0, (DateTimeOffset.UtcNow - oldest.Value).TotalSeconds),
            BackupStatus = backupStatus,
            BackupMode = capability.BackupMode,
            LastSuccessfulBackupUtc = backup.LastSuccessfulBackupUtc,
            LastRestoreVerificationUtc = backup.LastVerificationUtc,
            LastRestoreVerificationSucceeded = backup.LastVerificationSucceeded,
            ActiveAlerts = alerts.Select(a => new AdminOperationalAlertDto
            {
                DedupeKey = a.DedupeKey,
                Title = a.Title,
                Severity = a.Severity,
                Category = a.Category,
                Count = a.Count,
                LastSeenUtc = a.LastSeenUtc,
            }).ToList(),
        };
    }

    public async Task<IReadOnlyList<AdminOutboxMessageDto>> ListOutboxAsync(
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        take = Math.Clamp(take, 1, 200);
        List<CommercialOutboxMessage> messages = await _db.CommercialOutboxMessages
            .AsNoTracking()
            .Where(x => x.Status != CommercialOutboxStatus.Completed)
            .OrderByDescending(x => x.CreatedUtc)
            .Take(take)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return messages.Select(x => new AdminOutboxMessageDto
        {
            Id = x.Id,
            Type = x.Type,
            Status = x.Status.ToString(),
            Attempts = x.Attempts,
            CreatedUtc = x.CreatedUtc,
            LastAttemptUtc = x.LastAttemptUtc,
            ErrorCategory = x.ErrorCategory == OperationalErrorCategory.None
                ? null
                : x.ErrorCategory.ToString(),
            CorrelationId = x.CorrelationId,
            TargetReference = x.AggregateId == Guid.Empty ? null : x.AggregateId.ToString("D"),
            CanRetry = x.Status is CommercialOutboxStatus.Failed or CommercialOutboxStatus.DeadLetter
                or CommercialOutboxStatus.Pending,
            CanAcknowledge = x.Status == CommercialOutboxStatus.DeadLetter,
        }).ToList();
    }

    public async Task AcknowledgeOutboxAsync(
        Guid messageId,
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        CommercialOutboxMessage? message = await _db.CommercialOutboxMessages
            .FirstOrDefaultAsync(x => x.Id == messageId, cancellationToken)
            .ConfigureAwait(false);
        if (message is null || message.Status != CommercialOutboxStatus.DeadLetter)
        {
            return;
        }

        message.Status = CommercialOutboxStatus.Failed;
        message.LastError = "Acknowledged by operator.";
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Ops.AcknowledgeOutbox",
                "CommercialOutbox",
                messageId.ToString("D"),
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RetryOutboxAsync(
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        List<CommercialOutboxMessage> failed = await _db.CommercialOutboxMessages
            .Where(x => x.Status == CommercialOutboxStatus.Failed
                || x.Status == CommercialOutboxStatus.DeadLetter)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        foreach (CommercialOutboxMessage message in failed)
        {
            message.Status = CommercialOutboxStatus.Pending;
            message.AvailableUtc = now;
            message.LastError = null;
            message.ErrorCategory = OperationalErrorCategory.None;
        }

        if (failed.Count > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        await _outbox.ProcessPendingAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Ops.RetryOutbox",
                "CommercialOutbox",
                null,
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task RetryReconciliationAsync(
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        await _reconciliation.ReconcileAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Ops.RetryReconciliation",
                "Reconciliation",
                null,
                AdminAuditOutcome.Succeeded,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<AdminBackupStatusDto> GetBackupStatusAsync(CancellationToken cancellationToken = default)
    {
        DatabaseBackupCapabilityDto capability =
            await _backups.GetCapabilityAsync(cancellationToken).ConfigureAwait(false);
        DatabaseBackupStatusDto status = await _backups.GetStatusAsync(cancellationToken).ConfigureAwait(false);
        return new AdminBackupStatusDto
        {
            Provider = capability.Provider,
            BackupMode = capability.BackupMode,
            Status = status.Status,
            SupportsAppInitiatedBackup = capability.SupportsAppInitiatedBackup,
            SupportsManagedPointInTimeRestore = capability.SupportsManagedPointInTimeRestore,
            LastSuccessfulBackupUtc = status.LastSuccessfulBackupUtc,
            LastFailedBackupUtc = status.LastFailedBackupUtc,
            LastBackupFileName = status.LastBackupFileName,
            LastRestoreVerificationUtc = status.LastVerificationUtc,
            LastRestoreVerificationSucceeded = status.LastVerificationSucceeded,
            RetentionDays = _databaseOptions.Provider == EcosystemDatabaseProvider.Sqlite
                ? Math.Max(1, _databaseOptions.SqliteBackupRetentionDays)
                : 0,
            ProviderHint = capability.SupportsManagedPointInTimeRestore
                ? "managed-sql"
                : "sqlite-file-copy",
            Notes = capability.Notes ?? status.Notes,
        };
    }

    public async Task TriggerBackupAsync(
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        DatabaseBackupResultDto result = await _backups.CreateBackupAsync(cancellationToken).ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Ops.Backup",
                "DatabaseBackup",
                result.BackupFileName,
                result.Succeeded ? AdminAuditOutcome.Succeeded : AdminAuditOutcome.Failed,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(result.ErrorMessage ?? "Backup failed.");
        }
    }

    public async Task VerifyBackupAsync(
        Guid operatorId,
        string operatorEmail,
        CancellationToken cancellationToken = default)
    {
        DatabaseBackupVerificationDto result = await _backups
            .VerifyConfigurationAsync(cancellationToken)
            .ConfigureAwait(false);
        await _audit.WriteAsync(
                operatorId,
                operatorEmail,
                "Admin.Ops.VerifyBackup",
                "DatabaseBackup",
                null,
                result.Succeeded ? AdminAuditOutcome.Succeeded : AdminAuditOutcome.Failed,
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(result.ErrorMessage ?? "Backup configuration verification failed.");
        }
    }
}

public sealed class AdminInternalNoteService : IAdminInternalNoteService
{
    private const int BodyMaxLength = 4000;
    private readonly EcosystemDbContext _db;

    public AdminInternalNoteService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<AdminInternalNoteDto>> ListAsync(
        string targetType,
        string targetId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetId);
        string type = targetType.Trim();
        string id = targetId.Trim();
        List<InternalNote> notes = await _db.InternalNotes
            .AsNoTracking()
            .Where(x => x.TargetType == type && x.TargetId == id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return notes
            .OrderByDescending(x => x.CreatedUtc)
            .Select(Map)
            .ToList();
    }

    public async Task<AdminInternalNoteDto> AddAsync(
        Guid operatorId,
        string operatorEmail,
        string targetType,
        string targetId,
        string body,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(targetType);
        ArgumentException.ThrowIfNullOrWhiteSpace(targetId);
        ArgumentException.ThrowIfNullOrWhiteSpace(body);
        ArgumentException.ThrowIfNullOrWhiteSpace(operatorEmail);
        string trimmed = body.Trim();
        if (trimmed.Length > BodyMaxLength)
        {
            throw new ArgumentException($"Note body must be at most {BodyMaxLength} characters.", nameof(body));
        }

        var note = new InternalNote
        {
            Id = Guid.NewGuid(),
            TargetType = targetType.Trim(),
            TargetId = targetId.Trim(),
            AuthorOperatorId = operatorId,
            AuthorEmail = operatorEmail.Trim(),
            Body = trimmed,
            CreatedUtc = DateTimeOffset.UtcNow,
        };
        _db.InternalNotes.Add(note);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return Map(note);
    }

    private static AdminInternalNoteDto Map(InternalNote note) => new()
    {
        Id = note.Id,
        TargetType = note.TargetType,
        TargetId = note.TargetId,
        AuthorEmail = note.AuthorEmail,
        Body = note.Body,
        CreatedUtc = note.CreatedUtc,
    };
}

public sealed class AdminSearchService : IAdminSearchService
{
    private readonly EcosystemDbContext _db;

    public AdminSearchService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<AdminSearchResultDto>> SearchAsync(
        string query,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }

        take = Math.Clamp(take, 1, 50);
        string term = query.Trim();
        int perType = Math.Max(3, take / 5);
        var results = new List<AdminSearchResultDto>();

        List<Organization> orgs = await _db.Organizations.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        results.AddRange(orgs
            .Where(x => x.Name.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Name)
            .Take(perType)
            .Select(x => new AdminSearchResultDto
            {
                Type = "Organization",
                Id = x.Id.ToString("D"),
                Title = x.Name,
                Subtitle = x.Status.ToString(),
            }));

        List<PortalUser> users = await _db.PortalUsers.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        results.AddRange(users
            .Where(x => x.Email.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.Email)
            .Take(perType)
            .Select(x => new AdminSearchResultDto
            {
                Type = "PortalUser",
                Id = x.Id.ToString("D"),
                Title = x.Email,
                Subtitle = x.DisplayName,
            }));

        List<Installation> installations = await _db.Installations.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        results.AddRange(installations
            .Where(x =>
                (x.DisplayName is not null && x.DisplayName.Contains(term, StringComparison.OrdinalIgnoreCase))
                || (x.Domain is not null && x.Domain.Contains(term, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(x => x.DisplayName ?? x.Domain)
            .Take(perType)
            .Select(x => new AdminSearchResultDto
            {
                Type = "Installation",
                Id = x.Id.ToString("D"),
                Title = x.DisplayName ?? x.Domain ?? x.Id.ToString("D"),
                Subtitle = x.Domain,
            }));

        if (Guid.TryParse(term, out Guid licenseId))
        {
            License? license = await _db.Licenses.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == licenseId, cancellationToken)
                .ConfigureAwait(false);
            if (license is not null)
            {
                results.Add(new AdminSearchResultDto
                {
                    Type = "License",
                    Id = license.Id.ToString("D"),
                    Title = license.Id.ToString("D"),
                    Subtitle = license.Status.ToString(),
                });
            }
        }

        List<SupportSubmission> support = await _db.SupportSubmissions.AsNoTracking().ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        results.AddRange(support
            .Where(x => x.Title.Contains(term, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.UpdatedUtc)
            .Take(perType)
            .Select(x => new AdminSearchResultDto
            {
                Type = "Support",
                Id = x.Id.ToString("D"),
                Title = x.Title,
                Subtitle = x.Status.ToString(),
            }));

        return results.Take(take).ToList();
    }
}

internal static class AdminMapping
{
    public static AdminInstallationSummaryDto ToInstallationSummary(
        Installation installation,
        string? organizationName,
        DateTimeOffset now,
        EcosystemAdminOptions options,
        InstallationLicenseSummary? license = null)
    {
        InstallationHealthState health = AdminInstallationHealth.Evaluate(
            installation.LastSeenUtc,
            now,
            options.InstallationStaleMinutes,
            options.InstallationOfflineMinutes);
        return new AdminInstallationSummaryDto
        {
            Id = installation.Id,
            OrganizationId = installation.OrganizationId,
            OrganizationName = organizationName,
            DisplayName = installation.DisplayName,
            Domain = installation.Domain,
            Environment = installation.Environment.ToString(),
            UmbracoVersion = installation.UmbracoVersion,
            HubVersion = installation.HubVersion,
            Status = installation.Status.ToString(),
            Health = health.ToString(),
            LastSeenUtc = installation.LastSeenUtc,
            PackageCount = installation.Packages?.Count ?? 0,
            LicenseState = (license?.State ?? InstallationLicenseState.None).ToString(),
            LicensedPackageIds = license?.LicensedPackageIds ?? [],
            Packages = (installation.Packages ?? [])
                .OrderBy(p => p.PackageId, StringComparer.OrdinalIgnoreCase)
                .Select(p => new AdminInstallationPackageVersionDto { PackageId = p.PackageId, Version = p.Version })
                .ToList(),
        };
    }

    public static AdminPackageUpdateEvaluationDto ToAdminUpdate(PackageUpdateEvaluationDto dto) => new()
    {
        PackageId = dto.PackageId,
        PackageName = dto.PackageName,
        Status = dto.Status,
        InstalledVersion = dto.InstalledVersion,
        LatestCompatibleVersion = dto.LatestCompatibleVersion,
        Reason = dto.Reason,
        SecurityUpdateAvailable = dto.SecurityUpdateAvailable,
        CriticalUpdateAvailable = dto.CriticalUpdateAvailable,
    };

    public static AdminReleaseSummaryDto ToRelease(PackageRelease release) => new()
    {
        Id = release.Id,
        PackageId = release.PackageId,
        Version = release.Version,
        Channel = release.Channel.ToString(),
        Status = release.Status.ToString(),
        SupportStatus = release.SupportStatus.ToString(),
        SupportedUmbracoRange = release.SupportedUmbracoRange,
        ReleasedUtc = release.ReleasedUtc,
        IsSecurityUpdate = release.IsSecurityUpdate,
        IsCritical = release.IsCritical,
        IsBreakingChange = release.IsBreakingChange,
    };

    public static async Task<Dictionary<Guid, string>> LoadOrgNamesAsync(
        EcosystemDbContext db,
        IEnumerable<Guid> organizationIds,
        CancellationToken cancellationToken)
    {
        List<Guid> ids = organizationIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return [];
        }

        return await db.Organizations.AsNoTracking()
            .Where(x => ids.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken)
            .ConfigureAwait(false);
    }

    public static async Task<List<AdminSubscriptionSummaryDto>> MapSubscriptionsAsync(
        EcosystemDbContext db,
        IReadOnlyList<OrgSubscription> subscriptions,
        IReadOnlyDictionary<Guid, string> orgNames,
        CancellationToken cancellationToken)
    {
        if (subscriptions.Count == 0)
        {
            return [];
        }

        List<Guid> productIds = subscriptions.Select(x => x.ProductId).Distinct().ToList();
        List<Guid> planIds = subscriptions.Select(x => x.PlanId).Distinct().ToList();
        List<Guid> subIds = subscriptions.Select(x => x.Id).ToList();

        Dictionary<Guid, Product> products = await db.Products.AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, ProductPlan> plans = await db.ProductPlans.AsNoTracking()
            .Where(x => planIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);
        List<Entitlement> entitlements = await db.Entitlements.AsNoTracking()
            .Where(x => x.SourceType == EntitlementSourceType.Subscription && subIds.Contains(x.SourceId))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, Entitlement> entitlementsBySub = entitlements
            .GroupBy(x => x.SourceId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.UpdatedUtc).First());

        return subscriptions.Select(sub =>
        {
            products.TryGetValue(sub.ProductId, out Product? product);
            plans.TryGetValue(sub.PlanId, out ProductPlan? plan);
            entitlementsBySub.TryGetValue(sub.Id, out Entitlement? entitlement);
            bool reconciliationRequired = sub.Status is SubscriptionStatus.PastDue or SubscriptionStatus.Suspended
                || ((sub.Status is SubscriptionStatus.Active or SubscriptionStatus.Trialing) && entitlement is null);
            string? hint = reconciliationRequired
                ? entitlement is null
                    ? "Missing entitlement for active subscription."
                    : $"Subscription status is {sub.Status}."
                : null;

            return new AdminSubscriptionSummaryDto
            {
                Id = sub.Id,
                OrganizationId = sub.OrganizationId,
                OrganizationName = orgNames.GetValueOrDefault(sub.OrganizationId),
                ProductName = product?.Name,
                PlanName = plan?.Name,
                Status = sub.Status.ToString(),
                Provider = sub.Provider.ToString(),
                CurrentPeriodEndUtc = sub.CurrentPeriodEndUtc,
                EntitlementStatus = entitlement?.Status.ToString(),
                ReconciliationRequired = reconciliationRequired,
                ReconciliationHint = hint,
            };
        }).ToList();
    }

    public static async Task<List<AdminLicenseSummaryDto>> MapLicensesAsync(
        EcosystemDbContext db,
        IReadOnlyList<License> licenses,
        IReadOnlyDictionary<Guid, string> orgNames,
        CancellationToken cancellationToken)
    {
        if (licenses.Count == 0)
        {
            return [];
        }

        List<Guid> productIds = licenses.Select(x => x.ProductId).Distinct().ToList();
        List<Guid> entitlementIds = licenses
            .Where(x => x.EntitlementId is not null)
            .Select(x => x.EntitlementId!.Value)
            .Distinct()
            .ToList();

        Dictionary<Guid, Product> products = await db.Products.AsNoTracking()
            .Where(x => productIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<Guid, Entitlement> entitlements = entitlementIds.Count == 0
            ? []
            : await db.Entitlements.AsNoTracking()
                .Where(x => entitlementIds.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, cancellationToken)
                .ConfigureAwait(false);

        return licenses.Select(license =>
        {
            products.TryGetValue(license.ProductId, out Product? product);
            string? entitlementStatus = null;
            if (license.EntitlementId is Guid eid && entitlements.TryGetValue(eid, out Entitlement? entitlement))
            {
                entitlementStatus = entitlement.Status.ToString();
            }

            return new AdminLicenseSummaryDto
            {
                Id = license.Id,
                OrganizationId = license.OrganizationId,
                OrganizationName = orgNames.GetValueOrDefault(license.OrganizationId),
                ProductName = product?.Name,
                PackageId = license.PackageId ?? product?.PackageId,
                InstallationId = license.InstallationId,
                Status = license.Status.ToString(),
                EntitlementStatus = entitlementStatus,
                ValidToUtc = license.ValidToUtc,
                GraceUntilUtc = license.GraceUntilUtc,
            };
        }).ToList();
    }

    public static async Task<List<AdminSupportSummaryDto>> MapSupportAsync(
        EcosystemDbContext db,
        IReadOnlyList<SupportSubmission> rows,
        IReadOnlyDictionary<Guid, string> orgNames,
        CancellationToken cancellationToken)
    {
        if (rows.Count == 0)
        {
            return [];
        }

        List<Guid> assigneeIds = rows
            .Where(x => x.AssignedOperatorId is not null)
            .Select(x => x.AssignedOperatorId!.Value)
            .Distinct()
            .ToList();
        Dictionary<Guid, AssigneeDisplay> assignees = assigneeIds.Count == 0
            ? []
            : await db.UmbfyOperators.AsNoTracking()
                .Where(x => assigneeIds.Contains(x.Id))
                .ToDictionaryAsync(
                    x => x.Id,
                    x => new AssigneeDisplay(x.Email, x.DisplayName, x.Role.ToString()),
                    cancellationToken)
                .ConfigureAwait(false);

        return rows.Select(row => new AdminSupportSummaryDto
        {
            Id = row.Id,
            OrganizationId = row.OrganizationId,
            OrganizationName = row.OrganizationId is Guid oid
                ? orgNames.GetValueOrDefault(oid)
                : null,
            PackageId = row.PackageId,
            InstallationId = row.InstallationId,
            Type = row.Type.ToString(),
            Title = row.Title,
            Status = row.Status.ToString(),
            Severity = row.Severity?.ToString(),
            AssignedOperatorId = row.AssignedOperatorId,
            // A person, not a key. Showing the identifier told an operator nothing about who was
            // dealing with a ticket, and the name and role were already on the record.
            AssignedOperatorEmail = row.AssignedOperatorId is Guid aid
                ? assignees.GetValueOrDefault(aid)?.Email
                : null,
            AssignedOperatorName = row.AssignedOperatorId is Guid nid
                ? assignees.GetValueOrDefault(nid)?.DisplayName
                : null,
            AssignedOperatorRole = row.AssignedOperatorId is Guid rid
                ? assignees.GetValueOrDefault(rid)?.Role
                : null,
            CreatedUtc = row.CreatedUtc,
            UpdatedUtc = row.UpdatedUtc,
        }).ToList();
    }
}

/// <summary>An assignee as a person: who they are and what they do.</summary>
internal sealed record AssigneeDisplay(string Email, string DisplayName, string Role);
