using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public interface IMediaMetadataStore
{
    Task UpsertAsync(MediaMetadataIndexDto dto, CancellationToken cancellationToken = default);

    Task UpsertManyAsync(IEnumerable<MediaMetadataIndexDto> dtos, CancellationToken cancellationToken = default);

    Task DeleteByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default);

    Task<MediaMetadataIndexDto?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaMetadataIndexDto>> GetByMediaKeysAsync(
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default);

    Task<(IReadOnlyList<MediaMetadataIndexDto> Items, long Total)> QueryAsync(
        MediaMetadataQuery query,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaMetadataIndexDto>> GetHashPendingAsync(
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<string, int>> CountByMediaTypeAsync(CancellationToken cancellationToken = default);

    Task<long> SumFileSizeAsync(CancellationToken cancellationToken = default);

    Task<long> CountAsync(CancellationToken cancellationToken = default);

    Task<long> CountMissingMetadataAsync(CancellationToken cancellationToken = default);

    Task<long> CountLargeFilesAsync(long thresholdBytes, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(string ContentHash, int Count, long TotalBytes)>> GetDuplicateGroupsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    Task<long> CountDuplicateGroupsAsync(CancellationToken cancellationToken = default);

    Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default);

    Task<string?> GetMetaAsync(string key, CancellationToken cancellationToken = default);
}

public sealed class MediaMetadataQuery
{
    public Guid? ParentKey { get; init; }

    public bool IncludeDescendants { get; init; }

    public string? Search { get; init; }

    public string SortField { get; init; } = MediaOrderSortField.CreateDate;

    public string SortDirection { get; init; } = MediaOrderSortDirection.Descending;

    public int Skip { get; init; }

    public int Take { get; init; } = 25;

    public IReadOnlyList<string>? MediaTypeAliases { get; init; }

    public IReadOnlyList<string>? Extensions { get; init; }

    public IReadOnlyList<string>? MimeTypes { get; init; }

    public long? MinFileSizeBytes { get; init; }

    public long? MaxFileSizeBytes { get; init; }

    public DateTime? CreatedAfterUtc { get; init; }

    public DateTime? CreatedBeforeUtc { get; init; }

    public DateTime? UpdatedAfterUtc { get; init; }

    public DateTime? UpdatedBeforeUtc { get; init; }

    public int? MinWidth { get; init; }

    public int? MaxWidth { get; init; }

    public int? MinHeight { get; init; }

    public int? MaxHeight { get; init; }

    public int? AspectRatio { get; init; }

    public bool? AnimatedOnly { get; init; }

    public bool? MissingMetadataOnly { get; init; }

    public bool? ExactDuplicatesOnly { get; init; }

    public IReadOnlyList<Guid>? RestrictToMediaKeys { get; init; }

    public IReadOnlyList<Guid>? FavoriteMediaKeys { get; init; }

    public bool FavoritesOnly { get; init; }
}
