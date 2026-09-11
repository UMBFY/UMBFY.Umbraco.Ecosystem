using UMBFY.Ecosystem.Domain.Entities;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface IPackageCatalogService
{
    Task<IReadOnlyList<CatalogPackage>> ListAsync(CancellationToken cancellationToken = default);

    Task<CatalogPackage?> GetAsync(string packageId, CancellationToken cancellationToken = default);
}
