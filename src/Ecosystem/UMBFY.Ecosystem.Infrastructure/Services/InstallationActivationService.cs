using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class InstallationActivationService : IInstallationActivationService
{
    public static readonly TimeSpan ActivationLifetime = TimeSpan.FromMinutes(15);

    private readonly EcosystemDbContext _db;
    private readonly IPortalAuthorizationService _authz;
    private readonly IFreePlanService _freePlans;
    private readonly EcosystemPortalOptions _portalOptions;
    private readonly EcosystemCommerceOptions _commerceOptions;

    public InstallationActivationService(
        EcosystemDbContext db,
        IPortalAuthorizationService authz,
        IOptions<EcosystemPortalOptions> portalOptions,
        IOptions<EcosystemCommerceOptions> commerceOptions,
        IFreePlanService freePlans)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _authz = authz ?? throw new ArgumentNullException(nameof(authz));
        _freePlans = freePlans ?? throw new ArgumentNullException(nameof(freePlans));
        _portalOptions = portalOptions?.Value ?? throw new ArgumentNullException(nameof(portalOptions));
        _commerceOptions = commerceOptions?.Value ?? throw new ArgumentNullException(nameof(commerceOptions));
    }

    public async Task<InstallationActivationStartResult> StartActivationAsync(
        Guid installationId,
        InstallationActivationStartRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        Installation installation = await _db.Installations
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        if (!installation.CanAuthenticate)
        {
            throw new InvalidOperationException("Installation cannot start activation.");
        }

        if (await IsClaimedAsync(installation.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            throw new InvalidOperationException("Installation is already connected to a customer organization.");
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<InstallationActivationRequest> pending = await _db.InstallationActivationRequests
            .Where(x => x.InstallationId == installationId && x.Status == InstallationActivationStatus.Pending)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        foreach (InstallationActivationRequest existing in pending)
        {
            existing.Status = InstallationActivationStatus.Revoked;
            existing.ConsumedUtc ??= now;
        }

        if (!string.IsNullOrWhiteSpace(request?.DisplayName))
        {
            installation.DisplayName = request.DisplayName.Trim();
        }

        if (!string.IsNullOrWhiteSpace(request?.Domain))
        {
            installation.Domain = request.Domain.Trim();
        }

        string rawCode = CreateRawCode();
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        var activation = new InstallationActivationRequest
        {
            Id = Guid.NewGuid(),
            CodeHash = HashCode(rawCode),
            InstallationId = installation.Id,
            CreatedUtc = now,
            ExpiresUtc = now.Add(ActivationLifetime),
            Status = InstallationActivationStatus.Pending,
            DisplayName = installation.DisplayName,
            Domain = installation.Domain,
            Environment = installation.Environment,
            UmbracoVersion = installation.UmbracoVersion,
            HubVersion = installation.HubVersion,
            Nonce = nonce,
        };
        _db.InstallationActivationRequests.Add(activation);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        string portalBase = ResolvePortalBaseUrl();
        string activationUrl = $"{portalBase}/activation/{Uri.EscapeDataString(rawCode)}";

        return new InstallationActivationStartResult
        {
            ActivationRequestId = activation.Id,
            ActivationUrl = activationUrl,
            ExpiresUtc = activation.ExpiresUtc,
            Status = InstallationActivationStatusNames.Pending,
        };
    }

    public async Task<InstallationActivationPendingDto?> GetPendingActivationAsync(
        string rawCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            return null;
        }

        InstallationActivationRequest? activation = await FindByRawCodeAsync(rawCode, cancellationToken)
            .ConfigureAwait(false);
        if (activation is null)
        {
            return null;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        if (activation.Status == InstallationActivationStatus.Pending && activation.ExpiresUtc <= now)
        {
            activation.Status = InstallationActivationStatus.Expired;
            activation.ConsumedUtc ??= now;
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return null;
        }

        if (!activation.IsPending(now))
        {
            return null;
        }

        Installation? installation = activation.Installation
            ?? await _db.Installations.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == activation.InstallationId, cancellationToken)
                .ConfigureAwait(false);

        return new InstallationActivationPendingDto
        {
            InstallationId = activation.InstallationId,
            InstallationKey = installation?.InstallationKey ?? Guid.Empty,
            DisplayName = activation.DisplayName ?? installation?.DisplayName,
            Domain = activation.Domain ?? installation?.Domain,
            Environment = (activation.Environment ?? installation?.Environment)?.ToString(),
            UmbracoVersion = activation.UmbracoVersion ?? installation?.UmbracoVersion,
            HubVersion = activation.HubVersion ?? installation?.HubVersion,
            ExpiresUtc = activation.ExpiresUtc,
            Status = InstallationActivationStatusNames.Pending,
        };
    }

    public async Task<InstallationActivationConfirmResult> ConfirmActivationAsync(
        Guid userId,
        Guid organizationId,
        string rawCode,
        InstallationActivationConfirmRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rawCode))
        {
            throw new InvalidOperationException("Activation code is required.");
        }

        if (request is not null && request.OrganizationId != Guid.Empty && request.OrganizationId != organizationId)
        {
            throw new UnauthorizedAccessException("Organization mismatch.");
        }

        if (!await _authz.EnsureMembershipAsync(userId, organizationId, cancellationToken: cancellationToken)
                .ConfigureAwait(false))
        {
            throw new UnauthorizedAccessException("Not a member of this organization.");
        }

        Organization organization = await _db.Organizations
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == organizationId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException("Organization not found.");

        if (!organization.CanAcceptInstallations)
        {
            throw new InvalidOperationException("Organization cannot accept installations.");
        }

        string codeHash = HashCode(rawCode.Trim());
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        InstallationActivationConfirmResult result = await strategy.ExecuteAsync(async () =>
        {
            await using IDbContextTransaction transaction = await _db.Database
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
                .ConfigureAwait(false);

            DateTimeOffset now = DateTimeOffset.UtcNow;

            InstallationActivationRequest? activation = await _db.InstallationActivationRequests
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.CodeHash == codeHash, cancellationToken)
                .ConfigureAwait(false)
                ?? throw new InvalidOperationException("Activation code is invalid.");

            if (activation.Status == InstallationActivationStatus.Pending && activation.ExpiresUtc <= now)
            {
                await MarkActivationExpiredAtomicallyAsync(activation.Id, now, cancellationToken)
                    .ConfigureAwait(false);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                throw new InvalidOperationException("Activation code has expired.");
            }

            if (activation.Status == InstallationActivationStatus.Consumed)
            {
                throw new InvalidOperationException("Activation code has already been used.");
            }

            if (activation.Status != InstallationActivationStatus.Pending
                || activation.ConsumedUtc is not null
                || activation.ExpiresUtc <= now)
            {
                throw new InvalidOperationException("Activation code is no longer valid.");
            }

            Installation installation = await _db.Installations
                .FirstAsync(x => x.Id == activation.InstallationId, cancellationToken)
                .ConfigureAwait(false);

            Guid previousOrgId = installation.OrganizationId;
            if (await IsClaimedAsync(previousOrgId, cancellationToken).ConfigureAwait(false)
                && previousOrgId != organizationId)
            {
                throw new InvalidOperationException("Installation is already connected to another organization.");
            }

            // Atomic claim: exactly one concurrent confirm can transition Pending → Consumed.
            int claimed = await ClaimActivationAtomicallyAsync(activation.Id, now, cancellationToken)
                .ConfigureAwait(false);

            if (claimed != 1)
            {
                throw new InvalidOperationException("Activation code has already been used.");
            }

            installation.OrganizationId = organizationId;
            installation.Status = InstallationStatus.Active;
            if (!string.IsNullOrWhiteSpace(request?.DisplayName))
            {
                installation.DisplayName = request.DisplayName.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(activation.DisplayName)
                && string.IsNullOrWhiteSpace(installation.DisplayName))
            {
                installation.DisplayName = activation.DisplayName;
            }

            if (!string.IsNullOrWhiteSpace(request?.Domain))
            {
                installation.Domain = request.Domain.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(activation.Domain)
                && string.IsNullOrWhiteSpace(installation.Domain))
            {
                installation.Domain = activation.Domain;
            }

            List<InstallationActivationRequest> otherPending = await _db.InstallationActivationRequests
                .Where(x => x.InstallationId == installation.Id
                    && x.Id != activation.Id
                    && x.Status == InstallationActivationStatus.Pending)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (InstallationActivationRequest leftover in otherPending)
            {
                leftover.Status = InstallationActivationStatus.Revoked;
                leftover.ConsumedUtc ??= now;
            }

            if (previousOrgId != organizationId)
            {
                await TryArchiveOrphanOrganizationAsync(previousOrgId, installation.Id, now, cancellationToken)
                    .ConfigureAwait(false);
            }

            // The other order: the plan was bought or granted before this site existed, so its
            // capacity has been sitting unused. Re-raising the activation of each live entitlement
            // lets the outbox put this site to work the same way it would have at purchase. The
            // handler only assigns what is unassigned, so re-raising costs nothing when there is
            // nothing to do.
            List<Guid> liveEntitlementIds = await _db.Entitlements
                .Where(x => x.OrganizationId == organizationId
                    && x.SourceType != EntitlementSourceType.FreePlan
                    && (x.Status == EntitlementStatus.Active || x.Status == EntitlementStatus.Grace))
                .Select(x => x.Id)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (Guid liveEntitlementId in liveEntitlementIds)
            {
                CommercialOutboxHelper.EnqueueEntitlementActivated(_db, liveEntitlementId, now);
            }

            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);

            return new InstallationActivationConfirmResult
            {
                InstallationId = installation.Id,
                OrganizationId = organizationId,
                Status = InstallationActivationStatusNames.Connected,
            };
        }).ConfigureAwait(false);

        // After the link is saved: linking must not fail because of a free licence, and the next heartbeat adds
        // whatever is missing.
        await _freePlans.EnsureAsync(result.InstallationId, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public async Task<InstallationActivationStatusDto> PollActivationStatusAsync(
        Guid installationId,
        CancellationToken cancellationToken = default)
    {
        Installation installation = await _db.Installations
            .AsNoTracking()
            .FirstAsync(x => x.Id == installationId, cancellationToken)
            .ConfigureAwait(false);

        if (await IsClaimedAsync(installation.OrganizationId, cancellationToken).ConfigureAwait(false))
        {
            return new InstallationActivationStatusDto
            {
                InstallationId = installation.Id,
                OrganizationId = installation.OrganizationId,
                IsConnected = true,
                Status = InstallationActivationStatusNames.Connected,
            };
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<InstallationActivationRequest> pendingRows = await _db.InstallationActivationRequests
            .Where(x => x.InstallationId == installationId && x.Status == InstallationActivationStatus.Pending)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        InstallationActivationRequest? pending = pendingRows
            .OrderByDescending(x => x.CreatedUtc)
            .FirstOrDefault();

        if (pending is not null)
        {
            if (pending.ExpiresUtc <= now)
            {
                InstallationActivationRequest tracked = await _db.InstallationActivationRequests
                    .FirstAsync(x => x.Id == pending.Id, cancellationToken)
                    .ConfigureAwait(false);
                tracked.Status = InstallationActivationStatus.Expired;
                tracked.ConsumedUtc ??= now;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

                return new InstallationActivationStatusDto
                {
                    InstallationId = installation.Id,
                    OrganizationId = installation.OrganizationId,
                    IsConnected = false,
                    Status = InstallationActivationStatusNames.Expired,
                    PendingExpiresUtc = pending.ExpiresUtc,
                };
            }

            return new InstallationActivationStatusDto
            {
                InstallationId = installation.Id,
                OrganizationId = installation.OrganizationId,
                IsConnected = false,
                Status = InstallationActivationStatusNames.Pending,
                PendingExpiresUtc = pending.ExpiresUtc,
            };
        }

        return new InstallationActivationStatusDto
        {
            InstallationId = installation.Id,
            OrganizationId = installation.OrganizationId,
            IsConnected = false,
            Status = InstallationActivationStatusNames.Unclaimed,
        };
    }

    private async Task<int> ClaimActivationAtomicallyAsync(
        Guid activationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Value-converted enums are not reliably translated by ExecuteUpdate on SQLite.
        // Use a conditional UPDATE so exactly one concurrent claim can succeed.
        const string pending = nameof(InstallationActivationStatus.Pending);
        const string consumed = nameof(InstallationActivationStatus.Consumed);

        if (_db.Database.IsSqlite())
        {
            return await _db.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE "InstallationActivationRequests"
                    SET "Status" = {0}, "ConsumedUtc" = {1}
                    WHERE "Id" = {2}
                      AND "Status" = {3}
                      AND "ConsumedUtc" IS NULL
                      AND "ExpiresUtc" > {4}
                    """,
                    new object[] { consumed, now, activationId, pending, now },
                    cancellationToken)
                .ConfigureAwait(false);
        }

        return await _db.Database.ExecuteSqlRawAsync(
                """
                UPDATE InstallationActivationRequests
                SET Status = {0}, ConsumedUtc = {1}
                WHERE Id = {2}
                  AND Status = {3}
                  AND ConsumedUtc IS NULL
                  AND ExpiresUtc > {4}
                """,
                new object[] { consumed, now, activationId, pending, now },
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task MarkActivationExpiredAtomicallyAsync(
        Guid activationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        const string pending = nameof(InstallationActivationStatus.Pending);
        const string expired = nameof(InstallationActivationStatus.Expired);

        if (_db.Database.IsSqlite())
        {
            await _db.Database.ExecuteSqlRawAsync(
                    """
                    UPDATE "InstallationActivationRequests"
                    SET "Status" = {0}, "ConsumedUtc" = COALESCE("ConsumedUtc", {1})
                    WHERE "Id" = {2} AND "Status" = {3}
                    """,
                    new object[] { expired, now, activationId, pending },
                    cancellationToken)
                .ConfigureAwait(false);
            return;
        }

        await _db.Database.ExecuteSqlRawAsync(
                """
                UPDATE InstallationActivationRequests
                SET Status = {0}, ConsumedUtc = COALESCE(ConsumedUtc, {1})
                WHERE Id = {2} AND Status = {3}
                """,
                new object[] { expired, now, activationId, pending },
                cancellationToken)
            .ConfigureAwait(false);
    }

    private async Task<bool> IsClaimedAsync(Guid organizationId, CancellationToken cancellationToken) =>
        await _db.OrganizationMemberships
            .AsNoTracking()
            .AnyAsync(x => x.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);

    private async Task TryArchiveOrphanOrganizationAsync(
        Guid organizationId,
        Guid transferringInstallationId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        bool hasMembers = await _db.OrganizationMemberships
            .AnyAsync(x => x.OrganizationId == organizationId, cancellationToken)
            .ConfigureAwait(false);
        if (hasMembers)
        {
            return;
        }

        // Exclude the installation being transferred — its OrganizationId may still be the old
        // value in the database until SaveChanges runs.
        bool hasOtherInstallations = await _db.Installations
            .AnyAsync(
                x => x.OrganizationId == organizationId && x.Id != transferringInstallationId,
                cancellationToken)
            .ConfigureAwait(false);
        if (hasOtherInstallations)
        {
            return;
        }

        Organization? orphan = await _db.Organizations
            .FirstOrDefaultAsync(x => x.Id == organizationId, cancellationToken)
            .ConfigureAwait(false);
        orphan?.Archive(now);
    }

    private async Task<InstallationActivationRequest?> FindByRawCodeAsync(
        string rawCode,
        CancellationToken cancellationToken)
    {
        string hash = HashCode(rawCode.Trim());
        return await _db.InstallationActivationRequests
            .Include(x => x.Installation)
            .FirstOrDefaultAsync(x => x.CodeHash == hash, cancellationToken)
            .ConfigureAwait(false);
    }

    private string ResolvePortalBaseUrl()
    {
        string? portal = FirstNonEmpty(_portalOptions.PublicPortalBaseUrl, _commerceOptions.PublicPortalBaseUrl);
        if (string.IsNullOrWhiteSpace(portal))
        {
            throw new InvalidOperationException(
                "Public portal base URL is not configured (Ecosystem:Portal:PublicPortalBaseUrl).");
        }

        string trimmed = portal.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
        {
            throw new InvalidOperationException("Public portal base URL is invalid.");
        }

        return trimmed;
    }

    private static string? FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }

    internal static string HashCode(string rawCode)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawCode));
        return Convert.ToHexString(bytes);
    }

    private static string CreateRawCode() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
