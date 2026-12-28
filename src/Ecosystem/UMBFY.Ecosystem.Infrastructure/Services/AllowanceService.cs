using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class AllowanceService : IAllowanceService
{
    /// <summary>
    /// How long held units count without an answer. Longer than any job should take; it only matters when a website
    /// disappears in the middle of its work.
    /// </summary>
    public static readonly TimeSpan ReservationLifetime = TimeSpan.FromDays(7);

    private readonly EcosystemDbContext _db;
    private readonly TimeProvider _time;

    public AllowanceService(EcosystemDbContext db, TimeProvider time)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _time = time ?? throw new ArgumentNullException(nameof(time));
    }

    public async Task<PackageAllowancesDto> GetAsync(
        Guid installationId,
        string packageId,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _time.GetUtcNow();
        PlanLimits plan = await ResolvePlanAsync(installationId, packageId, now, cancellationToken).ConfigureAwait(false);
        List<AllowanceDto> allowances = [];
        if (plan.Limits.Count > 0)
        {
            Installation installation = await FindInstallationAsync(installationId, cancellationToken).ConfigureAwait(false);
            string storedPackageId = StoredPackageId(packageId);
            foreach ((string key, int limit) in plan.Limits.OrderBy(x => x.Key, StringComparer.Ordinal))
            {
                int used = (await LoadUsesAsync(installation, storedPackageId, key, cancellationToken).ConfigureAwait(false))
                    .Count(x => x.Counts(now));
                allowances.Add(new AllowanceDto { Key = key, Limit = limit, Used = used, Remaining = Math.Max(0, limit - used) });
            }
        }

        return new PackageAllowancesDto
        {
            PackageId = packageId,
            Licensed = plan.Licensed,
            PlanName = plan.Name,
            Allowances = allowances,
        };
    }

    public async Task<AllowanceReservationDto> ReserveAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default)
    {
        PlanLimits plan = await ResolvePlanAsync(installationId, packageId, _time.GetUtcNow(), cancellationToken)
            .ConfigureAwait(false);
        if (!plan.Licensed)
        {
            return new AllowanceReservationDto { Allowed = false, Reason = AllowanceReasons.NotLicensed };
        }

        if (!plan.Limits.TryGetValue(key, out int limit))
        {
            // Not limited on this plan, so nothing is recorded: what paying customers do is not counted.
            return new AllowanceReservationDto { Allowed = true, Reason = AllowanceReasons.Ok, PlanName = plan.Name };
        }

        packageId = StoredPackageId(packageId);
        return await InLockAsync(installationId, async installation =>
        {
            DateTimeOffset now = _time.GetUtcNow();
            List<AllowanceUse> uses = await LoadUsesAsync(installation, packageId, key, cancellationToken).ConfigureAwait(false);
            Dictionary<string, AllowanceUse> own = uses
                .Where(x => x.InstallationId == installationId)
                .ToDictionary(x => x.Reference, StringComparer.Ordinal);
            int used = uses.Count(x => x.Counts(now));
            string[] fresh = references.Where(r => !own.TryGetValue(r, out AllowanceUse? use) || !use.Counts(now)).ToArray();

            if (used + fresh.Length > limit)
            {
                return Answer(allowed: false, used);
            }

            foreach (string reference in fresh)
            {
                AllowanceUse use = own.GetValueOrDefault(reference) ?? Add(installation, packageId, key, reference, now);
                use.Status = AllowanceUseStatus.Reserved;
                use.ExpiresUtc = now + ReservationLifetime;
                use.UpdatedUtc = now;
            }

            return Answer(allowed: true, used + fresh.Length);
        }, cancellationToken).ConfigureAwait(false);

        AllowanceReservationDto Answer(bool allowed, int used) => new()
        {
            Allowed = allowed,
            Reason = allowed ? AllowanceReasons.Ok : AllowanceReasons.LimitReached,
            PlanName = plan.Name,
            Limit = limit,
            Used = used,
            Remaining = Math.Max(0, limit - used),
        };
    }

    public Task ConfirmAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default) =>
        SettleAsync(installationId, packageId, key, references, AllowanceUseStatus.Used, cancellationToken);

    public Task ReleaseAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        CancellationToken cancellationToken = default) =>
        SettleAsync(installationId, packageId, key, references, AllowanceUseStatus.Released, cancellationToken);

    /// <summary>
    /// Only units that were held here before are changed. Unknown references are ignored: they come from work done
    /// while the plan had no limit.
    /// </summary>
    private async Task SettleAsync(
        Guid installationId,
        string packageId,
        string key,
        IReadOnlyList<string> references,
        AllowanceUseStatus status,
        CancellationToken cancellationToken)
    {
        packageId = StoredPackageId(packageId);
        await InLockAsync(installationId, async installation =>
        {
            DateTimeOffset now = _time.GetUtcNow();
            List<AllowanceUse> uses = await _db.AllowanceUses
                .Where(x => x.InstallationId == installation.Id
                    && x.PackageId == packageId
                    && x.AllowanceKey == key
                    && references.Contains(x.Reference))
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (AllowanceUse use in uses.Where(x => x.Status != status))
            {
                use.Status = status;
                use.ExpiresUtc = null;
                use.UpdatedUtc = now;
            }

            return uses.Count;
        }, cancellationToken).ConfigureAwait(false);
    }

    public async Task<AdminConnectedUsageDto> SummarizeAsync(int days, CancellationToken cancellationToken = default)
    {
        days = Math.Clamp(days, 1, 365);
        DateTimeOffset now = _time.GetUtcNow();
        DateTimeOffset since = now.AddDays(-days);

        // Dates are compared here because SQLite cannot compare a DateTimeOffset.
        var installations = (await _db.Installations.AsNoTracking()
                .Where(x => x.Status == InstallationStatus.Active || x.Status == InstallationStatus.PendingClaim)
                .Select(x => new { x.Id, x.OrganizationId, x.Status, x.DisplayName, x.Domain, x.LastSeenUtc })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(x => x.LastSeenUtc >= since)
            .ToDictionary(x => x.Id);
        var packages = (await _db.InstallationPackages.AsNoTracking()
                .Where(x => x.ReportingStatus == InstallationPackageReportingStatus.Reported)
                .Select(x => new { x.InstallationId, x.PackageId })
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(x => installations.ContainsKey(x.InstallationId))
            .ToList();

        var licenses = await (
            from license in _db.Licenses.AsNoTracking()
            join product in _db.Products.AsNoTracking() on license.ProductId equals product.Id
            join plan in _db.ProductPlans.AsNoTracking() on license.PlanId equals plan.Id into planJoin
            from plan in planJoin.DefaultIfEmpty()
            join entitlement in _db.Entitlements.AsNoTracking() on license.EntitlementId equals entitlement.Id into entitlementJoin
            from entitlement in entitlementJoin.DefaultIfEmpty()
            where license.InstallationId != null
            select new
            {
                license,
                product,
                plan,
                isFree = entitlement != null && entitlement.SourceType == EntitlementSourceType.FreePlan,
            })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        Dictionary<(Guid, string), InstallationLicenseRow> effective = licenses
            .Select(x => new InstallationLicenseRow(x.license, x.product, x.plan, x.isFree))
            .Where(x => x.IsUsable(now))
            .GroupBy(x => (x.License.InstallationId!.Value, x.PackageId.ToUpperInvariant()))
            .ToDictionary(g => g.Key, g => g.OrderBy(x => x.IsFree).First());

        List<AdminPackageSitesDto> byPackage = packages
            .GroupBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                int notLinked = 0, free = 0, paid = 0, unlicensed = 0;
                foreach (var site in group)
                {
                    if (installations[site.InstallationId].Status == InstallationStatus.PendingClaim)
                    {
                        notLinked++;
                    }
                    else if (!effective.TryGetValue((site.InstallationId, site.PackageId.ToUpperInvariant()), out InstallationLicenseRow? row))
                    {
                        unlicensed++;
                    }
                    else if (row.IsFree)
                    {
                        free++;
                    }
                    else
                    {
                        paid++;
                    }
                }

                return new AdminPackageSitesDto
                {
                    PackageId = group.Key,
                    Sites = group.Count(),
                    Paid = paid,
                    Free = free,
                    Unlicensed = unlicensed,
                    NotLinked = notLinked,
                };
            })
            .OrderByDescending(x => x.Sites)
            .ThenBy(x => x.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new AdminConnectedUsageDto
        {
            Days = days,
            Packages = byPackage,
            NearLimit = await NearLimitAsync().ConfigureAwait(false),
        };

        async Task<IReadOnlyList<AdminAllowanceLeadDto>> NearLimitAsync()
        {
            List<AllowanceUse> uses = (await _db.AllowanceUses.AsNoTracking()
                    .Where(x => x.Status != AllowanceUseStatus.Released)
                    .ToListAsync(cancellationToken)
                    .ConfigureAwait(false))
                .Where(x => x.Counts(now) && installations.ContainsKey(x.InstallationId))
                .ToList();
            Dictionary<Guid, string> names = await _db.Organizations.AsNoTracking()
                .ToDictionaryAsync(x => x.Id, x => x.Name, cancellationToken)
                .ConfigureAwait(false);

            List<AdminAllowanceLeadDto> leads = [];
            foreach (var group in uses.GroupBy(x => (x.InstallationId, Package: x.PackageId.ToUpperInvariant(), x.AllowanceKey)))
            {
                if (!effective.TryGetValue((group.Key.InstallationId, group.Key.Package), out InstallationLicenseRow? row)
                    || !AllowanceRules.Parse(row.Plan?.AllowancesJson).TryGetValue(group.Key.AllowanceKey, out int limit)
                    || limit == 0
                    || group.Count() * 5 < limit * 4)
                {
                    continue;
                }

                var site = installations[group.Key.InstallationId];
                leads.Add(new AdminAllowanceLeadDto
                {
                    InstallationId = site.Id,
                    OrganizationId = site.OrganizationId,
                    OrganizationName = names.GetValueOrDefault(site.OrganizationId) ?? "—",
                    Site = site.DisplayName ?? site.Domain,
                    PackageId = row.PackageId,
                    AllowanceKey = group.Key.AllowanceKey,
                    Used = group.Count(),
                    Limit = limit,
                });
            }

            return leads
                .OrderByDescending(x => (double)x.Used / x.Limit)
                .ThenBy(x => x.OrganizationName, StringComparer.OrdinalIgnoreCase)
                .Take(100)
                .ToList();
        }
    }

    private async Task<PlanLimits> ResolvePlanAsync(
        Guid installationId,
        string packageId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<InstallationLicenseRow> rows = await InstallationPlanResolver
            .LoadAsync(_db, installationId, cancellationToken)
            .ConfigureAwait(false);
        List<InstallationLicenseRow> usable = InstallationPlanResolver.Effective(rows, now)
            .Where(x => x.IsUsable(now) && string.Equals(x.PackageId, packageId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (usable.Count == 0)
        {
            return new PlanLimits(false, null, new Dictionary<string, int>());
        }

        // With several licences the customer gets the best of them: a key is limited only when all limit it.
        IReadOnlyDictionary<string, int>[] limits = usable.Select(x => AllowanceRules.Parse(x.Plan?.AllowancesJson)).ToArray();
        Dictionary<string, int> merged = limits[0].Keys
            .Where(key => limits.All(x => x.ContainsKey(key)))
            .ToDictionary(key => key, key => limits.Max(x => x[key]), StringComparer.Ordinal);
        return new PlanLimits(true, usable[0].Plan?.Name ?? usable[0].Product.Name, merged);
    }

    /// <summary>One spelling, because SQLite compares text by case and SQL Server does not.</summary>
    private static string StoredPackageId(string packageId) => packageId.ToLowerInvariant();

    /// <summary>This website's units, and those of the same account's other installations on the same domain.</summary>
    private Task<List<AllowanceUse>> LoadUsesAsync(
        Installation installation,
        string packageId,
        string key,
        CancellationToken cancellationToken)
    {
        string? domain = AllowanceRules.NormalizeDomain(installation.Domain);
        return _db.AllowanceUses
            .Where(x => x.PackageId == packageId
                && x.AllowanceKey == key
                && (x.InstallationId == installation.Id
                    || (domain != null && x.OrganizationId == installation.OrganizationId && x.Domain == domain)))
            .ToListAsync(cancellationToken);
    }

    private AllowanceUse Add(Installation installation, string packageId, string key, string reference, DateTimeOffset now)
    {
        AllowanceUse use = new()
        {
            Id = Guid.NewGuid(),
            OrganizationId = installation.OrganizationId,
            InstallationId = installation.Id,
            Domain = AllowanceRules.NormalizeDomain(installation.Domain),
            PackageId = packageId,
            AllowanceKey = key,
            Reference = reference,
            CreatedUtc = now,
        };
        _db.AllowanceUses.Add(use);
        return use;
    }

    private Task<Installation> FindInstallationAsync(Guid installationId, CancellationToken cancellationToken) =>
        _db.Installations.AsNoTracking().FirstAsync(x => x.Id == installationId, cancellationToken);

    private async Task<T> InLockAsync<T>(
        Guid installationId,
        Func<Installation, Task<T>> work,
        CancellationToken cancellationToken)
    {
        IExecutionStrategy strategy = _db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using IDbContextTransaction transaction = await _db.Database
                .BeginTransactionAsync(cancellationToken)
                .ConfigureAwait(false);
            Installation installation = await FindInstallationAsync(installationId, cancellationToken).ConfigureAwait(false);
            await OrganizationLock.TakeAsync(_db, installation.OrganizationId, cancellationToken).ConfigureAwait(false);
            T result = await work(installation).ConfigureAwait(false);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }).ConfigureAwait(false);
    }

    private sealed record PlanLimits(bool Licensed, string? Name, IReadOnlyDictionary<string, int> Limits);
}
