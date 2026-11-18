using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaFolderPreferenceStore : IMediaFolderPreferenceStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaFolderPreferenceStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task<MediaFolderPreferenceDto?> GetAsync(
        Guid folderKey,
        Guid? userKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaFolderPreferenceDto? dto = Find(scope.Database, folderKey, userKey);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<MediaFolderPreferenceDto> UpsertAsync(MediaFolderPreferenceDto dto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaFolderPreferenceDto? existing = Find(db, dto.FolderKey, dto.UserKey);
        dto.UpdatedUtc = DateTime.UtcNow;

        if (existing is null)
        {
            db.Insert(dto);
        }
        else
        {
            existing.SortField = dto.SortField;
            existing.SortDirection = dto.SortDirection;
            existing.ViewMode = dto.ViewMode;
            existing.UpdatedUtc = dto.UpdatedUtc;
            db.Update(existing);
            dto = existing;
        }

        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<bool> DeleteAsync(Guid folderKey, Guid? userKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        int affected = userKey.HasValue
            ? scope.Database.Execute(
                $"DELETE FROM {MediaOrderPersistenceConstants.FolderPreferenceTableName} WHERE folderKey = @0 AND userKey = @1",
                folderKey,
                userKey.Value)
            : scope.Database.Execute(
                $"DELETE FROM {MediaOrderPersistenceConstants.FolderPreferenceTableName} WHERE folderKey = @0 AND userKey IS NULL",
                folderKey);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }

    private static MediaFolderPreferenceDto? Find(IUmbracoDatabase db, Guid folderKey, Guid? userKey) =>
        userKey.HasValue
            ? db.FirstOrDefault<MediaFolderPreferenceDto>(
                $"SELECT * FROM {MediaOrderPersistenceConstants.FolderPreferenceTableName} WHERE folderKey = @0 AND userKey = @1",
                folderKey,
                userKey.Value)
            : db.FirstOrDefault<MediaFolderPreferenceDto>(
                $"SELECT * FROM {MediaOrderPersistenceConstants.FolderPreferenceTableName} WHERE folderKey = @0 AND userKey IS NULL",
                folderKey);
}
