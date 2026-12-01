using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <inheritdoc />
public sealed class PackageCatalogSyncService : IPackageCatalogSyncService
{
    private readonly EcosystemDbContext _db;
    private readonly IPackageFeed _feed;
    private readonly IAdminAuditService _audit;
    private readonly EcosystemPackageFeedOptions _options;
    private readonly ILogger<PackageCatalogSyncService> _logger;

    public PackageCatalogSyncService(
        EcosystemDbContext db,
        IPackageFeed feed,
        IAdminAuditService audit,
        IOptions<EcosystemPackageFeedOptions> options,
        ILogger<PackageCatalogSyncService> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _feed = feed ?? throw new ArgumentNullException(nameof(feed));
        _audit = audit ?? throw new ArgumentNullException(nameof(audit));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PackageCatalogSyncResult> SyncAsync(
        Guid? operatorId = null,
        string? operatorEmail = null,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<PublishedPackage> published = await _feed
            .ListPublishedAsync(cancellationToken)
            .ConfigureAwait(false);

        if (published.Count == 0)
        {
            // Either nothing is published or the prefix matches nothing. Removing catalogue entries
            // on an empty answer would let one odd response erase the catalogue, so nothing is
            // deleted here, ever.
            _logger.LogInformation("Package feed returned no packages under the configured prefix.");
            return default;
        }

        Dictionary<string, CatalogPackage> existing = await _db.CatalogPackages
            .ToDictionaryAsync(x => x.PackageId, StringComparer.OrdinalIgnoreCase, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = DateTimeOffset.UtcNow;
        int added = 0;
        int updated = 0;

        foreach (PublishedPackage package in published)
        {
            if (!existing.TryGetValue(package.PackageId, out CatalogPackage? row))
            {
                _db.CatalogPackages.Add(new CatalogPackage
                {
                    PackageId = package.PackageId,
                    Name = package.Title ?? package.PackageId,
                    Description = package.Description,
                    LatestStableVersion = package.LatestVersion,
                    DocumentationUrl = package.ProjectUrl,
                    Status = CatalogPackageStatus.Active,
                    CreatedUtc = now,
                    UpdatedUtc = now,
                });
                added++;
                continue;
            }

            // Only the facts are refreshed. An operator may have written a better name or
            // description than the nuspec carries, and a sync that overwrote their words every few
            // hours would make the catalogue unusable to edit.
            if (!string.Equals(row.LatestStableVersion, package.LatestVersion, StringComparison.Ordinal))
            {
                row.LatestStableVersion = package.LatestVersion;
                row.UpdatedUtc = now;
                updated++;
            }
        }

        int draftsCreated = 0;
        int skipped = 0;
        if (_options.CreateDraftProducts)
        {
            (draftsCreated, skipped) = await CreateMissingDraftProductsAsync(published, now, cancellationToken)
                .ConfigureAwait(false);
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (operatorId is Guid id && !string.IsNullOrWhiteSpace(operatorEmail))
        {
            await _audit.WriteAsync(
                    id,
                    operatorEmail,
                    "PackageCatalogSynced",
                    "CatalogPackage",
                    targetId: null,
                    AdminAuditOutcome.Succeeded,
                    detailJson: $$"""{"discovered":{{published.Count}},"added":{{added}},"updated":{{updated}},"draftProducts":{{draftsCreated}}}""",
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        return new PackageCatalogSyncResult(published.Count, added, updated, draftsCreated, skipped);
    }

    private async Task<(int Created, int Skipped)> CreateMissingDraftProductsAsync(
        IReadOnlyList<PublishedPackage> published,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        // Any product for the package counts, retired included. Retiring the product is how an
        // operator says "this package is not something we sell" -- a contracts library, say -- and
        // the sync must not keep proposing it every few hours.
        HashSet<string> alreadyHasProduct = (await _db.Products
                .Where(x => x.PackageId != null)
                .Select(x => x.PackageId!)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        HashSet<string> takenCodes = (await _db.Products
                .Select(x => x.Code)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        int created = 0;
        int skipped = 0;
        foreach (PublishedPackage package in published)
        {
            if (alreadyHasProduct.Contains(package.PackageId))
            {
                skipped++;
                continue;
            }

            string code = CodeFor(package.PackageId, takenCodes);
            _db.Products.Add(new Product
            {
                Id = Guid.NewGuid(),
                Code = code,
                Sku = code.ToUpperInvariant(),
                Name = package.Title ?? package.PackageId,
                Description = package.Description,
                PackageId = package.PackageId,
                DocumentationUrl = package.ProjectUrl,
                // A draft sells nothing. It waits for an operator to add a plan and a price, which
                // are commercial decisions a package feed knows nothing about.
                Status = ProductCatalogStatus.Draft,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
            takenCodes.Add(code);
            alreadyHasProduct.Add(package.PackageId);
            created++;
        }

        return (created, skipped);
    }

    /// <summary>A code from the package id's last segment, kept unique against what exists.</summary>
    private static string CodeFor(string packageId, HashSet<string> taken)
    {
        string tail = packageId.Split('.').LastOrDefault() ?? packageId;
        var builder = new System.Text.StringBuilder(tail.Length + 8);
        foreach (char c in tail)
        {
            if (char.IsAsciiLetterOrDigit(c))
            {
                builder.Append(char.ToLowerInvariant(c));
            }
            else if (builder.Length > 0 && builder[^1] != '-')
            {
                builder.Append('-');
            }
        }

        string baseCode = builder.ToString().Trim('-');
        if (baseCode.Length < 2)
        {
            baseCode = "package";
        }

        string code = baseCode;
        int suffix = 2;
        while (taken.Contains(code))
        {
            code = $"{baseCode}-{suffix++}";
        }

        return code;
    }
}
