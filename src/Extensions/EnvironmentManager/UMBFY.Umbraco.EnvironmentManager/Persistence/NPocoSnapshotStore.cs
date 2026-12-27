using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

/// <summary>NPoco-backed snapshot store. Preserves fingerprints; never mutates remote Umbraco state.</summary>
public sealed class NPocoSnapshotStore : ISnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IScopeProvider _scopeProvider;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IComparisonStore? _comparisons;
    private readonly IDriftStore? _drift;

    public NPocoSnapshotStore(
        IScopeProvider scopeProvider,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IComparisonStore? comparisons = null,
        IDriftStore? drift = null)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
        _options = Ensure.NotNull(options, nameof(options));
        _comparisons = comparisons;
        _drift = drift;
    }

    public Task<EnvironmentSnapshot> SaveAsync(EnvironmentSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(snapshot, nameof(snapshot));

        using IScope scope = _scopeProvider.CreateWriteScope();
        SnapshotDto header = ToDto(snapshot);
        scope.Database.Insert(header);

        foreach (SnapshotItem item in snapshot.Items)
        {
            scope.Database.Insert(ToItemDto(snapshot.SnapshotId, item));
        }

        if (snapshot.IsSuccessful)
        {
            ApplyRetention(scope, snapshot.EnvironmentId, snapshot.Scope is not null);
        }

        scope.Complete();
        return Task.FromResult(snapshot);
    }

    public Task<EnvironmentSnapshot?> GetByIdAsync(
        Guid environmentId,
        Guid snapshotId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        SnapshotDto? header = scope.Database.SingleOrDefault<SnapshotDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SnapshotsTableName} WHERE id = @0 AND environmentId = @1",
            snapshotId,
            environmentId);
        if (header is null)
        {
            return Task.FromResult<EnvironmentSnapshot?>(null);
        }

        List<SnapshotItemDto> items = scope.Database.Fetch<SnapshotItemDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SnapshotItemsTableName} WHERE snapshotId = @0",
            snapshotId);
        return Task.FromResult<EnvironmentSnapshot?>(FromDto(header, items));
    }

    public Task<EnvironmentSnapshot?> GetBySnapshotIdAsync(
        Guid snapshotId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        SnapshotDto? header = scope.Database.SingleOrDefault<SnapshotDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SnapshotsTableName} WHERE id = @0",
            snapshotId);
        if (header is null)
        {
            return Task.FromResult<EnvironmentSnapshot?>(null);
        }

        List<SnapshotItemDto> items = scope.Database.Fetch<SnapshotItemDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SnapshotItemsTableName} WHERE snapshotId = @0",
            snapshotId);
        return Task.FromResult<EnvironmentSnapshot?>(FromDto(header, items));
    }

    public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default) =>
        GetLatestSuccessfulAsync(environmentId, scope: null, cancellationToken);

    public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
        Guid environmentId,
        ContentScope? scope,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope database = _scopeProvider.CreateScope(autoComplete: true);
        SnapshotDto? header = database.Database.FirstOrDefault<SnapshotDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.SnapshotsTableName}
             WHERE environmentId = @0 AND status = @1 AND {(scope is null ? "contentScope IS NULL" : "contentScope = @2")}
             ORDER BY capturedUtc DESC
             """,
            environmentId,
            (int)SnapshotCaptureStatus.Completed,
            scope?.Serialize() ?? string.Empty);
        if (header is null)
        {
            return Task.FromResult<EnvironmentSnapshot?>(null);
        }

        List<SnapshotItemDto> items = database.Database.Fetch<SnapshotItemDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.SnapshotItemsTableName} WHERE snapshotId = @0",
            header.Id);
        return Task.FromResult<EnvironmentSnapshot?>(FromDto(header, items));
    }

    public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        // Fetch then page in-memory — portable across SQLite and SQL Server for ENV-02 history sizes.
        List<SnapshotDto> rows = scope.Database.Fetch<SnapshotDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.SnapshotsTableName}
             WHERE environmentId = @0 AND contentScope IS NULL
             ORDER BY capturedUtc DESC
             """,
            environmentId);

        IReadOnlyList<SnapshotListEntry> result = rows
            .Skip(skip)
            .Take(take)
            .Select(ToListEntry)
            .ToArray();
        return Task.FromResult(result);
    }

    public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int count = scope.Database.ExecuteScalar<int>(
            $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.SnapshotsTableName} WHERE environmentId = @0 AND contentScope IS NULL",
            environmentId);
        return Task.FromResult(count);
    }

    // Content snapshots have their own count, so that deploying pages does not push out the schema history.
    private void ApplyRetention(IScope scope, Guid environmentId, bool withContent)
    {
        int retain = _options.CurrentValue.SnapshotRetentionCount;
        if (retain <= 0)
        {
            return;
        }

        // Keep the latest N successful snapshots; never delete the absolute latest successful one.
        List<SnapshotDto> successful = scope.Database.Fetch<SnapshotDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.SnapshotsTableName}
             WHERE environmentId = @0 AND status = @1 AND contentScope {(withContent ? "IS NOT NULL" : "IS NULL")}
             ORDER BY capturedUtc DESC
             """,
            environmentId,
            (int)SnapshotCaptureStatus.Completed);

        if (successful.Count <= retain)
        {
            return;
        }

        foreach (SnapshotDto obsolete in successful.Skip(retain))
        {
            // ENV-03/ENV-04: never delete snapshots referenced by comparisons or drift records.
            if (_comparisons is not null
                && _comparisons.IsSnapshotReferencedAsync(obsolete.Id).GetAwaiter().GetResult())
            {
                continue;
            }

            if (_drift is not null
                && _drift.IsSnapshotReferencedAsync(obsolete.Id).GetAwaiter().GetResult())
            {
                continue;
            }

            // Fallback when tables exist but stores are unavailable in this scope.
            if (_comparisons is null
                && TableExists(scope, EnvironmentManagerConstants.ComparisonsTableName)
                && scope.Database.ExecuteScalar<int>(
                    $"""
                     SELECT COUNT(*) FROM {EnvironmentManagerConstants.ComparisonsTableName}
                     WHERE sourceSnapshotId = @0 OR targetSnapshotId = @0
                     """,
                    obsolete.Id) > 0)
            {
                continue;
            }

            if (_drift is null
                && TableExists(scope, EnvironmentManagerConstants.BaselinesTableName)
                && (scope.Database.ExecuteScalar<int>(
                        $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.BaselinesTableName} WHERE snapshotId = @0",
                        obsolete.Id) > 0
                    || scope.Database.ExecuteScalar<int>(
                        $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.BaselineHistoryTableName} WHERE snapshotId = @0",
                        obsolete.Id) > 0
                    || scope.Database.ExecuteScalar<int>(
                        $"""
                         SELECT COUNT(*) FROM {EnvironmentManagerConstants.DriftChecksTableName}
                         WHERE baselineSnapshotId = @0 OR currentSnapshotId = @0
                         """,
                        obsolete.Id) > 0))
            {
                continue;
            }

            // ENV-07: never delete snapshots referenced by immutable promotion plans.
            if (TableExists(scope, EnvironmentManagerConstants.PromotionPlansTableName)
                && scope.Database.ExecuteScalar<int>(
                    $"""
                     SELECT COUNT(*) FROM {EnvironmentManagerConstants.PromotionPlansTableName}
                     WHERE sourceSnapshotId = @0 OR targetSnapshotId = @0
                     """,
                    obsolete.Id) > 0)
            {
                continue;
            }

            scope.Database.Execute(
                $"DELETE FROM {EnvironmentManagerConstants.SnapshotItemsTableName} WHERE snapshotId = @0",
                obsolete.Id);
            scope.Database.Execute(
                $"DELETE FROM {EnvironmentManagerConstants.SnapshotsTableName} WHERE id = @0",
                obsolete.Id);
        }
    }

    private static bool TableExists(IScope scope, string tableName)
    {
        try
        {
            scope.Database.ExecuteScalar<int>($"SELECT COUNT(*) FROM {tableName} WHERE 1 = 0");
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static SnapshotDto ToDto(EnvironmentSnapshot snapshot) =>
        new()
        {
            Id = snapshot.SnapshotId,
            EnvironmentId = snapshot.EnvironmentId,
            CapturedUtc = snapshot.CapturedUtc.UtcDateTime,
            SchemaVersion = snapshot.SchemaVersion,
            Status = (int)snapshot.Status,
            RemoteEnvironmentIdentity = snapshot.RemoteEnvironmentIdentity,
            UmbracoVersion = snapshot.UmbracoVersion,
            PackageVersion = snapshot.PackageVersion,
            StateFingerprint = snapshot.StateFingerprint,
            ItemCount = snapshot.ItemCount,
            ErrorCode = snapshot.ErrorCode,
            ErrorMessage = snapshot.ErrorMessage,
            CollectorDurationsJson = snapshot.CollectorDurationsMs.Count == 0
                ? null
                : JsonSerializer.Serialize(snapshot.CollectorDurationsMs, JsonOptions),
            ContentScope = snapshot.Scope?.Serialize(),
        };

    private static SnapshotItemDto ToItemDto(Guid snapshotId, SnapshotItem item) =>
        new()
        {
            Id = Guid.NewGuid(),
            SnapshotId = snapshotId,
            Kind = (int)item.Kind,
            StableKey = item.StableKey,
            DisplayName = item.DisplayName,
            Fingerprint = item.Fingerprint,
            ParentIdentity = item.ParentIdentity,
            LogicalAlias = item.LogicalAlias,
            CanonicalData = item.CanonicalData,
            AttributesJson = item.Attributes.Count == 0
                ? null
                : JsonSerializer.Serialize(item.Attributes, JsonOptions),
        };

    private static SnapshotListEntry ToListEntry(SnapshotDto dto) =>
        new(
            dto.Id,
            dto.EnvironmentId,
            new DateTimeOffset(DateTime.SpecifyKind(dto.CapturedUtc, DateTimeKind.Utc)),
            (SnapshotCaptureStatus)dto.Status,
            dto.SchemaVersion,
            dto.StateFingerprint,
            dto.ItemCount,
            dto.UmbracoVersion,
            dto.PackageVersion,
            dto.RemoteEnvironmentIdentity,
            dto.ErrorCode);

    private static EnvironmentSnapshot FromDto(SnapshotDto header, IEnumerable<SnapshotItemDto> itemRows)
    {
        var items = itemRows.Select(row =>
        {
            Dictionary<string, string>? attributes = null;
            if (!string.IsNullOrWhiteSpace(row.AttributesJson))
            {
                attributes = JsonSerializer.Deserialize<Dictionary<string, string>>(row.AttributesJson, JsonOptions);
            }

            return new SnapshotItem(
                (SnapshotItemKind)row.Kind,
                row.StableKey,
                row.DisplayName,
                row.Fingerprint,
                attributes,
                row.ParentIdentity,
                row.CanonicalData,
                row.LogicalAlias);
        }).ToArray();

        Dictionary<string, long>? durations = null;
        if (!string.IsNullOrWhiteSpace(header.CollectorDurationsJson))
        {
            durations = JsonSerializer.Deserialize<Dictionary<string, long>>(header.CollectorDurationsJson, JsonOptions);
        }

        return new EnvironmentSnapshot(
            header.Id,
            header.EnvironmentId,
            new DateTimeOffset(DateTime.SpecifyKind(header.CapturedUtc, DateTimeKind.Utc)),
            header.SchemaVersion,
            items,
            (SnapshotCaptureStatus)header.Status,
            header.RemoteEnvironmentIdentity,
            header.UmbracoVersion,
            header.PackageVersion,
            header.StateFingerprint,
            header.ErrorCode,
            header.ErrorMessage,
            durations,
            ContentScope.Deserialize(header.ContentScope));
    }
}

/// <summary>In-memory snapshot store for unit tests.</summary>
public sealed class InMemorySnapshotStore : ISnapshotStore
{
    private readonly ConcurrentDictionary<Guid, EnvironmentSnapshot> _snapshots = new();
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;

    public InMemorySnapshotStore(IOptionsMonitor<EnvironmentManagerOptions>? options = null)
    {
        _options = options ?? new StaticOptionsMonitor<EnvironmentManagerOptions>(new EnvironmentManagerOptions());
    }

    public Task<EnvironmentSnapshot> SaveAsync(EnvironmentSnapshot snapshot, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _snapshots[snapshot.SnapshotId] = snapshot;

        int retain = _options.CurrentValue.SnapshotRetentionCount;
        if (retain > 0 && snapshot.IsSuccessful)
        {
            List<EnvironmentSnapshot> successful = _snapshots.Values
                .Where(s => s.EnvironmentId == snapshot.EnvironmentId && s.IsSuccessful && s.Scope is null == snapshot.Scope is null)
                .OrderByDescending(s => s.CapturedUtc)
                .ToList();
            foreach (EnvironmentSnapshot obsolete in successful.Skip(retain))
            {
                _snapshots.TryRemove(obsolete.SnapshotId, out _);
            }
        }

        return Task.FromResult(snapshot);
    }

    public Task<EnvironmentSnapshot?> GetByIdAsync(
        Guid environmentId,
        Guid snapshotId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_snapshots.TryGetValue(snapshotId, out EnvironmentSnapshot? snapshot)
            && snapshot.EnvironmentId == environmentId)
        {
            return Task.FromResult<EnvironmentSnapshot?>(snapshot);
        }

        return Task.FromResult<EnvironmentSnapshot?>(null);
    }

    public Task<EnvironmentSnapshot?> GetBySnapshotIdAsync(
        Guid snapshotId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _snapshots.TryGetValue(snapshotId, out EnvironmentSnapshot? snapshot);
        return Task.FromResult(snapshot);
    }

    public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default) =>
        GetLatestSuccessfulAsync(environmentId, scope: null, cancellationToken);

    public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
        Guid environmentId,
        ContentScope? scope,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnvironmentSnapshot? latest = _snapshots.Values
            .Where(s => s.EnvironmentId == environmentId && s.IsSuccessful && s.Scope?.Serialize() == scope?.Serialize())
            .OrderByDescending(s => s.CapturedUtc)
            .FirstOrDefault();
        return Task.FromResult(latest);
    }

    public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
        Guid environmentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<SnapshotListEntry> list = _snapshots.Values
            .Where(s => s.EnvironmentId == environmentId)
            .OrderByDescending(s => s.CapturedUtc)
            .Skip(Math.Max(0, skip))
            .Take(Math.Clamp(take, 1, 200))
            .Select(s => new SnapshotListEntry(
                s.SnapshotId,
                s.EnvironmentId,
                s.CapturedUtc,
                s.Status,
                s.SchemaVersion,
                s.StateFingerprint,
                s.ItemCount,
                s.UmbracoVersion,
                s.PackageVersion,
                s.RemoteEnvironmentIdentity,
                s.ErrorCode))
            .ToArray();
        return Task.FromResult(list);
    }

    public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_snapshots.Values.Count(s => s.EnvironmentId == environmentId));
    }
}
