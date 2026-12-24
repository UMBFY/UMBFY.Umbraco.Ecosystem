using System.Collections.Concurrent;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoPromotionRouteStore : IPromotionRouteStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoPromotionRouteStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<IReadOnlyList<PromotionRoute>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<PromotionRouteDto> rows = scope.Database.Fetch<PromotionRouteDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.PromotionRoutesTableName} ORDER BY createdUtc ASC");
        return Task.FromResult<IReadOnlyList<PromotionRoute>>(rows.Select(FromDto).ToArray());
    }

    public Task<PromotionRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        PromotionRouteDto? dto = scope.Database.SingleOrDefault<PromotionRouteDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.PromotionRoutesTableName} WHERE id = @0",
            id);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<PromotionRoute?> FindAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        PromotionRouteDto? dto = scope.Database.SingleOrDefault<PromotionRouteDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.PromotionRoutesTableName}
             WHERE sourceEnvironmentId = @0 AND targetEnvironmentId = @1
             """,
            sourceEnvironmentId,
            targetEnvironmentId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<PromotionRoute> UpsertAsync(PromotionRoute route, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(route, nameof(route));

        using IScope scope = _scopeProvider.CreateWriteScope();
        PromotionRouteDto? existing = scope.Database.SingleOrDefault<PromotionRouteDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.PromotionRoutesTableName}
             WHERE sourceEnvironmentId = @0 AND targetEnvironmentId = @1
             """,
            route.SourceEnvironmentId,
            route.TargetEnvironmentId);

        PromotionRouteDto dto = ToDto(route);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            dto.Id = existing.Id;
            dto.CreatedUtc = existing.CreatedUtc;
            dto.CreatedBy = existing.CreatedBy;
            scope.Database.Update(dto);
            route = FromDto(dto);
        }

        scope.Complete();
        return Task.FromResult(route);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {EnvironmentManagerConstants.PromotionRoutesTableName} WHERE id = @0",
            id);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }

    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        return Task.FromResult(scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.PromotionRoutesTableName}"));
    }

    private static PromotionRouteDto ToDto(PromotionRoute route) =>
        new()
        {
            Id = route.Id,
            SourceEnvironmentId = route.SourceEnvironmentId,
            TargetEnvironmentId = route.TargetEnvironmentId,
            IsEnabled = route.IsEnabled,
            CreatedUtc = route.CreatedUtc.UtcDateTime,
            CreatedBy = route.CreatedBy,
        };

    private static PromotionRoute FromDto(PromotionRouteDto dto) =>
        new(
            dto.Id,
            dto.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            dto.IsEnabled,
            new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)),
            dto.CreatedBy);
}

/// <summary>In-memory promotion route store for unit tests.</summary>
public sealed class InMemoryPromotionRouteStore : IPromotionRouteStore
{
    private readonly ConcurrentDictionary<Guid, PromotionRoute> _items = new();

    public Task<IReadOnlyList<PromotionRoute>> ListAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<PromotionRoute>>(
            _items.Values.OrderBy(r => r.CreatedUtc).ToArray());
    }

    public Task<PromotionRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _items.TryGetValue(id, out PromotionRoute? route);
        return Task.FromResult(route);
    }

    public Task<PromotionRoute?> FindAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PromotionRoute? match = _items.Values.FirstOrDefault(r =>
            r.SourceEnvironmentId == sourceEnvironmentId && r.TargetEnvironmentId == targetEnvironmentId);
        return Task.FromResult(match);
    }

    public Task<PromotionRoute> UpsertAsync(PromotionRoute route, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PromotionRoute? existing = _items.Values.FirstOrDefault(r =>
            r.SourceEnvironmentId == route.SourceEnvironmentId
            && r.TargetEnvironmentId == route.TargetEnvironmentId);

        if (existing is not null)
        {
            var updated = new PromotionRoute(
                existing.Id,
                existing.SourceEnvironmentId,
                existing.TargetEnvironmentId,
                route.IsEnabled,
                existing.CreatedUtc,
                existing.CreatedBy);
            _items[existing.Id] = updated;
            return Task.FromResult(updated);
        }

        _items[route.Id] = route;
        return Task.FromResult(route);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_items.TryRemove(id, out _));
    }

    public Task<int> CountAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_items.Count);
    }
}
