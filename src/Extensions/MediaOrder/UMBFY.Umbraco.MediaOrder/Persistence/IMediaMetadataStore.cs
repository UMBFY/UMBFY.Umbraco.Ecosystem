using UMBFY.Umbraco.MediaOrder.Authorization;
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

    Task<IReadOnlyDictionary<string, int>> CountByMediaTypeAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MediaTypeStats>> GetTypeStatsAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<long> SumFileSizeAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<long> CountAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<long> CountMissingMetadataAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<long> CountLargeFilesAsync(long thresholdBytes, MediaAccessScope scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<(string ContentHash, int Count, long TotalBytes)>> GetDuplicateGroupsAsync(
        int skip,
        int take,
        MediaAccessScope scope,
        CancellationToken cancellationToken = default);

    Task<long> CountDuplicateGroupsAsync(MediaAccessScope scope, CancellationToken cancellationToken = default);

    /// <summary>How many indexed files inside <paramref name="scope"/> have each of the given SHA-256 hashes.</summary>
    Task<IReadOnlyDictionary<string, int>> CountByContentHashAsync(
        IReadOnlyCollection<string> contentHashes,
        MediaAccessScope scope,
        CancellationToken cancellationToken = default);

    /// <summary>Records the result of hashing one file without touching its other indexed fields.</summary>
    Task UpdateHashAsync(
        Guid mediaKey,
        string? contentHash,
        string? hashAlgorithm,
        string? fileFingerprint,
        string? errorCode,
        CancellationToken cancellationToken = default);

    /// <summary>Whole-index health counters (not user-scoped; index administration only).</summary>
    Task<MediaIndexHealthCounts> GetHealthCountsAsync(CancellationToken cancellationToken = default);

    /// <summary>Rewrites the path of every row below a moved folder.</summary>
    Task<int> ReplacePathPrefixAsync(string oldPath, string newPath, CancellationToken cancellationToken = default);

    /// <summary>Keys of rows not visited since <paramref name="cutoffUtc"/> (candidates for stale-row reconciliation).</summary>
    Task<IReadOnlyList<Guid>> GetKeysNotIndexedSinceAsync(DateTime cutoffUtc, int take, CancellationToken cancellationToken = default);

    Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default);

    Task<string?> GetMetaAsync(string key, CancellationToken cancellationToken = default);
}

public sealed class MediaMetadataQuery
{
    /// <summary>Visible part of the media tree; defaults to nothing so a caller cannot forget to scope.</summary>
    public MediaAccessScope Scope { get; init; } = MediaAccessScope.None;

    /// <summary>Path of <see cref="ParentKey"/>, required when <see cref="IncludeDescendants"/> is true.</summary>
    public string? DescendantOfPath { get; init; }

    /// <summary>Include folder rows (default: files only).</summary>
    public bool IncludeFolders { get; init; }

    /// <summary>Only items created by this folder import.</summary>
    public Guid? ImportOperationKey { get; init; }

    /// <summary>Only items with one of these content hashes.</summary>
    public IReadOnlyList<string>? ContentHashes { get; init; }

    /// <summary>Only items whose last indexing attempt failed or whose file could not be hashed.</summary>
    public bool? IndexFailedOnly { get; init; }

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

public sealed record MediaTypeStats(string MediaTypeAlias, int Count, long TotalBytes);

public sealed record MediaIndexHealthCounts(
    long Files,
    long Folders,
    long HashPending,
    long Failed,
    long WithoutPath,
    long Trashed,
    DateTime? LastIndexedUtc);
