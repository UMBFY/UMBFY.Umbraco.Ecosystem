using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Abstractions;

public interface ICatalogService
{
    Task<IReadOnlyList<PortalProductDto>> ListActiveProductsAsync(CancellationToken cancellationToken = default);

    Task<PortalProductDto?> GetProductAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPlanDto>> ListPlansAsync(Guid productId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPriceDto>> ListPricesForPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<PortalPriceDto?> GetPriceAsync(Guid priceId, CancellationToken cancellationToken = default);
}
