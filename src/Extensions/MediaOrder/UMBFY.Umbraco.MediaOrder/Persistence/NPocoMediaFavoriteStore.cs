using NPoco;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaFavoriteStore : IMediaFavoriteStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaFavoriteStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task AddAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (userKey == Guid.Empty || mediaKey == Guid.Empty)
            return Task.CompletedTask;

        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaFavoriteDto? existing = db.FirstOrDefault<MediaFavoriteDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0 AND mediaKey = @1",
            userKey,
            mediaKey);

        if (existing is null)
        {
            db.Insert(new MediaFavoriteDto
            {
                UserKey = userKey,
                MediaKey = mediaKey,
                CreatedUtc = DateTime.UtcNow,
            });
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task RemoveAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"DELETE FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0 AND mediaKey = @1",
            userKey,
            mediaKey);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> IsFavoriteAsync(Guid userKey, Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long count = scope.Database.ExecuteScalar<long>(
            $"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0 AND mediaKey = @1",
            userKey,
            mediaKey);
        scope.Complete();
        return Task.FromResult(count > 0);
    }

    public Task<IReadOnlyList<Guid>> FilterFavoritesAsync(
        Guid userKey,
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] keys = mediaKeys.Distinct().Where(k => k != Guid.Empty).ToArray();
        if (userKey == Guid.Empty || keys.Length == 0)
            return Task.FromResult<IReadOnlyList<Guid>>([]);

        using var scope = _scopeProvider.CreateScope();
        // Explicit column DTO projection — never materialize bare Guid columns across SQLite/SQL Server.
        List<GuidKeyDto> rows = scope.Database.Fetch<GuidKeyDto>(
            $"SELECT mediaKey FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0 AND mediaKey IN (@1)",
            userKey,
            keys);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<Guid>>(rows.Select(r => r.MediaKey).ToArray());
    }

    public Task<(IReadOnlyList<MediaFavoriteDto> Items, long Total)> ListByUserAsync(
        Guid userKey,
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        long total = db.ExecuteScalar<long>(
            $"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0",
            userKey);

        var pageSql = new Sql(
            $"SELECT * FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0 ORDER BY createdUtc DESC, id DESC",
            userKey);

        List<MediaFavoriteDto> items = db.SkipTake<MediaFavoriteDto>(Math.Max(0, skip), Math.Max(1, take), pageSql);
        scope.Complete();
        return Task.FromResult<(IReadOnlyList<MediaFavoriteDto>, long)>((items, total));
    }

    public Task<IReadOnlyList<Guid>> ListMediaKeysByUserAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<GuidKeyDto> rows = scope.Database.Fetch<GuidKeyDto>(
            $"SELECT mediaKey FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE userKey = @0",
            userKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<Guid>>(rows.Select(r => r.MediaKey).ToArray());
    }

    public Task DeleteByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"DELETE FROM {MediaOrderPersistenceConstants.FavoriteTableName} WHERE mediaKey = @0",
            mediaKey);
        scope.Complete();
        return Task.CompletedTask;
    }
}
