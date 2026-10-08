using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IPromotionRouteStore
{
    Task<IReadOnlyList<PromotionRoute>> ListAsync(CancellationToken cancellationToken = default);

    Task<PromotionRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PromotionRoute?> FindAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);

    Task<PromotionRoute> UpsertAsync(PromotionRoute route, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<int> CountAsync(CancellationToken cancellationToken = default);
}
