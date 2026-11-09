using UMBFY.Umbraco.MediaOrder.Authorization;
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
        using var scope = _scopeProvider.CreateWriteScope();
        Upsert(scope.Database, dto);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task UpsertManyAsync(IEnumerable<MediaMetadataIndexDto> dtos, CancellationToken cancellationToken = default)
    {
        using var scope = _scopeProvider.CreateWriteScope();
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
        using var scope = _scopeProvider.CreateWriteScope();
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
        List<MediaMetadataIndexDto> rows = scope.Database.SkipTake<MediaMetadataIndexDto>(
            0,
            Math.Max(1, take),
            new Sql($"SELECT * FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE indexStatus = @0 ORDER BY id ASC", MediaIndexStatus.HashPending));
        scope.Complete();
        return Task.FromResult<IReadOnlyList<MediaMetadataIndexDto>>(rows);
    }

    public Task UpdateHashAsync(
        Guid mediaKey,
        string? contentHash,
        string? hashAlgorithm,
        string? fileFingerprint,
        string? errorCode,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
        scope.Database.Execute(
            $"""
             UPDATE {MediaOrderPersistenceConstants.MetadataTableName}
             SET contentHash = @0, hashAlgorithm = @1, fileFingerprint = @2, errorCode = @3, indexStatus = @4, lastIndexedUtc = @5
             WHERE mediaKey = @6
             """,
            (object?)contentHash ?? DBNull.Value,
            (object?)hashAlgorithm ?? DBNull.Value,
            (object?)fileFingerprint ?? DBNull.Value,
            (object?)errorCode ?? DBNull.Value,
            MediaIndexStatus.Indexed,
            DateTime.UtcNow,
            mediaKey);
        scope.Complete();
        return Task.CompletedTask;
    }

    public async Task<IReadOnlyDictionary<string, int>> CountByMediaTypeAsync(
        MediaAccessScope scope,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<MediaTypeStats> stats = await GetTypeStatsAsync(scope, cancellationToken).ConfigureAwait(false);
        return stats.ToDictionary(s => s.MediaTypeAlias, s => s.Count, StringComparer.OrdinalIgnoreCase);
    }

    public Task<IReadOnlyList<MediaTypeStats>> GetTypeStatsAsync(
        MediaAccessScope scope,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scopeDb = _scopeProvider.CreateScope();
        Sql sql = new Sql($"SELECT mediaTypeAlias AS MediaTypeAlias, COUNT(*) AS Cnt, COALESCE(SUM(fileSizeBytes), 0) AS TotalBytes FROM {MediaOrderPersistenceConstants.MetadataTableName}")
            .Append(ScopeWhere(scope))
            .Append("GROUP BY mediaTypeAlias");
        List<TypeCountDto> rows = scopeDb.Database.Fetch<TypeCountDto>(sql);
        scopeDb.Complete();
        return Task.FromResult<IReadOnlyList<MediaTypeStats>>(
            rows.Select(r => new MediaTypeStats(r.MediaTypeAlias ?? string.Empty, r.Cnt, r.TotalBytes))
                .OrderByDescending(r => r.Count)
                .ToArray());
    }

    public Task<long> SumFileSizeAsync(MediaAccessScope scope, CancellationToken cancellationToken = default) =>
        Scalar($"SELECT SUM(fileSizeBytes) FROM {MediaOrderPersistenceConstants.MetadataTableName}", ScopeWhere(scope), cancellationToken);

    public Task<long> CountAsync(MediaAccessScope scope, CancellationToken cancellationToken = default) =>
        Scalar($"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}", ScopeWhere(scope), cancellationToken);

    public Task<long> CountMissingMetadataAsync(MediaAccessScope scope, CancellationToken cancellationToken = default) =>
        Scalar($"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}", ScopeWhere(scope).Append(MissingMetadataClause), cancellationToken);

    public Task<long> CountLargeFilesAsync(long thresholdBytes, MediaAccessScope scope, CancellationToken cancellationToken = default) =>
        Scalar(
            $"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName}",
            ScopeWhere(scope).Append("AND fileSizeBytes IS NOT NULL AND fileSizeBytes >= @0", thresholdBytes),
            cancellationToken);

    public Task<IReadOnlyList<(string ContentHash, int Count, long TotalBytes)>> GetDuplicateGroupsAsync(
        int skip,
        int take,
        MediaAccessScope scope,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scopeDb = _scopeProvider.CreateScope();
        Sql sql = new Sql($"SELECT contentHash AS ContentHash, COUNT(*) AS Cnt, COALESCE(SUM(fileSizeBytes), 0) AS TotalBytes FROM {MediaOrderPersistenceConstants.MetadataTableName}")
            .Append(ScopeWhere(scope))
            .Append("AND contentHash IS NOT NULL AND contentHash <> ''")
            .Append("GROUP BY contentHash HAVING COUNT(*) > 1")
            .Append("ORDER BY COUNT(*) DESC, contentHash ASC");
        List<DuplicateGroupDto> rows = scopeDb.Database.SkipTake<DuplicateGroupDto>(Math.Max(0, skip), Math.Max(1, take), sql);
        scopeDb.Complete();
        return Task.FromResult<IReadOnlyList<(string, int, long)>>(
            rows.Select(r => (r.ContentHash ?? string.Empty, r.Cnt, r.TotalBytes)).ToArray());
    }

    public Task<long> CountDuplicateGroupsAsync(MediaAccessScope scope, CancellationToken cancellationToken = default)
    {
        Sql inner = new Sql($"SELECT contentHash FROM {MediaOrderPersistenceConstants.MetadataTableName}")
            .Append(ScopeWhere(scope))
            .Append("AND contentHash IS NOT NULL AND contentHash <> ''")
            .Append("GROUP BY contentHash HAVING COUNT(*) > 1");
        return Scalar("SELECT COUNT(*) FROM (", new Sql().Append(inner).Append(") d"), cancellationToken);
    }

    public Task<IReadOnlyDictionary<string, int>> CountByContentHashAsync(
        IReadOnlyCollection<string> contentHashes,
        MediaAccessScope scope,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        if (contentHashes.Count == 0 || scope.IsEmpty)
            return Task.FromResult<IReadOnlyDictionary<string, int>>(result);

        using var scopeDb = _scopeProvider.CreateScope();
        // Chunked to stay well below parameter limits (SQL Server 2100, SQLite 32766).
        foreach (string[] chunk in contentHashes.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(500))
        {
            Sql sql = new Sql($"SELECT contentHash AS ContentHash, COUNT(*) AS Cnt, 0 AS TotalBytes FROM {MediaOrderPersistenceConstants.MetadataTableName}")
                .Append(ScopeWhere(scope))
                .Append("AND contentHash IN (@0)", chunk)
                .Append("GROUP BY contentHash");
            foreach (DuplicateGroupDto row in scopeDb.Database.Fetch<DuplicateGroupDto>(sql))
            {
                if (!string.IsNullOrEmpty(row.ContentHash))
                    result[row.ContentHash] = row.Cnt;
            }
        }

        scopeDb.Complete();
        return Task.FromResult<IReadOnlyDictionary<string, int>>(result);
    }

    public Task<MediaIndexHealthCounts> GetHealthCountsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scopeDb = _scopeProvider.CreateScope();
        var db = scopeDb.Database;
        string trashed = MediaOrderPersistenceConstants.RecycleBinPathPrefix + "%";
        long Count(string where, params object[] args) =>
            db.ExecuteScalar<long>(new Sql($"SELECT COUNT(*) FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE " + where, args));

        var counts = new MediaIndexHealthCounts(
            Files: Count("isFolder = @0 AND (path IS NULL OR path NOT LIKE @1)", false, trashed),
            Folders: Count("isFolder = @0 AND (path IS NULL OR path NOT LIKE @1)", true, trashed),
            HashPending: Count("indexStatus = @0 AND (path IS NULL OR path NOT LIKE @1)", MediaIndexStatus.HashPending, trashed),
            Failed: Count("(indexStatus = @0 OR errorCode IS NOT NULL) AND (path IS NULL OR path NOT LIKE @1)", MediaIndexStatus.Failed, trashed),
            WithoutPath: Count("path IS NULL"),
            Trashed: Count("path LIKE @0", trashed),
            LastIndexedUtc: db.ExecuteScalar<DateTime?>(new Sql($"SELECT MAX(lastIndexedUtc) FROM {MediaOrderPersistenceConstants.MetadataTableName}")));
        scopeDb.Complete();
        return Task.FromResult(counts);
    }

    public Task<int> ReplacePathPrefixAsync(string oldPath, string newPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(oldPath) || string.IsNullOrWhiteSpace(newPath) || oldPath == newPath)
            return Task.FromResult(0);

        using var scopeDb = _scopeProvider.CreateWriteScope();
        var db = scopeDb.Database;
        List<PathRowDto> rows = db.Fetch<PathRowDto>(
            new Sql($"SELECT id AS Id, path AS Path FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE path LIKE @0", oldPath + ",%"));
        foreach (PathRowDto row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string updated = newPath + row.Path![oldPath.Length..];
            db.Execute($"UPDATE {MediaOrderPersistenceConstants.MetadataTableName} SET path = @0 WHERE id = @1", updated, row.Id);
        }

        scopeDb.Complete();
        return Task.FromResult(rows.Count);
    }

    public Task<IReadOnlyList<Guid>> GetKeysNotIndexedSinceAsync(DateTime cutoffUtc, int take, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scopeDb = _scopeProvider.CreateScope();
        List<GuidKeyDto> rows = scopeDb.Database.SkipTake<GuidKeyDto>(
            0,
            Math.Max(1, take),
            new Sql(
                $"SELECT mediaKey FROM {MediaOrderPersistenceConstants.MetadataTableName} WHERE lastIndexedUtc IS NULL OR lastIndexedUtc < @0 ORDER BY id ASC",
                cutoffUtc));
        scopeDb.Complete();
        return Task.FromResult<IReadOnlyList<Guid>>(rows.Select(r => r.MediaKey).ToArray());
    }

    private Task<long> Scalar(string select, Sql where, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scopeDb = _scopeProvider.CreateScope();
        long value = scopeDb.Database.ExecuteScalar<long?>(new Sql(select).Append(where)) ?? 0;
        scopeDb.Complete();
        return Task.FromResult(value);
    }

    private const string MissingMetadataClause =
        """
        AND (
          fileSizeBytes IS NULL
          OR (mediaTypeAlias LIKE '%Image%' AND (width IS NULL OR height IS NULL))
          OR extension IS NULL OR extension = ''
        )
        """;

    /// <summary>
    /// Files (not folders) outside the recycle bin, inside the user's start nodes. Rows without a path (indexed before
    /// 2.0.0-final, not yet rebuilt) are only visible to users with root access.
    /// </summary>
    internal static Sql ScopeWhere(MediaAccessScope scope, bool includeFolders = false)
    {
        var sql = new Sql("WHERE 1=1");
        AppendScope(sql, scope, includeFolders);
        return sql;
    }

    internal static void AppendScope(Sql sql, MediaAccessScope scope, bool includeFolders)
    {
        sql.Append("AND (path IS NULL OR path NOT LIKE @0)", MediaOrderPersistenceConstants.RecycleBinPathPrefix + "%");
        if (!includeFolders)
            sql.Append("AND isFolder = @0", false);

        if (scope.IsEmpty)
        {
            sql.Append("AND 1=0");
            return;
        }

        if (scope.Unrestricted)
            return;

        var clauses = new List<string>();
        var args = new List<object>();
        foreach (string path in scope.StartNodePaths)
        {
            clauses.Add($"path = @{args.Count} OR path LIKE @{args.Count + 1}");
            args.Add(path);
            args.Add(path + ",%");
        }

        sql.Append("AND (" + string.Join(" OR ", clauses) + ")", args.ToArray());
    }

    public Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateWriteScope();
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

    internal static Sql BuildWhere(MediaMetadataQuery query)
    {
        var sql = new Sql("WHERE 1=1");
        AppendScope(sql, query.Scope, query.IncludeFolders);

        if (query.ParentKey.HasValue && query.IncludeDescendants)
        {
            // Descendants by path prefix; an unknown folder path returns nothing rather than the whole library.
            if (string.IsNullOrWhiteSpace(query.DescendantOfPath))
                sql.Append("AND 1=0");
            else
                sql.Append("AND path LIKE @0", query.DescendantOfPath.TrimEnd(',') + ",%");
        }
        else if (query.ParentKey.HasValue)
        {
            sql.Append("AND parentKey = @0", query.ParentKey.Value);
        }

        if (query.ImportOperationKey.HasValue)
            sql.Append("AND importOperationKey = @0", query.ImportOperationKey.Value);

        if (query.ContentHashes is { Count: > 0 })
            sql.Append("AND contentHash IN (@0)", query.ContentHashes.ToArray());

        if (query.IndexFailedOnly == true)
            sql.Append("AND (indexStatus = @0 OR errorCode IS NOT NULL)", MediaIndexStatus.Failed);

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
            sql.Append(MissingMetadataClause);
        }

        if (query.ExactDuplicatesOnly == true)
        {
            // Duplicates within what the user can see; a copy outside their start nodes is not disclosed.
            Sql inner = new Sql($"SELECT contentHash FROM {MediaOrderPersistenceConstants.MetadataTableName}")
                .Append(ScopeWhere(query.Scope))
                .Append("AND contentHash IS NOT NULL AND contentHash <> ''")
                .Append("GROUP BY contentHash HAVING COUNT(*) > 1");
            sql.Append("AND contentHash IS NOT NULL AND contentHash <> '' AND contentHash IN (")
                .Append(inner)
                .Append(")");
        }

        if (query.FavoritesOnly && query.FavoriteMediaKeys is { Count: > 0 })
            sql.Append("AND mediaKey IN (@0)", query.FavoriteMediaKeys.ToArray());
        else if (query.FavoritesOnly)
            sql.Append("AND 1=0");

        if (query.RestrictToMediaKeys is { Count: > 0 })
            sql.Append("AND mediaKey IN (@0)", query.RestrictToMediaKeys.ToArray());

        return sql;
    }

    internal static Sql BuildOrderBy(string sortField, string sortDirection)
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

        // Stable secondary ordering for deterministic pagination. SQL Server rejects a column listed twice in ORDER BY,
        // so the name tiebreak is left out when the name is already the primary sort.
        string tiebreak = primary == "mediaName" ? "mediaKey ASC" : "mediaName ASC, mediaKey ASC";
        return new Sql($"ORDER BY {primary} {direction}, {tiebreak}");
    }

    [ExplicitColumns]
    private sealed class TypeCountDto
    {
        [Column("MediaTypeAlias")]
        public string? MediaTypeAlias { get; set; }

        [Column("Cnt")]
        public int Cnt { get; set; }

        [Column("TotalBytes")]
        public long TotalBytes { get; set; }
    }

    [ExplicitColumns]
    private sealed class PathRowDto
    {
        [Column("Id")]
        public int Id { get; set; }

        [Column("Path")]
        public string? Path { get; set; }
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
