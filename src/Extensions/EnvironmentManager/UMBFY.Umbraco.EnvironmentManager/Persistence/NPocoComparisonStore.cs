using System.Text.Json;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoComparisonStore : IComparisonStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoComparisonStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<EnvironmentComparison> SaveAsync(EnvironmentComparison comparison, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(comparison, nameof(comparison));

        using IScope scope = _scopeProvider.CreateWriteScope();
        scope.Database.Insert(ToDto(comparison));
        foreach (EnvironmentDifference difference in comparison.Differences)
        {
            scope.Database.Insert(ToDifferenceDto(comparison.Id, difference));
        }

        scope.Complete();
        return Task.FromResult(comparison);
    }

    public Task<EnvironmentComparison?> GetByIdAsync(Guid comparisonId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ComparisonDto? header = scope.Database.SingleOrDefault<ComparisonDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ComparisonsTableName} WHERE id = @0",
            comparisonId);
        if (header is null)
        {
            return Task.FromResult<EnvironmentComparison?>(null);
        }

        List<ComparisonDifferenceDto> rows = scope.Database.Fetch<ComparisonDifferenceDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ComparisonDifferencesTableName} WHERE comparisonId = @0",
            comparisonId);
        return Task.FromResult<EnvironmentComparison?>(FromDto(header, rows));
    }

    public Task<EnvironmentComparison?> GetLatestForPairAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ComparisonDto? header = scope.Database.FirstOrDefault<ComparisonDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.ComparisonsTableName}
             WHERE sourceEnvironmentId = @0 AND targetEnvironmentId = @1
             ORDER BY createdUtc DESC
             """,
            sourceEnvironmentId,
            targetEnvironmentId);
        if (header is null)
        {
            return Task.FromResult<EnvironmentComparison?>(null);
        }

        List<ComparisonDifferenceDto> rows = scope.Database.Fetch<ComparisonDifferenceDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ComparisonDifferencesTableName} WHERE comparisonId = @0",
            header.Id);
        return Task.FromResult<EnvironmentComparison?>(FromDto(header, rows));
    }

    public Task<IReadOnlyList<ComparisonListEntry>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ComparisonDto> rows = scope.Database.Fetch<ComparisonDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ComparisonsTableName} ORDER BY createdUtc DESC");

        IEnumerable<ComparisonDto> filtered = rows;
        if (sourceEnvironmentId is not null)
        {
            filtered = filtered.Where(r => r.SourceEnvironmentId == sourceEnvironmentId);
        }

        if (targetEnvironmentId is not null)
        {
            filtered = filtered.Where(r => r.TargetEnvironmentId == targetEnvironmentId);
        }

        IReadOnlyList<ComparisonListEntry> result = filtered
            .Skip(skip)
            .Take(take)
            .Select(ToListEntry)
            .ToArray();
        return Task.FromResult(result);
    }

    public Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<ComparisonDto> rows = scope.Database.Fetch<ComparisonDto>(
            $"SELECT sourceEnvironmentId, targetEnvironmentId FROM {EnvironmentManagerConstants.ComparisonsTableName}");
        IEnumerable<ComparisonDto> filtered = rows;
        if (sourceEnvironmentId is not null)
        {
            filtered = filtered.Where(r => r.SourceEnvironmentId == sourceEnvironmentId);
        }

        if (targetEnvironmentId is not null)
        {
            filtered = filtered.Where(r => r.TargetEnvironmentId == targetEnvironmentId);
        }

        return Task.FromResult(filtered.Count());
    }

    public Task<bool> IsSnapshotReferencedAsync(Guid snapshotId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        int count = scope.Database.ExecuteScalar<int>(
            $"""
             SELECT COUNT(*) FROM {EnvironmentManagerConstants.ComparisonsTableName}
             WHERE sourceSnapshotId = @0 OR targetSnapshotId = @0
             """,
            snapshotId);
        return Task.FromResult(count > 0);
    }

    private static ComparisonListEntry ToListEntry(ComparisonDto dto) =>
        new(
            dto.Id,
            dto.SourceEnvironmentId,
            dto.TargetEnvironmentId,
            dto.SourceSnapshotId,
            dto.TargetSnapshotId,
            new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)),
            dto.ComparisonSchemaVersion,
            dto.ComparisonFingerprint,
            dto.TotalCount,
            dto.AddedCount,
            dto.ModifiedCount,
            dto.RemovedCount,
            dto.ConflictCount,
            dto.UnchangedCount,
            dto.UnknownCount);

    private static ComparisonDto ToDto(EnvironmentComparison comparison) =>
        new()
        {
            Id = comparison.Id,
            SourceEnvironmentId = comparison.SourceEnvironmentId,
            TargetEnvironmentId = comparison.TargetEnvironmentId,
            SourceSnapshotId = comparison.SourceSnapshotId,
            TargetSnapshotId = comparison.TargetSnapshotId,
            CreatedUtc = comparison.CreatedUtc.UtcDateTime,
            ComparisonSchemaVersion = comparison.ComparisonSchemaVersion,
            SourceSnapshotFingerprint = comparison.SourceSnapshotFingerprint,
            TargetSnapshotFingerprint = comparison.TargetSnapshotFingerprint,
            SourceSnapshotCapturedUtc = comparison.SourceSnapshotCapturedUtc.UtcDateTime,
            TargetSnapshotCapturedUtc = comparison.TargetSnapshotCapturedUtc.UtcDateTime,
            ComparisonFingerprint = comparison.ComparisonFingerprint,
            TotalCount = comparison.Summary.Total,
            UnchangedCount = comparison.Summary.Unchanged,
            AddedCount = comparison.Summary.Added,
            ModifiedCount = comparison.Summary.Modified,
            RemovedCount = comparison.Summary.Removed,
            ConflictCount = comparison.Summary.Conflict,
            UnknownCount = comparison.Summary.Unknown,
            SummaryByKindJson = JsonSerializer.Serialize(comparison.Summary.ByKind, JsonOptions),
        };

    private static ComparisonDifferenceDto ToDifferenceDto(Guid comparisonId, EnvironmentDifference difference) =>
        new()
        {
            Id = Guid.NewGuid(),
            ComparisonId = comparisonId,
            Kind = (int)difference.Kind,
            State = (int)difference.State,
            MatchConfidence = (int)difference.MatchConfidence,
            StableKey = difference.StableKey,
            SourceIdentity = difference.SourceIdentity,
            TargetIdentity = difference.TargetIdentity,
            LogicalIdentity = difference.LogicalIdentity,
            DisplayName = difference.Name,
            SourceFingerprint = difference.SourceFingerprint,
            TargetFingerprint = difference.TargetFingerprint,
            Summary = difference.Summary,
            SourceCanonicalData = difference.Source?.CanonicalData,
            TargetCanonicalData = difference.Target?.CanonicalData,
            FieldDifferencesJson = difference.FieldDifferences.Count == 0
                ? null
                : JsonSerializer.Serialize(
                    difference.FieldDifferences.Select(f => new FieldDifferenceDto(f.Path, f.ChangeType.ToString(), f.SourceValue, f.TargetValue)),
                    JsonOptions),
            ConflictCode = difference.Conflict?.Code,
            ConflictMessage = difference.Conflict?.Message,
            ConflictCandidatesJson = difference.Conflict is null || difference.Conflict.CandidateIdentities.Count == 0
                ? null
                : JsonSerializer.Serialize(difference.Conflict.CandidateIdentities, JsonOptions),
            UnknownReasonCode = difference.UnknownReasonCode,
        };

    private static EnvironmentComparison FromDto(ComparisonDto header, List<ComparisonDifferenceDto> rows)
    {
        IReadOnlyList<EnvironmentDifference> differences = rows
            .Select(FromDifferenceDto)
            .ToArray();

        Dictionary<string, ComparisonKindSummary>? byKind = null;
        if (!string.IsNullOrWhiteSpace(header.SummaryByKindJson))
        {
            byKind = JsonSerializer.Deserialize<Dictionary<string, ComparisonKindSummary>>(header.SummaryByKindJson, JsonOptions);
        }

        var summary = new ComparisonSummary(
            header.TotalCount,
            header.UnchangedCount,
            header.AddedCount,
            header.ModifiedCount,
            header.RemovedCount,
            header.ConflictCount,
            header.UnknownCount,
            byKind);

        return new EnvironmentComparison(
            header.Id,
            header.SourceEnvironmentId,
            header.TargetEnvironmentId,
            header.SourceSnapshotId,
            header.TargetSnapshotId,
            new DateTimeOffset(DateTime.SpecifyKind(header.CreatedUtc, DateTimeKind.Utc)),
            header.ComparisonSchemaVersion,
            header.SourceSnapshotFingerprint,
            header.TargetSnapshotFingerprint,
            new DateTimeOffset(DateTime.SpecifyKind(header.SourceSnapshotCapturedUtc, DateTimeKind.Utc)),
            new DateTimeOffset(DateTime.SpecifyKind(header.TargetSnapshotCapturedUtc, DateTimeKind.Utc)),
            differences,
            header.ComparisonFingerprint,
            summary);
    }

    private static EnvironmentDifference FromDifferenceDto(ComparisonDifferenceDto dto)
    {
        SnapshotItem? source = dto.SourceIdentity is null
            ? null
            : new SnapshotItem(
                (SnapshotItemKind)dto.Kind,
                dto.SourceIdentity,
                dto.DisplayName,
                dto.SourceFingerprint ?? "missing",
                canonicalData: dto.SourceCanonicalData,
                logicalAlias: ExtractAlias(dto.LogicalIdentity));

        SnapshotItem? target = dto.TargetIdentity is null
            ? null
            : new SnapshotItem(
                (SnapshotItemKind)dto.Kind,
                dto.TargetIdentity,
                dto.DisplayName,
                dto.TargetFingerprint ?? "missing",
                canonicalData: dto.TargetCanonicalData,
                logicalAlias: ExtractAlias(dto.LogicalIdentity));

        FieldDifference[] fields = Array.Empty<FieldDifference>();
        if (!string.IsNullOrWhiteSpace(dto.FieldDifferencesJson))
        {
            FieldDifferenceDto[]? parsed = JsonSerializer.Deserialize<FieldDifferenceDto[]>(dto.FieldDifferencesJson, JsonOptions);
            fields = (parsed ?? Array.Empty<FieldDifferenceDto>())
                .Select(f => new FieldDifference(
                    f.Path,
                    Enum.TryParse<FieldChangeType>(f.ChangeType, true, out FieldChangeType change)
                        ? change
                        : FieldChangeType.Changed,
                    f.SourceValue,
                    f.TargetValue))
                .ToArray();
        }

        DifferenceConflict? conflict = null;
        if (!string.IsNullOrWhiteSpace(dto.ConflictCode))
        {
            string[] candidates = Array.Empty<string>();
            if (!string.IsNullOrWhiteSpace(dto.ConflictCandidatesJson))
            {
                candidates = JsonSerializer.Deserialize<string[]>(dto.ConflictCandidatesJson, JsonOptions) ?? Array.Empty<string>();
            }

            conflict = new DifferenceConflict(dto.ConflictCode, dto.ConflictMessage ?? dto.ConflictCode, candidates);
        }

        return new EnvironmentDifference(
            (SnapshotItemKind)dto.Kind,
            dto.StableKey,
            (DifferenceState)dto.State,
            source,
            target,
            dto.Summary,
            (MatchConfidence)dto.MatchConfidence,
            dto.LogicalIdentity,
            fields,
            conflict,
            dto.UnknownReasonCode);
    }

    private static string? ExtractAlias(string? logicalIdentity)
    {
        if (string.IsNullOrWhiteSpace(logicalIdentity))
        {
            return null;
        }

        int idx = logicalIdentity.IndexOf(':');
        return idx < 0 ? logicalIdentity : logicalIdentity[(idx + 1)..];
    }

    private sealed record FieldDifferenceDto(string Path, string ChangeType, string? SourceValue, string? TargetValue);
}
