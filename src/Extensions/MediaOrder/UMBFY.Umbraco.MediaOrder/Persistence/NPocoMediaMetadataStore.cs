using NPoco;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.MediaOrder.Persistence;

public sealed class NPocoMediaMetadataStore : IMediaMetadataStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoMediaMetadataStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task UpsertAsync(MediaMetadataIndexDto dto, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        Upsert(scope.Database, dto);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpsertManyAsync(IEnumerable<MediaMetadataIndexDto> dtos, CancellationToken cancellationToken = default)
    {
        using var scope = _scopeProvider.CreateScope();
        foreach (MediaMetadataIndexDto dto in dtos)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Upsert(scope.Database, dto);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task DeleteByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        scope.Database.Execute(
            $"DELETE FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE mediaKey = @0",
            mediaKey);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<MediaMetadataIndexDto?> GetByMediaKeyAsync(Guid mediaKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaMetadataIndexDto? dto = scope.Database.FirstOrDefault<MediaMetadataIndexDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE mediaKey = @0",
            mediaKey);
        scope.Complete();
        return Task.FromResult(dto);
    }

    public Task<IReadOnlyList<MediaMetadataIndexDto>> GetByMediaKeysAsync(
        IEnumerable<Guid> mediaKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Guid[] keys = mediaKeys.Distinct().ToArray();
        if (keys.Length == 0)
            return Task.FromResult<IReadOnlyList<MediaMetadataIndexDto>>([]);

        using var scope = _scopeProvider.CreateScope();
        List<MediaMetadataIndexDto> rows = scope.Database.Fetch<MediaMetadataIndexDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE mediaKey IN (@0)",
            keys);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaMetadataIndexDto>>(rows);
    }

    public Task<(IReadOnlyList<MediaMetadataIndexDto> Items, long Total)> QueryAsync(
        MediaMetadataQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        Sql sql = BuildWhere(query);
        long total = db.ExecuteScalar<long>(
            new Sql($"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}").Append(sql));

        Sql pageSql = new Sql($"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName}")
            .Append(sql)
            .Append(BuildOrderBy(query.SortField, query.SortDirection));

        List<MediaMetadataIndexDto> items = db.SkipTake<MediaMetadataIndexDto>(query.Skip, query.Take, pageSql);
        scope.Complete();
        return Task.FromResult<(IReadOnlyList<MediaMetadataIndexDto>, long)>((items, total));
    }

    public Task<IReadOnlyList<MediaMetadataIndexDto>> GetHashPendingAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<MediaMetadataIndexDto> rows = scope.Database.Fetch<MediaMetadataIndexDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE indexStatus = @0 ORDER BY id ASC",
            MediaIndexStatus.HashPending);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaMetadataIndexDto>>(rows.Take(Math.Max(1, take)).ToArray());
    }

    public Task<IReadOnlyDictionary<string, int>> CountByMediaTypeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<TypeCountDto> rows = scope.Database.Fetch<TypeCountDto>(
            $"SELECT mediaTypeAlias AS MediaTypeAlias, COUNT(*) AS Cnt FROM {MediaOrderPersistenceConstants.MetadataTableName} GROUP BY mediaTypeAlias");
        scope.Complete();
        return Task.FromResult<IReadOnlyDictionary<string, int>>(
            rows.ToDictionary(r => r.MediaTypeAlias ?? string.Empty, r => r.Cnt, StringComparer.OrdinalIgnoreCase));
    }

    public Task<long> SumFileSizeAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long sum = scope.Database.ExecuteScalar<long?>(
            $"SELECT SUM(fileSizeBytes) FROM {MediaOrderPersistenceConstants.MetadataTableName}") ?? 0;
        scope.Complete();
        return Task.FromResult(sum);
    }

    public Task<long> CountAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long count = scope.Database.ExecuteScalar<long>(
            $"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}");
        scope.Complete();
        return Task.FromResult(count);
    }

    public Task<long> CountMissingMetadataAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long count = scope.Database.ExecuteScalar<long>(
            $"""
             SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}
             WHERE (fileSizeBytes IS NULL AND mediaTypeAlias <> 'Folder')
                OR (mediaTypeAlias LIKE '%Image%' AND (width IS NULL OR height IS NULL))
                OR extension IS NULL OR extension = ''
             """);
        scope.Complete();
        return Task.FromResult(count);
    }

    public Task<long> CountLargeFilesAsync(long thresholdBytes, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long count = scope.Database.ExecuteScalar<long>(
            $"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE fileSizeBytes IS NOT NULL AND fileSizeBytes >= @0",
            thresholdBytes);
        scope.Complete();
        return Task.FromResult(count);
    }

    public Task<IReadOnlyList<(string ContentHash, int Count, long TotalBytes)>> GetDuplicateGroupsAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        List<DuplicateGroupDto> rows = scope.Database.Fetch<DuplicateGroupDto>(
            $"""
             SELECT contentHash AS ContentHash, COUNT(*) AS Cnt, COALESCE(SUM(fileSizeBytes), 0) AS TotalBytes
             FROM {MediaOrderPersistenceConstants.MetadataTableName}
             WHERE contentHash IS NOT NULL AND contentHash <> ''
             GROUP BY contentHash
             HAVING COUNT(*) > 1
             ORDER BY Cnt DESC, ContentHash ASC
             """);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<(string, int, long)>>(
            rows.Skip(Math.Max(0, skip)).Take(Math.Max(1, take))
                .Select(r => (r.ContentHash ?? string.Empty, r.Cnt, r.TotalBytes))
                .ToArray());
    }

    public Task<long> CountDuplicateGroupsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        long count = scope.Database.ExecuteScalar<long>(
            $"""
             SELECT COUNT(*) FROM (
               SELECT contentHash
               FROM {MediaOrderPersistenceConstants.MetadataTableName}
               WHERE contentHash IS NOT NULL AND contentHash <> ''
               GROUP BY contentHash
               HAVING COUNT(*) > 1
             ) d
             """);
        scope.Complete();
        return Task.FromResult(count);
    }

    public Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        UpsertMeta(scope.Database, key, value);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<string?> GetMetaAsync(string key, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        MediaOrderMetaDto? row = scope.Database.FirstOrDefault<MediaOrderMetaDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetaTableName} WHERE metaKey = @0",
            key);
        scope.Complete();
        return Task.FromResult(row?.MetaValue);
    }

    private static void Upsert(IDatabase db, MediaMetadataIndexDto dto)
    {
        MediaMetadataIndexDto? existing = db.FirstOrDefault<MediaMetadataIndexDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE mediaKey = @0",
            dto.MediaKey);

        if (existing is null)
        {
            db.Insert(dto);
            return;
        }

        dto.Id = existing.Id;
        db.Update(dto);
    }

    private static void UpsertMeta(IDatabase db, string key, string? value)
    {
        MediaOrderMetaDto? existing = db.FirstOrDefault<MediaOrderMetaDto>(
            $"SELECT * FROM {MediaOrderPersistenceConstants.MetaTableName} WHERE metaKey = @0",
            key);

        if (existing is null)
        {
            db.Insert(new MediaOrderMetaDto { MetaKey = key, MetaValue = value });
            return;
        }

        existing.MetaValue = value;
        db.Update(existing);
    }

    private static Sql BuildWhere(MediaMetadataQuery query)
    {
        var sql = new Sql("WHERE 1=1");

        if (query.ParentKey.HasValue && !query.IncludeDescendants)
            sql.Append("AND parentKey = @0", query.ParentKey.Value);

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            string term = $"%{query.Search.Trim()}%";
            sql.Append(
                "AND (mediaName LIKE @0 OR extension LIKE @0 OR mimeType LIKE @0 OR mediaTypeAlias LIKE @0)",
                term);
        }

        if (query.MediaTypeAliases is { Count: > 0 })
            sql.Append("AND mediaTypeAlias IN (@0)", query.MediaTypeAliases.ToArray());

        if (query.Extensions is { Count: > 0 })
        {
            string[] normalized = query.Extensions
                .Select(e => e.TrimStart('.').ToLowerInvariant())
                .ToArray();
            sql.Append("AND lower(extension) IN (@0)", normalized);
        }

        if (query.MimeTypes is { Count: > 0 })
            sql.Append("AND mimeType IN (@0)", query.MimeTypes.ToArray());

        if (query.MinFileSizeBytes.HasValue)
            sql.Append("AND fileSizeBytes >= @0", query.MinFileSizeBytes.Value);

        if (query.MaxFileSizeBytes.HasValue)
            sql.Append("AND fileSizeBytes <= @0", query.MaxFileSizeBytes.Value);

        if (query.CreatedAfterUtc.HasValue)
            sql.Append("AND createDateUtc >= @0", query.CreatedAfterUtc.Value);

        if (query.CreatedBeforeUtc.HasValue)
            sql.Append("AND createDateUtc <= @0", query.CreatedBeforeUtc.Value);

        if (query.UpdatedAfterUtc.HasValue)
            sql.Append("AND updateDateUtc >= @0", query.UpdatedAfterUtc.Value);

        if (query.UpdatedBeforeUtc.HasValue)
            sql.Append("AND updateDateUtc <= @0", query.UpdatedBeforeUtc.Value);

        if (query.MinWidth.HasValue)
            sql.Append("AND width >= @0", query.MinWidth.Value);

        if (query.MaxWidth.HasValue)
            sql.Append("AND width <= @0", query.MaxWidth.Value);

        if (query.MinHeight.HasValue)
            sql.Append("AND height >= @0", query.MinHeight.Value);

        if (query.MaxHeight.HasValue)
            sql.Append("AND height <= @0", query.MaxHeight.Value);

        if (query.AspectRatio == 1)
            sql.Append("AND width IS NOT NULL AND height IS NOT NULL AND width > height");
        else if (query.AspectRatio == 2)
            sql.Append("AND width IS NOT NULL AND height IS NOT NULL AND height > width");
        else if (query.AspectRatio == 3)
            sql.Append("AND width IS NOT NULL AND height IS NOT NULL AND width = height");

        if (query.AnimatedOnly == true)
            sql.Append("AND lower(extension) IN (@0)", new[] { "gif", "webp", "apng" });

        if (query.MissingMetadataOnly == true)
        {
            sql.Append(
                """
                AND (
                  (fileSizeBytes IS NULL AND mediaTypeAlias <> 'Folder')
                  OR (mediaTypeAlias LIKE '%Image%' AND (width IS NULL OR height IS NULL))
                  OR extension IS NULL OR extension = ''
                )
                """);
        }

        if (query.ExactDuplicatesOnly == true)
        {
            sql.Append(
                $"""
                 AND contentHash IS NOT NULL AND contentHash <> '' AND contentHash IN (
                   SELECT contentHash FROM {MediaOrderPersistenceConstants.MetadataTableName}
                   WHERE contentHash IS NOT NULL AND contentHash <> ''
                   GROUP BY contentHash HAVING COUNT(*) > 1
                 )
                 """);
        }

        if (query.FavoritesOnly && query.FavoriteMediaKeys is { Count: > 0 })
            sql.Append("AND mediaKey IN (@0)", query.FavoriteMediaKeys.ToArray());
        else if (query.FavoritesOnly)
            sql.Append("AND 1=0");

        if (query.RestrictToMediaKeys is { Count: > 0 })
            sql.Append("AND mediaKey IN (@0)", query.RestrictToMediaKeys.ToArray());

        return sql;
    }

    private static Sql BuildOrderBy(string sortField, string sortDirection)
    {
        string direction = string.Equals(sortDirection, MediaOrderSortDirection.Ascending, StringComparison.OrdinalIgnoreCase)
            ? "ASC"
            : "DESC";

        string primary = sortField.ToLowerInvariant() switch
        {
            "name" => "mediaName",
            "createdate" => "createDateUtc",
            "updatedate" => "updateDateUtc",
            "umbracobytes" => "fileSizeBytes",
            "umbracowidth" => "width",
            "umbracoheight" => "height",
            "resolution" => "(COALESCE(width,0) * COALESCE(height,0))",
            "umbracoextension" => "extension",
            "mediatype" => "mediaTypeAlias",
            "manual" => "sortOrder",
            _ => "createDateUtc",
        };

        // Stable secondary ordering for deterministic pagination.
        return new Sql($"ORDER BY {primary} {direction}, mediaName ASC, mediaKey ASC");
    }

    [ExplicitColumns]
    private sealed class TypeCountDto
    {
        [Column("MediaTypeAlias")]
        public string? MediaTypeAlias { get; set; }

        [Column("Cnt")]
        public int Cnt { get; set; }
    }

    [ExplicitColumns]
    private sealed class DuplicateGroupDto
    {
        [Column("ContentHash")]
        public string? ContentHash { get; set; }

        [Column("Cnt")]
        public int Cnt { get; set; }

        [Column("TotalBytes")]
        public long TotalBytes { get; set; }
    }
}
