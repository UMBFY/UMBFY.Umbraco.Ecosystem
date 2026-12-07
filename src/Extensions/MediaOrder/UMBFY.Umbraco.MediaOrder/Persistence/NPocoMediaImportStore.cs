using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaImportStore : IMediaImportStore
{
    private const string Ops = MediaOrderPersistenceConstants.ImportTableName;
    private const string Items = MediaOrderPersistenceConstants.ImportItemTableName;

    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaImportStore(IScopeProvider scopeProvider) => _scopeProvider = scopeProvider;

    public Task<MediaImportDto?> GetAsync(Guid operationKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        MediaImportDto? dto = scope.Database.FirstOrDefault<MediaImportDto>(
            $"SELECT * FROM {Ops} WHERE operationKey = @0",
            operationKey);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<(MediaImportDto Operation, bool Created)> CreateAsync(
        MediaImportDto operation,
        IReadOnlyCollection<MediaImportItemDto> items,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaImportDto? existing = db.FirstOrDefault<MediaImportDto>(
            $"SELECT * FROM {Ops} WHERE operationKey = @0",
            operation.OperationKey);
        if (existing is not null)
        {
            scope.Complete();
            return Task.FromResult((existing, false));
        }

        db.Insert(operation);
        foreach (MediaImportItemDto item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            item.OperationKey = operation.OperationKey;
            db.Insert(item);
        }

        scope.Complete();
        return Task.FromResult((operation, true));
    }

    public Task<IReadOnlyList<MediaImportItemDto>> ListItemsAsync(
        Guid operationKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        List<MediaImportItemDto> rows = scope.Database.Fetch<MediaImportItemDto>(
            $"SELECT * FROM {Items} WHERE operationKey = @0 ORDER BY id ASC",
            operationKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaImportItemDto>>(rows);
    }

    public Task<MediaImportItemDto?> GetItemAsync(
        Guid operationKey,
        string clientItemId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        MediaImportItemDto? row = scope.Database.FirstOrDefault<MediaImportItemDto>(
            $"SELECT * FROM {Items} WHERE operationKey = @0 AND clientItemId = @1",
            operationKey,
            clientItemId);
        scope.Complete();
        return Task.FromResult(row);
    }

    public Task UpdateItemAsync(MediaImportItemDto item, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        item.UpdatedUtc = DateTime.UtcNow;
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Update(item);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpdateAsync(MediaImportDto operation, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Update(operation);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MediaImportDto>> ListRecentAsync(
        Guid userKey,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        List<MediaImportDto> rows = scope.Database
            .SkipTake<MediaImportDto>(
                0,
                Math.Clamp(take, 1, 100),
                new NPoco.Sql($"SELECT * FROM {Ops} WHERE initiatedBy = @0 ORDER BY startedUtc DESC, id DESC", userKey));
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaImportDto>>(rows);
    }

    public Task<bool> HasRunningImportAsync(DateTime sinceUtc, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        int count = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {Ops} WHERE status = @0 AND startedUtc > @1",
            MediaImportStatus.Running,
            sinceUtc);
        scope.Complete();
        return Task.FromResult(count > 0);
    }
}
