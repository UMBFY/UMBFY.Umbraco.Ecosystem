using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaOperationStore : IMediaOperationStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaOperationStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task<MediaOperationDto> CreateAsync(
        MediaOperationDto operation,
        IEnumerable<MediaOperationItemDto> items,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (operation.OperationKey == Guid.Empty)
            operation.OperationKey = Guid.NewGuid();

        if (operation.StartedUtc == default)
            operation.StartedUtc = DateTime.UtcNow;

        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        db.Insert(operation);

        int total = 0;
        foreach (MediaOperationItemDto item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            item.OperationKey = operation.OperationKey;
            db.Insert(item);
            total++;
        }

        if (operation.TotalCount != total)
        {
            operation.TotalCount = total;
            db.Update(operation);
        }

        scope.Complete();
        return Task.FromResult(operation);
    }

    public Task<MediaOperationDto?> GetAsync(Guid operationKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaOperationDto? dto = scope.Database.FirstOrDefault<MediaOperationDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.OperationTableName} WHERE operationKey = @0",
            operationKey);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<IReadOnlyList<MediaOperationItemDto>> ListItemsAsync(
        Guid operationKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<MediaOperationItemDto> rows = scope.Database.Fetch<MediaOperationItemDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.OperationItemTableName} WHERE operationKey = @0 ORDER BY id ASC",
            operationKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaOperationItemDto>>(rows);
    }

    public Task UpdateStatusAsync(
        Guid operationKey,
        string status,
        int successCount,
        int failureCount,
        string? sanitizedSummary,
        bool completed,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaOperationDto? dto = db.FirstOrDefault<MediaOperationDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.OperationTableName} WHERE operationKey = @0",
            operationKey);

        if (dto is not null)
        {
            dto.Status = status;
            dto.SuccessCount = successCount;
            dto.FailureCount = failureCount;
            dto.SanitizedSummary = sanitizedSummary;
            if (completed && dto.CompletedUtc is null)
                dto.CompletedUtc = DateTime.UtcNow;
            db.Update(dto);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpdateItemAsync(
        Guid operationKey,
        Guid mediaKey,
        string status,
        string? errorCode,
        string? detail,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        var db = scope.Database;

        MediaOperationItemDto? dto = db.FirstOrDefault<MediaOperationItemDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.OperationItemTableName} WHERE operationKey = @0 AND mediaKey = @1",
            operationKey,
            mediaKey);

        if (dto is not null)
        {
            dto.Status = status;
            dto.ErrorCode = errorCode;
            dto.Detail = detail;
            db.Update(dto);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<bool> RequestCancelAsync(Guid operationKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        int affected = scope.Database.Execute(
            $"UPDATE {MediaOrderPersistenceConstants.OperationTableName} SET cancelRequested = @0 WHERE operationKey = @1",
            true,
            operationKey);
        scope.Complete();
        return Task.FromResult(affected > 0);
    }

    public Task<bool> IsCancelRequestedAsync(Guid operationKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaOperationDto? dto = scope.Database.FirstOrDefault<MediaOperationDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.OperationTableName} WHERE operationKey = @0",
            operationKey);
        scope.Complete();
        return Task.FromResult(dto?.CancelRequested ?? false);
    }
}
