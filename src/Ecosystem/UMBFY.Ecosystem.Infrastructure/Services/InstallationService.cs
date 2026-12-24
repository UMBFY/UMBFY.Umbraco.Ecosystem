using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class InstallationService : IInstallationService
{
    private readonly EcosystemDbContext _db;
    private readonly IOrganizationService _organizations;
    private readonly ICredentialHasher _hasher;
    private readonly IFreePlanService _freePlans;

    public InstallationService(
        EcosystemDbContext db,
        IOrganizationService organizations,
        ICredentialHasher hasher,
        IFreePlanService freePlans)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _organizations = organizations ?? throw new ArgumentNullException(nameof(organizations));
        _hasher = hasher ?? throw new ArgumentNullException(nameof(hasher));
        _freePlans = freePlans ?? throw new ArgumentNullException(nameof(freePlans));
    }

    public async Task<InstallationRegistrationResult> RegisterAsync(
        InstallationRegistrationRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        string orgName = string.IsNullOrWhiteSpace(request.OrganizationName)
            ? $"Org-{Guid.NewGuid():N}"[..20]
            : request.OrganizationName.Trim();

        Organization organization = await _organizations
            .CreateAsync(orgName, cancellationToken)
            .ConfigureAwait(false);

        string credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        (string hash, string salt) = _hasher.Hash(credential);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Guid installationKey = request.InstallationKey is { } key && key != Guid.Empty
            ? key
            : Guid.NewGuid();

        var installation = new Installation
        {
            Id = Guid.NewGuid(),
            OrganizationId = organization.Id,
            InstallationKey = installationKey,
            Environment = request.Environment,
            UmbracoVersion = TrimOrNull(request.UmbracoVersion),
            HubVersion = TrimOrNull(request.HubVersion),
            Status = InstallationStatus.PendingClaim,
            CreatedUtc = now,
            LastSeenUtc = now,
            CredentialHash = hash,
            CredentialSalt = salt,
            CredentialRevoked = false,
        };

        foreach (InstallationPackageDto package in request.Packages)
        {
            if (string.IsNullOrWhiteSpace(package.PackageId) || string.IsNullOrWhiteSpace(package.Version))
            {
                continue;
            }

            installation.Packages.Add(new InstallationPackage
            {
                InstallationId = installation.Id,
                PackageId = package.PackageId.Trim(),
                Version = package.Version.Trim(),
                FirstSeenUtc = now,
                LastSeenUtc = now,
                LastReportedHubVersion = installation.HubVersion,
                LastReportedUmbracoVersion = installation.UmbracoVersion,
                ReportingStatus = InstallationPackageReportingStatus.Reported,
            });
        }

        _db.Installations.Add(installation);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new InstallationRegistrationResult
        {
            InstallationId = installation.Id,
            InstallationKey = installation.InstallationKey,
            Credential = credential,
            OrganizationId = organization.Id,
        };
    }

    public async Task HeartbeatAsync(
        Guid installationId,
        InstallationHeartbeatRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        Installation installation = await _db.Installations
            .Include(x => x.Packages)
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        if (!installation.CanAuthenticate)
        {
            throw new InvalidOperationException("Installation is not active.");
        }

        installation.LastSeenUtc = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.UmbracoVersion))
        {
            installation.UmbracoVersion = request.UmbracoVersion.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request.HubVersion))
        {
            installation.HubVersion = request.HubVersion.Trim();
        }

        if (request.Environment is { } environment)
        {
            installation.Environment = environment;
        }

        if (request.Packages.Count > 0)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            Dictionary<string, InstallationPackage> existing = installation.Packages
                .ToDictionary(x => x.PackageId, StringComparer.OrdinalIgnoreCase);

            HashSet<string> reported = new(StringComparer.OrdinalIgnoreCase);
            foreach (InstallationPackageDto package in request.Packages)
            {
                if (string.IsNullOrWhiteSpace(package.PackageId) || string.IsNullOrWhiteSpace(package.Version))
                {
                    continue;
                }

                string packageId = package.PackageId.Trim();
                string version = package.Version.Trim();
                reported.Add(packageId);

                if (existing.TryGetValue(packageId, out InstallationPackage? current))
                {
                    current.Version = version;
                    current.LastSeenUtc = now;
                    current.ReportingStatus = InstallationPackageReportingStatus.Reported;
                    current.LastReportedHubVersion = installation.HubVersion;
                    current.LastReportedUmbracoVersion = installation.UmbracoVersion;
                }
                else
                {
                    installation.Packages.Add(new InstallationPackage
                    {
                        InstallationId = installation.Id,
                        PackageId = packageId,
                        Version = version,
                        FirstSeenUtc = now,
                        LastSeenUtc = now,
                        LastReportedHubVersion = installation.HubVersion,
                        LastReportedUmbracoVersion = installation.UmbracoVersion,
                        ReportingStatus = InstallationPackageReportingStatus.Reported,
                    });
                }
            }

            foreach (InstallationPackage leftover in installation.Packages
                         .Where(x => !reported.Contains(x.PackageId)))
            {
                leftover.ReportingStatus = InstallationPackageReportingStatus.NotCurrentlyReported;
                leftover.LastSeenUtc = now;
            }
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        // A package installed after the website was linked, or a free plan that was added since.
        await _freePlans.EnsureAsync(installationId, cancellationToken).ConfigureAwait(false);
    }

    public Task<Installation?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _db.Installations.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, cancellationToken);

    public Task<Installation?> FindByKeyAsync(Guid installationKey, CancellationToken cancellationToken = default) =>
        _db.Installations.AsNoTracking()
            .FirstOrDefaultAsync(x => x.InstallationKey == installationKey, cancellationToken);

    public async Task<bool> ValidateCredentialAsync(
        Guid installationKey,
        string credential,
        CancellationToken cancellationToken = default)
    {
        Installation? installation = await _db.Installations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.InstallationKey == installationKey, cancellationToken)
            .ConfigureAwait(false);

        if (installation is null || !installation.CanAuthenticate)
        {
            return false;
        }

        return _hasher.Verify(credential, installation.CredentialHash, installation.CredentialSalt);
    }

    public async Task RevokeCredentialAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        Installation installation = await _db.Installations
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);
        installation.CredentialRevoked = true;
        installation.Status = InstallationStatus.Revoked;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<string> RotateCredentialAsync(Guid installationId, CancellationToken cancellationToken = default)
    {
        Installation installation = await _db.Installations
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        string credential = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        (string hash, string salt) = _hasher.Hash(credential);
        installation.CredentialHash = hash;
        installation.CredentialSalt = salt;
        installation.CredentialRevoked = false;
        if (installation.Status == InstallationStatus.Revoked)
        {
            installation.Status = InstallationStatus.Active;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return credential;
    }

    private static string? TrimOrNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
