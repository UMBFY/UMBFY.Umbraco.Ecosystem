using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaOperationStore
{
    Task<MediaOperationDto> CreateAsync(
        MediaOperationDto operation,
        IEnumerable<MediaOperationItemDto> items,
        CancellationToken cancellationToken = default);

    Task<MediaOperationDto?> GetAsync(Guid operationKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaOperationItemDto>> ListItemsAsync(
        Guid operationKey,
        CancellationToken cancellationToken = default);

    Task UpdateStatusAsync(
        Guid operationKey,
        string status,
        int successCount,
        int failureCount,
        string? sanitizedSummary,
        bool completed,
        CancellationToken cancellationToken = default);

    Task UpdateItemAsync(
        Guid operationKey,
        Guid mediaKey,
        string status,
        string? errorCode,
        string? detail,
        CancellationToken cancellationToken = default);

    Task<bool> RequestCancelAsync(Guid operationKey, CancellationToken cancellationToken = default);

    Task<bool> IsCancelRequestedAsync(Guid operationKey, CancellationToken cancellationToken = default);
}
