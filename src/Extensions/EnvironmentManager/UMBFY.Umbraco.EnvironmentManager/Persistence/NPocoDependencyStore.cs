using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoDependencyStore : IDependencyStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoDependencyStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<DependencyAnalysis> SaveAsync(DependencyAnalysis analysis, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(analysis, nameof(analysis));

        using IScope scope = _scopeProvider.CreateWriteScope();
        DependencyAnalysisDto? existing = scope.Database.SingleOrDefault<DependencyAnalysisDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DependencyAnalysesTableName} WHERE id = @0",
            analysis.Id);
        DependencyAnalysisDto dto = ToDto(analysis);
        if (existing is null)
        {
            scope.Database.Insert(dto);
        }
        else
        {
            scope.Database.Update(dto);
        }

        scope.Complete();
        return Task.FromResult(analysis);
    }

    public Task<DependencyAnalysis?> GetByIdAsync(Guid analysisId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DependencyAnalysisDto? dto = scope.Database.SingleOrDefault<DependencyAnalysisDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DependencyAnalysesTableName} WHERE id = @0",
            analysisId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<DependencyAnalysis?> GetBySnapshotFingerprintAsync(
        Guid snapshotId,
        string snapshotFingerprint,
        string graphSchemaVersion,
        Guid? comparisonId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        DependencyAnalysisDto? dto = comparisonId is null
            ? scope.Database.FirstOrDefault<DependencyAnalysisDto>(
                $"""
                 SELECT * FROM {EnvironmentManagerConstants.DependencyAnalysesTableName}
                 WHERE snapshotId = @0 AND snapshotFingerprint = @1 AND graphSchemaVersion = @2 AND comparisonId IS NULL
                 ORDER BY createdUtc DESC
                 """,
                snapshotId,
                snapshotFingerprint,
                graphSchemaVersion)
            : scope.Database.FirstOrDefault<DependencyAnalysisDto>(
                $"""
                 SELECT * FROM {EnvironmentManagerConstants.DependencyAnalysesTableName}
                 WHERE snapshotId = @0 AND snapshotFingerprint = @1 AND graphSchemaVersion = @2 AND comparisonId = @3
                 ORDER BY createdUtc DESC
                 """,
                snapshotId,
                snapshotFingerprint,
                graphSchemaVersion,
                comparisonId);

        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<IReadOnlyList<DependencyAnalysisListEntry>> ListAsync(
        Guid? snapshotId = null,
        Guid? comparisonId = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);

        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        List<DependencyAnalysisDto> rows = scope.Database.Fetch<DependencyAnalysisDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.DependencyAnalysesTableName} ORDER BY createdUtc DESC");

        IEnumerable<DependencyAnalysisDto> filtered = rows;
        if (snapshotId is not null)
        {
            filtered = filtered.Where(r => r.SnapshotId == snapshotId);
        }

        if (comparisonId is not null)
        {
            filtered = filtered.Where(r => r.ComparisonId == comparisonId);
        }

        IReadOnlyList<DependencyAnalysisListEntry> page = filtered
            .Skip(skip)
            .Take(take)
            .Select(r => new DependencyAnalysisListEntry(
                r.Id,
                r.SnapshotId,
                r.ComparisonId,
                DateTime.SpecifyKind(r.CreatedUtc, DateTimeKind.Utc),
                r.GraphSchemaVersion,
                r.SnapshotFingerprint,
                r.GraphFingerprint,
                r.Nodes,
                r.Edges,
                r.Missing,
                r.Ambiguous,
                r.Cycles))
            .ToArray();

        return Task.FromResult(page);
    }

    private static DependencyAnalysisDto ToDto(DependencyAnalysis analysis) =>
        new()
        {
            Id = analysis.Id,
            SnapshotId = analysis.SnapshotId,
            ComparisonId = analysis.ComparisonId,
            CreatedUtc = analysis.CreatedUtc.UtcDateTime,
            GraphSchemaVersion = analysis.GraphSchemaVersion,
            SnapshotFingerprint = analysis.SnapshotFingerprint,
            GraphFingerprint = analysis.GraphFingerprint,
            Nodes = analysis.Summary.Nodes,
            Edges = analysis.Summary.Edges,
            Resolved = analysis.Summary.Resolved,
            Missing = analysis.Summary.Missing,
            Ambiguous = analysis.Summary.Ambiguous,
            Unsupported = analysis.Summary.Unsupported,
            Invalid = analysis.Summary.Invalid,
            Cycles = analysis.Summary.Cycles,
            Truncated = analysis.Truncated,
            TruncationDetail = analysis.TruncationDetail,
            PayloadJson = JsonSerializer.Serialize(ToPayload(analysis), JsonOptions),
        };

    private static DependencyAnalysis FromDto(DependencyAnalysisDto dto)
    {
        AnalysisPayload payload = JsonSerializer.Deserialize<AnalysisPayload>(dto.PayloadJson, JsonOptions)
            ?? new AnalysisPayload();

        var nodes = (payload.Nodes ?? []).Select(n => new DependencyNode(
            n.Kind,
            n.StableKey,
            n.LogicalIdentity,
            n.DisplayName,
            n.Fingerprint)).ToArray();

        var edges = (payload.Edges ?? []).Select(e => new DependencyEdge(
            e.FromStableKey,
            e.ToStableKey,
            e.Type,
            e.Requirement,
            e.Resolution,
            e.Confidence,
            e.EvidencePath,
            e.ToDisplayName,
            e.Detail)).ToArray();

        var missing = (payload.MissingDependencies ?? []).Select(m => new MissingDependency(
            m.RequiredByStableKey,
            m.RequiredByDisplayName,
            m.RequiredByKind,
            m.ComparisonState,
            m.Type,
            m.MissingStableKey,
            m.MissingDisplayName,
            m.MissingLogicalIdentity,
            m.EvidencePath,
            m.Requirement)).ToArray();

        var ambiguous = (payload.AmbiguousDependencies ?? []).Select(e => new DependencyEdge(
            e.FromStableKey,
            e.ToStableKey,
            e.Type,
            e.Requirement,
            e.Resolution,
            e.Confidence,
            e.EvidencePath,
            e.ToDisplayName,
            e.Detail)).ToArray();

        var cycles = (payload.Cycles ?? []).Select(c => new DependencyCycle(c.Path ?? [])).ToArray();
        var order = new DependencyOrder(
            payload.Order?.OrderedStableKeys ?? [],
            payload.Order?.IsComplete ?? false,
            (payload.Order?.ExcludedCycles ?? []).Select(c => new DependencyCycle(c.Path ?? [])).ToArray());

        var summary = new DependencySummary(
            dto.Nodes,
            dto.Edges,
            dto.Resolved,
            dto.Missing,
            dto.Ambiguous,
            dto.Unsupported,
            dto.Invalid,
            dto.Cycles,
            payload.SummaryByDependencyType ?? new Dictionary<string, int>(StringComparer.Ordinal),
            payload.SummaryByItemKind ?? new Dictionary<string, int>(StringComparer.Ordinal));

        return new DependencyAnalysis(
            dto.Id,
            dto.SnapshotId,
            dto.ComparisonId,
            DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc),
            dto.GraphSchemaVersion,
            dto.SnapshotFingerprint,
            dto.GraphFingerprint,
            nodes,
            edges,
            missing,
            ambiguous,
            cycles,
            order,
            summary,
            dto.Truncated,
            dto.TruncationDetail);
    }

    private static AnalysisPayload ToPayload(DependencyAnalysis analysis) =>
        new()
        {
            Nodes = analysis.Nodes.Select(n => new NodePayload(n.Kind, n.StableKey, n.LogicalIdentity, n.DisplayName, n.Fingerprint)).ToArray(),
            Edges = analysis.Edges.Select(EdgePayload.From).ToArray(),
            MissingDependencies = analysis.MissingDependencies.Select(m => new MissingPayload(
                m.RequiredByStableKey,
                m.RequiredByDisplayName,
                m.RequiredByKind,
                m.ComparisonState,
                m.Type,
                m.MissingStableKey,
                m.MissingDisplayName,
                m.MissingLogicalIdentity,
                m.EvidencePath,
                m.Requirement)).ToArray(),
            AmbiguousDependencies = analysis.AmbiguousDependencies.Select(EdgePayload.From).ToArray(),
            Cycles = analysis.Cycles.Select(c => new CyclePayload(c.Path.ToArray())).ToArray(),
            Order = new OrderPayload(
                analysis.Order.OrderedStableKeys.ToArray(),
                analysis.Order.IsComplete,
                analysis.Order.ExcludedCycles.Select(c => new CyclePayload(c.Path.ToArray())).ToArray()),
            SummaryByDependencyType = analysis.Summary.ByDependencyType,
            SummaryByItemKind = analysis.Summary.ByItemKind,
        };

    private sealed class AnalysisPayload
    {
        public NodePayload[]? Nodes { get; set; }
        public EdgePayload[]? Edges { get; set; }
        public MissingPayload[]? MissingDependencies { get; set; }
        public EdgePayload[]? AmbiguousDependencies { get; set; }
        public CyclePayload[]? Cycles { get; set; }
        public OrderPayload? Order { get; set; }
        public IReadOnlyDictionary<string, int>? SummaryByDependencyType { get; set; }
        public IReadOnlyDictionary<string, int>? SummaryByItemKind { get; set; }
    }

    private sealed record NodePayload(
        SnapshotItemKind Kind,
        string StableKey,
        string? LogicalIdentity,
        string DisplayName,
        string Fingerprint);

    private sealed record EdgePayload(
        string FromStableKey,
        string ToStableKey,
        DependencyType Type,
        DependencyRequirement Requirement,
        DependencyResolution Resolution,
        MatchConfidence Confidence,
        string EvidencePath,
        string? ToDisplayName,
        string? Detail)
    {
        public static EdgePayload From(DependencyEdge e) =>
            new(e.FromStableKey, e.ToStableKey, e.Type, e.Requirement, e.Resolution, e.Confidence, e.EvidencePath, e.ToDisplayName, e.Detail);
    }

    private sealed record MissingPayload(
        string RequiredByStableKey,
        string RequiredByDisplayName,
        SnapshotItemKind RequiredByKind,
        DifferenceState? ComparisonState,
        DependencyType Type,
        string MissingStableKey,
        string? MissingDisplayName,
        string? MissingLogicalIdentity,
        string EvidencePath,
        DependencyRequirement Requirement);

    private sealed record CyclePayload(string[] Path);

    private sealed record OrderPayload(string[] OrderedStableKeys, bool IsComplete, CyclePayload[] ExcludedCycles);
}
