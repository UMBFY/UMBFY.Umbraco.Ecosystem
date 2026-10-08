using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

public sealed class PromotionRouteService : IPromotionRouteService
{
    private readonly IPromotionRouteStore _store;
    private readonly IEnvironmentRegistry _registry;

    public PromotionRouteService(IPromotionRouteStore store, IEnvironmentRegistry registry)
    {
        _store = Ensure.NotNull(store, nameof(store));
        _registry = Ensure.NotNull(registry, nameof(registry));
    }

    public Task<IReadOnlyList<PromotionRoute>> ListRoutesAsync(CancellationToken cancellationToken = default) =>
        _store.ListAsync(cancellationToken);

    public async Task<PromotionRoute> UpsertRouteAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        bool isEnabled,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        if (sourceEnvironmentId == Guid.Empty || targetEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Source and target environment ids are required.");
        }

        if (sourceEnvironmentId == targetEnvironmentId)
        {
            throw new InvalidOperationException("Self-promotion routes are not allowed.");
        }

        if (await _registry.GetByIdAsync(sourceEnvironmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new InvalidOperationException($"Source environment '{sourceEnvironmentId:D}' was not found.");
        }

        if (await _registry.GetByIdAsync(targetEnvironmentId, cancellationToken).ConfigureAwait(false) is null)
        {
            throw new InvalidOperationException($"Target environment '{targetEnvironmentId:D}' was not found.");
        }

        var route = new PromotionRoute(
            Guid.NewGuid(),
            sourceEnvironmentId,
            targetEnvironmentId,
            isEnabled,
            DateTimeOffset.UtcNow,
            actor);

        return await _store.UpsertAsync(route, cancellationToken).ConfigureAwait(false);
    }

    public Task<bool> DeleteRouteAsync(Guid id, CancellationToken cancellationToken = default) =>
        _store.DeleteAsync(id, cancellationToken);

    public async Task<PromotionRouteValidation> ValidateRouteAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        if (sourceEnvironmentId == targetEnvironmentId)
        {
            return PromotionRouteValidation.SelfPromotionDenied();
        }

        int count = await _store.CountAsync(cancellationToken).ConfigureAwait(false);
        if (count == 0)
        {
            return PromotionRouteValidation.AllowedBackwardsCompat();
        }

        PromotionRoute? route = await _store
            .FindAsync(sourceEnvironmentId, targetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);

        if (route is not null && route.IsEnabled)
        {
            return PromotionRouteValidation.Allowed();
        }

        // Routes exist but this pair is not configured — warn, still allow (optional gate).
        return PromotionRouteValidation.NoRouteConfigured();
    }
}
