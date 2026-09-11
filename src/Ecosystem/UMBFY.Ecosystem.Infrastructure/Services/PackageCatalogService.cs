using Microsoft.EntityFrameworkCore;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class PackageCatalogService : IPackageCatalogService
{
    private readonly EcosystemDbContext _db;

    public PackageCatalogService(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<IReadOnlyList<CatalogPackage>> ListAsync(CancellationToken cancellationToken = default) =>
        await _db.CatalogPackages.AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<CatalogPackage?> GetAsync(string packageId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return _db.CatalogPackages.AsNoTracking()
            .FirstOrDefaultAsync(x => x.PackageId == packageId, cancellationToken);
    }
}
