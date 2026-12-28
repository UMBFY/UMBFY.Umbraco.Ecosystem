using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Application.Services;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>One row per anonymous site (its latest report); aggregates only, never a list of sites.</summary>
public sealed class AnonymousUsageService : IAnonymousUsageService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly EcosystemDbContext _db;

    public AnonymousUsageService(EcosystemDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task RecordAsync(AnonymousUsageReportRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        string packages = JsonSerializer.Serialize(
            (request.Packages ?? [])
                .Select(p => new AnonymousUsagePackage(p.Id.Trim(), p.Version.Trim()))
                .DistinctBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
                .OrderBy(p => p.Id, StringComparer.OrdinalIgnoreCase),
            Json);

        AnonymousUsageReport? row = await _db.AnonymousUsageReports
            .FirstOrDefaultAsync(x => x.AnonymousId == request.AnonymousId, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            row = new AnonymousUsageReport
            {
                AnonymousId = request.AnonymousId,
                Environment = AnonymousUsageRules.NormalizeEnvironment(request.Environment),
                PackagesJson = packages,
                FirstSeenUtc = now,
            };
            _db.AnonymousUsageReports.Add(row);
        }

        row.UmbracoVersion = request.UmbracoVersion?.Trim();
        row.HubVersion = request.HubVersion?.Trim();
        row.Environment = AnonymousUsageRules.NormalizeEnvironment(request.Environment);
        row.PackagesJson = packages;
        row.LastSeenUtc = now;
        row.ReportCount++;

        try
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Two servers of one site reported at the same moment: the other insert won; this report adds nothing.
        }
    }

    public async Task<AdminUsageSummaryDto> SummarizeAsync(int days, CancellationToken cancellationToken = default)
    {
        days = Math.Clamp(days, 1, 365);
        DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddDays(-days);
        int allTime = await _db.AnonymousUsageReports.CountAsync(cancellationToken).ConfigureAwait(false);

        List<AnonymousUsageReport> active;
        if (_db.Database.IsSqlServer())
        {
            active = await _db.AnonymousUsageReports.AsNoTracking()
                .Where(x => x.LastSeenUtc >= cutoff)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }
        else
        {
            // SQLite cannot compare DateTimeOffset server-side (see PRODUCTION-OPERATIONS: DateTimeOffset).
            active = (await _db.AnonymousUsageReports.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false))
                .Where(x => x.LastSeenUtc >= cutoff)
                .ToList();
        }

        List<(AnonymousUsageReport Row, AnonymousUsagePackage[] Packages)> parsed = active
            .Select(r => (r, Parse(r.PackagesJson)))
            .ToList();

        List<AdminUsagePackageDto> packages = parsed
            .SelectMany(x => x.Packages)
            .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AdminUsagePackageDto
            {
                PackageId = g.First().Id,
                Sites = g.Count(),
                Versions = Count(g.Select(p => p.Version)),
            })
            .OrderByDescending(p => p.Sites)
            .ThenBy(p => p.PackageId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new AdminUsageSummaryDto
        {
            Days = days,
            ActiveSites = active.Count,
            AllTimeSites = allTime,
            Packages = packages,
            UmbracoMajors = Count(active.Select(r => AnonymousUsageRules.Major(r.UmbracoVersion))),
            Environments = Count(active.Select(r => r.Environment)),
        };
    }

    private static List<AdminUsageCountDto> Count(IEnumerable<string> values) =>
        values
            .GroupBy(v => v, StringComparer.OrdinalIgnoreCase)
            .Select(g => new AdminUsageCountDto { Name = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static AnonymousUsagePackage[] Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AnonymousUsagePackage[]>(json, Json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}
