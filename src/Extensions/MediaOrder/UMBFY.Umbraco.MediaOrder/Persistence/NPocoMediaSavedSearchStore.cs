using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaSavedSearchStore : IMediaSavedSearchStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaSavedSearchStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task<MediaSavedSearchDto> CreateAsync(MediaSavedSearchDto dto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (dto.SearchKey == Guid.Empty)
            dto.SearchKey = Guid.NewGuid();

        DateTime now = DateTime.UtcNow;
        dto.CreatedUtc = now;
        dto.UpdatedUtc = now;

        using var scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(dto);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<bool> UpdateAsync(MediaSavedSearchDto dto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaSavedSearchDto? existing = db.FirstOrDefault<MediaSavedSearchDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.SavedSearchTableName} WHERE searchKey = @0 AND userKey = @1",
            dto.SearchKey,
            dto.UserKey);

        if (existing is null)
        {
            scope.Complete();
            return Task.FromResult(false);
        }

        existing.Name = dto.Name;
        existing.DefinitionJson = dto.DefinitionJson;
        existing.UpdatedUtc = DateTime.UtcNow;
        db.Update(existing);

        scope.Complete();
        return Task.FromResult(true);
    }

    public Task<bool> DeleteAsync(Guid searchKey, Guid userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"DELETE FROM {MediaOrderPersistenceConstants.SavedSearchTableName} WHERE searchKey = @0 AND userKey = @1",
            searchKey,
            userKey);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }

    public Task<MediaSavedSearchDto?> GetAsync(Guid searchKey, Guid userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaSavedSearchDto? dto = scope.Database.FirstOrDefault<MediaSavedSearchDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.SavedSearchTableName} WHERE searchKey = @0 AND userKey = @1",
            searchKey,
            userKey);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<IReadOnlyList<MediaSavedSearchDto>> ListByUserAsync(Guid userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<MediaSavedSearchDto> rows = scope.Database.Fetch<MediaSavedSearchDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.SavedSearchTableName} WHERE userKey = @0 ORDER BY name ASC, id ASC",
            userKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaSavedSearchDto>>(rows);
    }
}
