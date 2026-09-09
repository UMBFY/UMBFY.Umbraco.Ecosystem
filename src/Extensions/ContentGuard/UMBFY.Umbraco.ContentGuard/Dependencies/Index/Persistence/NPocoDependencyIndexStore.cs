using NPoco;
using UMBFY.Umbraco.ContentGuard.Dependencies.Model;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

public sealed class NPocoDependencyIndexStore : IDependencyIndexStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoDependencyIndexStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task ReplaceSourceEdgesAsync(
        Guid sourceKey,
        IReadOnlyList<IndexedDependencyEdge> edges,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        db.Execute(
            $"DELETE FROM {ContentGuardIndexConstants.DependencyTableName} WHERE sourceKey = @0",
            sourceKey);

        var now = DateTime.UtcNow;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var edge in edges)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!seen.Add(edge.EdgeKey))
                continue;

            var indexed = edge.IndexedUtc == default ? new DateTimeOffset(now, TimeSpan.Zero) : edge.IndexedUtc;
            db.Insert(ToDto(edge, indexed));
        }

        UpsertMeta(db, ContentGuardIndexConstants.MetaLastSuccessUtc, DateTimeOffset.UtcNow.ToString("O"));
        UpsertMeta(db, ContentGuardIndexConstants.MetaLastError, null);
        UpsertMeta(db, ContentGuardIndexConstants.MetaSchemaVersion, ContentGuardIndexConstants.SchemaVersion);

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task RemoveSourceAsync(Guid sourceKey, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        scope.Database.Execute(
            $"DELETE FROM {ContentGuardIndexConstants.DependencyTableName} WHERE sourceKey = @0",
            sourceKey);
        scope.Complete();
        return Task.CompletedTask;
    }

    public Task RemoveSourcesNotInAsync(
        IReadOnlyCollection<Guid> liveSourceKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        if (liveSourceKeys.Count == 0)
        {
            db.Execute($"DELETE FROM {ContentGuardIndexConstants.DependencyTableName}");
            scope.Complete();
            return Task.CompletedTask;
        }

        var live = liveSourceKeys.ToHashSet();
        // Never use bare Guid column materialization — provider mapping is unreliable; use an explicit column DTO.
        var existing = db.Fetch<GuidKeyDto>(
                $"SELECT DISTINCT sourceKey FROM {ContentGuardIndexConstants.DependencyTableName}")
            .Select(r => r.SourceKey)
            .Where(k => k != Guid.Empty)
            .ToList();
        foreach (var stale in existing.Where(k => !live.Contains(k)))
        {
            cancellationToken.ThrowIfCancellationRequested();
            db.Execute(
                $"DELETE FROM {ContentGuardIndexConstants.DependencyTableName} WHERE sourceKey = @0",
                stale);
        }

        scope.Complete();
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourceAsync(
        Guid sourceKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var rows = scope.Database.Fetch<DependencyEdgeDto>(
            $"SELECT * FROM {ContentGuardIndexConstants.DependencyTableName} WHERE sourceKey = @0",
            sourceKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(rows.Select(FromDto).ToList());
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var rows = scope.Database.Fetch<DependencyEdgeDto>(
            $"""
             SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
             WHERE targetKey = @0
             ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
             """,
            targetKey);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(rows.Select(FromDto).ToList());
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetByTargetsAsync(
        IReadOnlyCollection<Guid> targetKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(targetKeys);
        if (targetKeys.Count == 0)
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        var keys = targetKeys.Distinct().ToArray();
        using var scope = _scopeProvider.CreateScope();
        var rows = scope.Database.Fetch<DependencyEdgeDto>(
            $"""
             SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
             WHERE targetKey IN (@0)
             ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
             """,
            keys);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(rows.Select(FromDto).ToList());
    }

    public Task<IReadOnlyList<IndexedDependencyEdge>> GetBySourcesAsync(
        IReadOnlyCollection<Guid> sourceKeys,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(sourceKeys);
        if (sourceKeys.Count == 0)
            return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>([]);

        var keys = sourceKeys.Distinct().ToArray();
        using var scope = _scopeProvider.CreateScope();
        var rows = scope.Database.Fetch<DependencyEdgeDto>(
            $"""
             SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
             WHERE sourceKey IN (@0)
             ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
             """,
            keys);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<IndexedDependencyEdge>>(rows.Select(FromDto).ToList());
    }

    public Task<PagedDependencyEdges> GetByTargetPagedAsync(
        Guid targetKey,
        int skip,
        int take,
        IReadOnlyCollection<Guid>? sourceKeys = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (skip < 0)
            throw new ArgumentOutOfRangeException(nameof(skip));
        if (take < 1)
            throw new ArgumentOutOfRangeException(nameof(take));

        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        int total;
        List<DependencyEdgeDto> rows;
        if (sourceKeys is null)
        {
            total = db.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM {ContentGuardIndexConstants.DependencyTableName} WHERE targetKey = @0",
                targetKey);
            var sql = new Sql(
                $"""
                 SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
                 WHERE targetKey = @0
                 ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
                 """,
                targetKey);
            rows = db.SkipTake<DependencyEdgeDto>(skip, take, sql);
        }
        else if (sourceKeys.Count == 0)
        {
            total = 0;
            rows = [];
        }
        else
        {
            var keys = sourceKeys.Distinct().ToArray();
            total = db.ExecuteScalar<int>(
                $"""
                 SELECT COUNT(*) FROM {ContentGuardIndexConstants.DependencyTableName}
                 WHERE targetKey = @0 AND sourceKey IN (@1)
                 """,
                targetKey,
                keys);
            var sql = new Sql(
                $"""
                 SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
                 WHERE targetKey = @0 AND sourceKey IN (@1)
                 ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
                 """,
                targetKey,
                keys);
            rows = db.SkipTake<DependencyEdgeDto>(skip, take, sql);
        }

        scope.Complete();
        return Task.FromResult(new PagedDependencyEdges
        {
            Items = rows.Select(FromDto).ToList(),
            Total = total,
            Skip = skip,
            Take = take,
        });
    }

    public Task<IReadOnlyList<Guid>> GetDistinctSourceKeysByTargetAsync(
        Guid targetKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        // Never use bare Guid column materialization — map through GuidKeyDto so SQLite/SQL Server return real keys.
        // Where Used depends on this matching GetByTargetAsync (Impact/Safe Delete).
        var keys = scope.Database.Fetch<GuidKeyDto>(
                $"""
                 SELECT DISTINCT sourceKey FROM {ContentGuardIndexConstants.DependencyTableName}
                 WHERE targetKey = @0
                 ORDER BY sourceKey ASC
                 """,
                targetKey)
            .Select(r => r.SourceKey)
            .Where(k => k != Guid.Empty)
            .Distinct()
            .OrderBy(k => k)
            .ToList();
        scope.Complete();
        return Task.FromResult<IReadOnlyList<Guid>>(keys);
    }

    public Task<PagedDependencyEdges> GetAllEdgesPagedAsync(
        int skip,
        int take,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (skip < 0)
            throw new ArgumentOutOfRangeException(nameof(skip));
        if (take < 1)
            throw new ArgumentOutOfRangeException(nameof(take));

        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;
        var total = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM {ContentGuardIndexConstants.DependencyTableName}");
        var sql = new Sql(
            $"""
             SELECT * FROM {ContentGuardIndexConstants.DependencyTableName}
             ORDER BY sourceKey ASC, culture ASC, sourcePropertyAlias ASC, path ASC, edgeKey ASC
             """);
        var rows = db.SkipTake<DependencyEdgeDto>(skip, take, sql);
        scope.Complete();
        return Task.FromResult(new PagedDependencyEdges
        {
            Items = rows.Select(FromDto).ToList(),
            Total = total,
            Skip = skip,
            Take = take,
        });
    }

    public Task<DependencyIndexDiagnostics> GetDiagnosticsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        var db = scope.Database;

        var edgeCount = db.ExecuteScalar<int>($"SELECT COUNT(*) FROM {ContentGuardIndexConstants.DependencyTableName}");
        var sourceCount = db.ExecuteScalar<int>($"SELECT COUNT(DISTINCT sourceKey) FROM {ContentGuardIndexConstants.DependencyTableName}");
            var lastRebuild = GetMeta(db, ContentGuardIndexConstants.MetaLastRebuildUtc);
        var lastSuccess = GetMeta(db, ContentGuardIndexConstants.MetaLastSuccessUtc);
        var lastError = GetMeta(db, ContentGuardIndexConstants.MetaLastError);
        var schema = GetMeta(db, ContentGuardIndexConstants.MetaSchemaVersion) ?? ContentGuardIndexConstants.SchemaVersion;
        var rebuilding = string.Equals(
            GetMeta(db, ContentGuardIndexConstants.MetaRebuildInProgress),
            "1",
            StringComparison.Ordinal);
        var initialized = !string.IsNullOrEmpty(lastRebuild) || !string.IsNullOrEmpty(lastSuccess);

        scope.Complete();
        return Task.FromResult(new DependencyIndexDiagnostics
        {
            EdgeCount = edgeCount,
            SourceCount = sourceCount,
            LastRebuildCompletedUtc = ParseOffset(lastRebuild),
            LastSuccessfulIndexUtc = ParseOffset(lastSuccess),
            SchemaVersion = schema,
            IsHealthy = string.IsNullOrEmpty(lastError) && !rebuilding && initialized,
            IsRebuilding = rebuilding,
            LastError = lastError,
            RebuildStartedUtc = ParseOffset(GetMeta(db, ContentGuardIndexConstants.MetaRebuildStartedUtc)),
            RebuildProcessedSources = ParseInt(GetMeta(db, ContentGuardIndexConstants.MetaRebuildProcessedSources)),
            RebuildTotalSources = ParseInt(GetMeta(db, ContentGuardIndexConstants.MetaRebuildTotalSources)),
            RebuildLastProgressUtc = ParseOffset(GetMeta(db, ContentGuardIndexConstants.MetaRebuildLastProgressUtc)),
        });
    }

    public Task SetMetaAsync(string key, string? value, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var scope = _scopeProvider.CreateScope();
        UpsertMeta(scope.Database, key, value);
        scope.Complete();
        return Task.CompletedTask;
    }

    private static void UpsertMeta(IUmbracoDatabase db, string key, string? value)
    {
        db.Execute($"DELETE FROM {ContentGuardIndexConstants.MetaTableName} WHERE metaKey = @0", key);
        if (value is not null)
        {
            db.Insert(new DependencyIndexMetaDto { MetaKey = key, MetaValue = value });
        }
    }

    private static string? GetMeta(IUmbracoDatabase db, string key) =>
        db.FirstOrDefault<DependencyIndexMetaDto>(
            $"SELECT * FROM {ContentGuardIndexConstants.MetaTableName} WHERE metaKey = @0",
            key)?.MetaValue;

    private static DateTimeOffset? ParseOffset(string? value) =>
        DateTimeOffset.TryParse(value, out var dto) ? dto : null;

    private static int? ParseInt(string? value) =>
        int.TryParse(value, out var n) ? n : null;

    private static DependencyEdgeDto ToDto(IndexedDependencyEdge edge, DateTimeOffset indexedUtc) =>
        new()
        {
            EdgeKey = edge.EdgeKey,
            SourceKey = edge.SourceKey,
            SourcePropertyAlias = edge.SourcePropertyAlias,
            Culture = edge.Culture,
            Segment = edge.Segment,
            TargetKey = edge.TargetKey,
            TargetKind = (int)edge.TargetKind,
            DependencyType = (int)edge.DependencyType,
            Path = edge.Path,
            ScannerAlias = edge.ScannerAlias,
            IndexedUtc = indexedUtc.UtcDateTime,
        };

    private static IndexedDependencyEdge FromDto(DependencyEdgeDto dto) =>
        new(
            dto.SourceKey,
            dto.SourcePropertyAlias,
            dto.Culture,
            dto.Segment,
            dto.TargetKey,
            (DependencyTargetKind)dto.TargetKind,
            (DependencyType)dto.DependencyType,
            dto.Path,
            dto.ScannerAlias,
            dto.EdgeKey,
            new DateTimeOffset(DateTime.SpecifyKind(dto.IndexedUtc, DateTimeKind.Utc)));
}
