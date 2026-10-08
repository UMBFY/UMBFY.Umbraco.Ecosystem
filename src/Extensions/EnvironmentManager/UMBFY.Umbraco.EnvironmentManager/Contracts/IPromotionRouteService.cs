using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IPromotionRouteService
{
    Task<IReadOnlyList<PromotionRoute>> ListRoutesAsync(CancellationToken cancellationToken = default);

    Task<PromotionRoute> UpsertRouteAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        bool isEnabled,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteRouteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<PromotionRouteValidation> ValidateRouteAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);
}
