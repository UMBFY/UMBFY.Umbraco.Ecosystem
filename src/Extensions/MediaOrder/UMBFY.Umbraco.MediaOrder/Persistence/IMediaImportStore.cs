using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

/// <summary>Persistence for Smart Folder Import runs (choices, counts and per-item outcomes; never file data).</summary>
public interface IMediaImportStore
{
    Task<MediaImportDto?> GetAsync(Guid operationKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates the run and its items, or returns the existing run unchanged when <paramref name="operation"/>'s key
    /// already exists (a retried start never duplicates rows).
    /// </summary>
    Task<(MediaImportDto Operation, bool Created)> CreateAsync(
        MediaImportDto operation,
        IReadOnlyCollection<MediaImportItemDto> items,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaImportItemDto>> ListItemsAsync(Guid operationKey, CancellationToken cancellationToken = default);

    Task<MediaImportItemDto?> GetItemAsync(Guid operationKey, string clientItemId, CancellationToken cancellationToken = default);

    Task UpdateItemAsync(MediaImportItemDto item, CancellationToken cancellationToken = default);

    Task UpdateAsync(MediaImportDto operation, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaImportDto>> ListRecentAsync(Guid userKey, int take, CancellationToken cancellationToken = default);

    /// <summary>True while an import started after <paramref name="sinceUtc"/> is still running (any user).</summary>
    Task<bool> HasRunningImportAsync(DateTime sinceUtc, CancellationToken cancellationToken = default);
}
