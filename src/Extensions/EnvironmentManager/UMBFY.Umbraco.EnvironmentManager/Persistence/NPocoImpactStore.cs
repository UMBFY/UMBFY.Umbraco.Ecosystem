using System.Text.Json;
using System.Text.Json.Serialization;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class NPocoImpactStore : IImpactStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly IScopeProvider _scopeProvider;

    public NPocoImpactStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = Ensure.NotNull(scopeProvider, nameof(scopeProvider));
    }

    public Task<ImpactAnalysis> SaveAsync(ImpactAnalysis analysis, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Ensure.NotNull(analysis, nameof(analysis));

        using IScope scope = _scopeProvider.CreateWriteScope();
        ImpactAnalysisDto? existing = scope.Database.SingleOrDefault<ImpactAnalysisDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ImpactAnalysesTableName} WHERE id = @0",
            analysis.Id);
        ImpactAnalysisDto dto = ToDto(analysis);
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

    public Task<ImpactAnalysis?> GetByIdAsync(Guid impactId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ImpactAnalysisDto? dto = scope.Database.SingleOrDefault<ImpactAnalysisDto>(
            $"SELECT * FROM {EnvironmentManagerConstants.ImpactAnalysesTableName} WHERE id = @0",
            impactId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<ImpactAnalysis?> GetByReuseKeyAsync(
        Guid comparisonId,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        string schemaVersion,
        string policyVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ImpactAnalysisDto? dto = scope.Database.FirstOrDefault<ImpactAnalysisDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.ImpactAnalysesTableName}
             WHERE comparisonId = @0
               AND comparisonFingerprint = @1
               AND dependencyGraphFingerprint = @2
               AND schemaVersion = @3
               AND policyVersion = @4
             ORDER BY createdUtc DESC
             """,
            comparisonId,
            comparisonFingerprint,
            dependencyGraphFingerprint,
            schemaVersion,
            policyVersion);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    public Task<ImpactAnalysis?> GetLatestForComparisonAsync(
        Guid comparisonId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
        ImpactAnalysisDto? dto = scope.Database.FirstOrDefault<ImpactAnalysisDto>(
            $"""
             SELECT * FROM {EnvironmentManagerConstants.ImpactAnalysesTableName}
             WHERE comparisonId = @0
             ORDER BY createdUtc DESC
             """,
            comparisonId);
        return Task.FromResult(dto is null ? null : FromDto(dto));
    }

    private static ImpactAnalysisDto ToDto(ImpactAnalysis analysis) =>
        new()
        {
            Id = analysis.Id,
            ComparisonId = analysis.ComparisonId,
            SourceSnapshotId = analysis.SourceSnapshotId,
            TargetSnapshotId = analysis.TargetSnapshotId,
            CreatedUtc = analysis.CreatedUtc.UtcDateTime,
            SchemaVersion = analysis.SchemaVersion,
            PolicyVersion = analysis.PolicyVersion,
            ComparisonFingerprint = analysis.ComparisonFingerprint,
            DependencyGraphFingerprint = analysis.DependencyGraphFingerprint,
            ImpactFingerprint = analysis.ImpactFingerprint,
            OverallRisk = (int)analysis.Summary.OverallRisk,
            PlanningReadiness = (int)analysis.Summary.PlanningReadiness,
            Blocking = analysis.Summary.Blocking,
            TotalChanges = analysis.Summary.TotalChanges,
            Truncated = analysis.Truncated,
            TruncationDetail = analysis.TruncationDetail,
            TargetHasActiveDrift = analysis.TargetHasActiveDrift,
            PayloadJson = JsonSerializer.Serialize(ToPayload(analysis), JsonOptions),
        };

    private static ImpactAnalysis FromDto(ImpactAnalysisDto dto)
    {
        AnalysisPayload payload = JsonSerializer.Deserialize<AnalysisPayload>(dto.PayloadJson, JsonOptions)
            ?? new AnalysisPayload();

        var findings = (payload.Findings ?? []).Select(f => new ImpactFinding(
            f.Id,
            f.DifferenceStableKey,
            f.Kind,
            f.DifferenceState,
            f.DisplayName,
            f.ChangeNature,
            f.RiskLevel,
            f.RiskScore,
            f.Disposition,
            f.BlocksAutomaticPlanning,
            f.DirectDependents ?? [],
            f.TransitiveDependents ?? [],
            f.MissingDependencies ?? [],
            f.BrokenDependencies ?? [],
            (f.DestructiveChanges ?? []).Select(d => new DestructiveChange(d.Code, d.Description, d.EvidencePath)).ToArray(),
            (f.RiskFactors ?? []).Select(r => new RiskFactor(r.Code, r.Contribution, r.Message, r.Evidence, r.BlocksAutomaticPlanning)).ToArray(),
            f.Reasons ?? [],
            f.Evidence ?? [],
            f.Truncated)).ToArray();

        var summary = new ImpactSummary(
            dto.TotalChanges,
            payload.Summary?.Info ?? 0,
            payload.Summary?.Low ?? 0,
            payload.Summary?.Medium ?? 0,
            payload.Summary?.High ?? 0,
            payload.Summary?.Critical ?? 0,
            dto.Blocking,
            payload.Summary?.Advisory ?? 0,
            payload.Summary?.DestructiveChanges ?? 0,
            payload.Summary?.MissingDependencies ?? 0,
            payload.Summary?.AffectedDependents ?? 0,
            payload.Summary?.Conflicts ?? 0,
            payload.Summary?.Unknown ?? 0,
            (ImpactRiskLevel)dto.OverallRisk,
            (PlanningReadiness)dto.PlanningReadiness,
            payload.Summary?.ByKind ?? new Dictionary<string, int>(StringComparer.Ordinal),
            payload.Summary?.ByDifferenceState ?? new Dictionary<string, int>(StringComparer.Ordinal),
            payload.Summary?.ByChangeNature ?? new Dictionary<string, int>(StringComparer.Ordinal));

        return new ImpactAnalysis(
            dto.Id,
            dto.ComparisonId,
            dto.SourceSnapshotId,
            dto.TargetSnapshotId,
            DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc),
            dto.SchemaVersion,
            dto.PolicyVersion,
            dto.ComparisonFingerprint,
            dto.DependencyGraphFingerprint,
            dto.ImpactFingerprint,
            findings,
            summary,
            dto.Truncated,
            dto.TruncationDetail,
            dto.TargetHasActiveDrift);
    }

    private static AnalysisPayload ToPayload(ImpactAnalysis analysis) =>
        new()
        {
            Findings = analysis.Findings.Select(f => new FindingPayload(
                f.Id,
                f.DifferenceStableKey,
                f.Kind,
                f.DifferenceState,
                f.DisplayName,
                f.ChangeNature,
                f.RiskLevel,
                f.RiskScore,
                f.Disposition,
                f.BlocksAutomaticPlanning,
                f.DirectDependents.ToArray(),
                f.TransitiveDependents.ToArray(),
                f.MissingDependencies.ToArray(),
                f.BrokenDependencies.ToArray(),
                f.DestructiveChanges.Select(d => new DestructivePayload(d.Code, d.Description, d.EvidencePath)).ToArray(),
                f.RiskFactors.Select(r => new FactorPayload(r.Code, r.Contribution, r.Message, r.Evidence, r.BlocksAutomaticPlanning)).ToArray(),
                f.Reasons.ToArray(),
                f.Evidence.ToArray(),
                f.Truncated)).ToArray(),
            Summary = new SummaryPayload(
                analysis.Summary.Info,
                analysis.Summary.Low,
                analysis.Summary.Medium,
                analysis.Summary.High,
                analysis.Summary.Critical,
                analysis.Summary.Advisory,
                analysis.Summary.DestructiveChanges,
                analysis.Summary.MissingDependencies,
                analysis.Summary.AffectedDependents,
                analysis.Summary.Conflicts,
                analysis.Summary.Unknown,
                analysis.Summary.ByKind,
                analysis.Summary.ByDifferenceState,
                analysis.Summary.ByChangeNature),
        };

    private sealed class AnalysisPayload
    {
        public FindingPayload[]? Findings { get; set; }
        public SummaryPayload? Summary { get; set; }
    }

    private sealed record FindingPayload(
        Guid Id,
        string DifferenceStableKey,
        SnapshotItemKind Kind,
        DifferenceState DifferenceState,
        string DisplayName,
        ChangeNature ChangeNature,
        ImpactRiskLevel RiskLevel,
        int RiskScore,
        ImpactDisposition Disposition,
        bool BlocksAutomaticPlanning,
        string[]? DirectDependents,
        string[]? TransitiveDependents,
        string[]? MissingDependencies,
        string[]? BrokenDependencies,
        DestructivePayload[]? DestructiveChanges,
        FactorPayload[]? RiskFactors,
        string[]? Reasons,
        string[]? Evidence,
        bool Truncated);

    private sealed record DestructivePayload(string Code, string Description, string? EvidencePath);
    private sealed record FactorPayload(string Code, int Contribution, string Message, string? Evidence, bool BlocksAutomaticPlanning);

    private sealed record SummaryPayload(
        int Info,
        int Low,
        int Medium,
        int High,
        int Critical,
        int Advisory,
        int DestructiveChanges,
        int MissingDependencies,
        int AffectedDependents,
        int Conflicts,
        int Unknown,
        IReadOnlyDictionary<string, int> ByKind,
        IReadOnlyDictionary<string, int> ByDifferenceState,
        IReadOnlyDictionary<string, int> ByChangeNature);
}
