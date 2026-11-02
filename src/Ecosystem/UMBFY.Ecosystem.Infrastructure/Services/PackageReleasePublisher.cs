using Microsoft.EntityFrameworkCore;
using NuGet.Versioning;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PackageReleasePublisher : IPackageReleasePublisher
{
    private readonly EcosystemDbContext _db;
    private readonly INotificationPublisher _notifications;

    public PackageReleasePublisher(EcosystemDbContext db, INotificationPublisher notifications)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _notifications = notifications ?? throw new ArgumentNullException(nameof(notifications));
    }

    public async Task<PackageReleaseDto> UpsertDraftOrPublishAsync(
        PublishPackageReleaseRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.PackageId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Version);

        if (!NuGetVersion.TryParse(request.Version, out _))
        {
            throw new ArgumentException("Version must be a valid semantic version.", nameof(request));
        }

        if (!PackageVersionRange.TryParse(request.SupportedUmbracoRange, out _))
        {
            throw new ArgumentException(
                "SupportedUmbracoRange must be a valid NuGet version range.",
                nameof(request));
        }

        if (!Enum.TryParse(request.Channel, ignoreCase: true, out ReleaseChannel channel))
        {
            channel = ReleaseChannel.Stable;
        }

        string packageId = request.PackageId.Trim();
        string version = request.Version.Trim();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        PackageRelease? existing = await _db.PackageReleases
            .FirstOrDefaultAsync(x => x.PackageId == packageId && x.Version == version, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (existing.Status is ReleasePublicationStatus.Published
                or ReleasePublicationStatus.Deprecated
                or ReleasePublicationStatus.Withdrawn)
            {
                // Published identity is immutable; only safe metadata may be corrected.
                existing.Summary = request.Summary ?? existing.Summary;
                existing.ChangesMarkdown = request.ChangesMarkdown ?? existing.ChangesMarkdown;
                existing.FixesMarkdown = request.FixesMarkdown ?? existing.FixesMarkdown;
                existing.BreakingChangesMarkdown = request.BreakingChangesMarkdown ?? existing.BreakingChangesMarkdown;
                existing.UpgradeNotesMarkdown = request.UpgradeNotesMarkdown ?? existing.UpgradeNotesMarkdown;
                existing.ChangelogUrl = request.ChangelogUrl ?? existing.ChangelogUrl;
                existing.UpdatedUtc = now;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                return PackageReleaseCatalog.Map(existing);
            }

            ApplyMutableFields(existing, request, channel, now);
            if (request.PublishImmediately)
            {
                PublishInternal(existing, now);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            if (existing.Status == ReleasePublicationStatus.Published && (existing.IsCritical || existing.IsSecurityUpdate))
            {
                await NotifyInstallationsAsync(existing, cancellationToken).ConfigureAwait(false);
            }
            return PackageReleaseCatalog.Map(existing);
        }

        var release = new PackageRelease
        {
            Id = Guid.NewGuid(),
            PackageId = packageId,
            Version = version,
            Channel = channel,
            Status = ReleasePublicationStatus.Draft,
            SupportStatus = PackageSupportStatus.Supported,
            SupportedUmbracoRange = request.SupportedUmbracoRange.Trim(),
            CreatedUtc = now,
            UpdatedUtc = now,
            NugetPackageId = string.IsNullOrWhiteSpace(request.NugetPackageId)
                ? packageId
                : request.NugetPackageId.Trim(),
        };
        ApplyMutableFields(release, request, channel, now);
        if (request.PublishImmediately)
        {
            PublishInternal(release, now);
        }

        _db.PackageReleases.Add(release);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        if (release.Status == ReleasePublicationStatus.Published && (release.IsCritical || release.IsSecurityUpdate))
        {
            await NotifyInstallationsAsync(release, cancellationToken).ConfigureAwait(false);
        }
        return PackageReleaseCatalog.Map(release);
    }

    public async Task<PackageReleaseDto> PublishAsync(Guid releaseId, CancellationToken cancellationToken = default)
    {
        PackageRelease release = await LoadAsync(releaseId, cancellationToken).ConfigureAwait(false);
        if (release.Status == ReleasePublicationStatus.Withdrawn)
        {
            throw new InvalidOperationException("Withdrawn releases cannot be published. Create a new version.");
        }

        PublishInternal(release, DateTimeOffset.UtcNow);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        await NotifyInstallationsAsync(release, cancellationToken).ConfigureAwait(false);
        return PackageReleaseCatalog.Map(release);
    }

    public async Task<PackageReleaseDto> DeprecateAsync(Guid releaseId, CancellationToken cancellationToken = default)
    {
        PackageRelease release = await LoadAsync(releaseId, cancellationToken).ConfigureAwait(false);
        release.Status = ReleasePublicationStatus.Deprecated;
        release.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PackageReleaseCatalog.Map(release);
    }

    public async Task<PackageReleaseDto> WithdrawAsync(Guid releaseId, CancellationToken cancellationToken = default)
    {
        PackageRelease release = await LoadAsync(releaseId, cancellationToken).ConfigureAwait(false);
        release.Status = ReleasePublicationStatus.Withdrawn;
        release.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return PackageReleaseCatalog.Map(release);
    }

    public async Task SetSupportStatusAsync(
        Guid releaseId,
        PackageSupportStatus supportStatus,
        CancellationToken cancellationToken = default)
    {
        PackageRelease release = await LoadAsync(releaseId, cancellationToken).ConfigureAwait(false);
        release.SupportStatus = supportStatus;
        release.UpdatedUtc = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task<PackageRelease> LoadAsync(Guid releaseId, CancellationToken cancellationToken) =>
        await _db.PackageReleases.FirstOrDefaultAsync(x => x.Id == releaseId, cancellationToken)
            .ConfigureAwait(false)
        ?? throw new InvalidOperationException("Release not found.");

    private static void PublishInternal(PackageRelease release, DateTimeOffset now)
    {
        release.Status = ReleasePublicationStatus.Published;
        release.PublishedUtc ??= now;
        release.ReleasedUtc ??= now;
        release.UpdatedUtc = now;
    }

    private async Task NotifyInstallationsAsync(PackageRelease release, CancellationToken cancellationToken)
    {
        if (!release.IsCritical && !release.IsSecurityUpdate)
        {
            return;
        }

        List<InstallationPackage> installed = await _db.InstallationPackages.AsNoTracking()
            .Where(x => x.PackageId == release.PackageId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        if (installed.Count == 0)
        {
            return;
        }

        List<Guid> installationIds = installed.Select(i => i.InstallationId).Distinct().ToList();
        Dictionary<Guid, Guid> installationOrgs = await _db.Installations.AsNoTracking()
            .Where(x => installationIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x.OrganizationId, cancellationToken)
            .ConfigureAwait(false);

        foreach (InstallationPackage pkg in installed)
        {
            if (!installationOrgs.TryGetValue(pkg.InstallationId, out Guid orgId))
            {
                continue;
            }

            if (release.IsSecurityUpdate)
            {
                try
                {
                    await _notifications.PublishAsync(
                            new NotificationPublishRequest(
                                NotificationEventTypes.SecurityUpdateAvailable,
                                $"SecurityUpdate:{pkg.InstallationId:N}:{release.PackageId}:{release.Id:N}",
                                OrganizationId: orgId,
                                InstallationId: pkg.InstallationId,
                                PackageId: release.PackageId,
                                RelatedEntityType: "PackageRelease",
                                RelatedEntityId: release.Id.ToString("D"),
                                PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    Version = release.Version,
                                    PackageId = release.PackageId,
                                })),
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // best effort
                }
            }

            if (release.IsCritical)
            {
                try
                {
                    await _notifications.PublishAsync(
                            new NotificationPublishRequest(
                                NotificationEventTypes.CriticalUpdateAvailable,
                                $"CriticalUpdate:{pkg.InstallationId:N}:{release.PackageId}:{release.Id:N}",
                                OrganizationId: orgId,
                                InstallationId: pkg.InstallationId,
                                PackageId: release.PackageId,
                                RelatedEntityType: "PackageRelease",
                                RelatedEntityId: release.Id.ToString("D"),
                                PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    Version = release.Version,
                                    PackageId = release.PackageId,
                                })),
                            cancellationToken)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // best effort
                }
            }
        }
    }

    private static void ApplyMutableFields(
        PackageRelease release,
        PublishPackageReleaseRequest request,
        ReleaseChannel channel,
        DateTimeOffset now)
    {
        release.Channel = channel;
        release.SupportedUmbracoRange = request.SupportedUmbracoRange.Trim();
        release.MinimumHubVersion = string.IsNullOrWhiteSpace(request.MinimumHubVersion)
            ? null
            : request.MinimumHubVersion.Trim();
        release.Summary = request.Summary;
        release.ChangesMarkdown = request.ChangesMarkdown;
        release.FixesMarkdown = request.FixesMarkdown;
        release.BreakingChangesMarkdown = request.BreakingChangesMarkdown;
        release.UpgradeNotesMarkdown = request.UpgradeNotesMarkdown;
        release.ChangelogUrl = request.ChangelogUrl;
        release.PackageDownloadUrl = request.PackageDownloadUrl;
        release.IsSecurityUpdate = request.IsSecurityUpdate;
        release.IsCritical = request.IsCritical;
        release.IsBreakingChange = request.IsBreakingChange;
        release.UpdatedUtc = now;
        if (!string.IsNullOrWhiteSpace(request.NugetPackageId))
        {
            release.NugetPackageId = request.NugetPackageId.Trim();
        }
    }
}
