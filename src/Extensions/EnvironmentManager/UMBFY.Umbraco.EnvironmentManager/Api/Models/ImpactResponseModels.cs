using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class ImpactAnalysisResponseModel
{
    public required Guid Id { get; init; }
    public required Guid ComparisonId { get; init; }
    public required Guid SourceSnapshotId { get; init; }
    public required Guid TargetSnapshotId { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public required string SchemaVersion { get; init; }
    public required string PolicyVersion { get; init; }
    public required string ComparisonFingerprint { get; init; }
    public required string DependencyGraphFingerprint { get; init; }
    public required string ImpactFingerprint { get; init; }
    public required ImpactSummaryResponseModel Summary { get; init; }
    public required bool Truncated { get; init; }
    public string? TruncationDetail { get; init; }
    public required bool TargetHasActiveDrift { get; init; }
    public required IReadOnlyList<ImpactFindingResponseModel> Findings { get; init; }
}

public sealed class ImpactSummaryResponseModel
{
    public required int TotalChanges { get; init; }
    public required int Info { get; init; }
    public required int Low { get; init; }
    public required int Medium { get; init; }
    public required int High { get; init; }
    public required int Critical { get; init; }
    public required int Blocking { get; init; }
    public required int Advisory { get; init; }
    public required int DestructiveChanges { get; init; }
    public required int MissingDependencies { get; init; }
    public required int AffectedDependents { get; init; }
    public required int Conflicts { get; init; }
    public required int Unknown { get; init; }
    public required string OverallRisk { get; init; }
    public required string PlanningReadiness { get; init; }
    public required IReadOnlyDictionary<string, int> ByKind { get; init; }
    public required IReadOnlyDictionary<string, int> ByDifferenceState { get; init; }
    public required IReadOnlyDictionary<string, int> ByChangeNature { get; init; }
}

public sealed class ImpactFindingResponseModel
{
    public required Guid Id { get; init; }
    public required string DifferenceStableKey { get; init; }
    public required string Kind { get; init; }
    public required string DifferenceState { get; init; }
    public required string DisplayName { get; init; }
    public required string ChangeNature { get; init; }
    public required string RiskLevel { get; init; }
    public required int RiskScore { get; init; }
    public required string Disposition { get; init; }
    public required bool BlocksAutomaticPlanning { get; init; }
    public required int DirectDependentCount { get; init; }
    public required int TransitiveDependentCount { get; init; }
    public required IReadOnlyList<string> DirectDependents { get; init; }
    public required IReadOnlyList<string> TransitiveDependents { get; init; }
    public required IReadOnlyList<string> MissingDependencies { get; init; }
    public required IReadOnlyList<string> BrokenDependencies { get; init; }
    public required IReadOnlyList<DestructiveChangeResponseModel> DestructiveChanges { get; init; }
    public required IReadOnlyList<RiskFactorResponseModel> RiskFactors { get; init; }
    public required IReadOnlyList<string> Reasons { get; init; }
    public required IReadOnlyList<string> Evidence { get; init; }
    public required bool Truncated { get; init; }
}

public sealed class RiskFactorResponseModel
{
    public required string Code { get; init; }
    public required int Contribution { get; init; }
    public required string Message { get; init; }
    public string? Evidence { get; init; }
    public required bool BlocksAutomaticPlanning { get; init; }
}

public sealed class DestructiveChangeResponseModel
{
    public required string Code { get; init; }
    public required string Description { get; init; }
    public string? EvidencePath { get; init; }
}

public sealed class ImpactFindingPageResponseModel
{
    public required ImpactAnalysisResponseModel Analysis { get; init; }
    public required IReadOnlyList<ImpactFindingResponseModel> Findings { get; init; }
    public required int TotalFiltered { get; init; }
}

public static class ImpactMapper
{
    public static ImpactAnalysisResponseModel Map(ImpactAnalysis analysis, bool includeFindings = true) =>
        new()
        {
            Id = analysis.Id,
            ComparisonId = analysis.ComparisonId,
            SourceSnapshotId = analysis.SourceSnapshotId,
            TargetSnapshotId = analysis.TargetSnapshotId,
            CreatedUtc = analysis.CreatedUtc,
            SchemaVersion = analysis.SchemaVersion,
            PolicyVersion = analysis.PolicyVersion,
            ComparisonFingerprint = analysis.ComparisonFingerprint,
            DependencyGraphFingerprint = analysis.DependencyGraphFingerprint,
            ImpactFingerprint = analysis.ImpactFingerprint,
            Summary = MapSummary(analysis.Summary),
            Truncated = analysis.Truncated,
            TruncationDetail = analysis.TruncationDetail,
            TargetHasActiveDrift = analysis.TargetHasActiveDrift,
            Findings = includeFindings
                ? analysis.Findings.Select(MapFinding).ToArray()
                : Array.Empty<ImpactFindingResponseModel>(),
        };

    public static ImpactFindingPageResponseModel MapPage(ImpactFindingPage page) =>
        new()
        {
            Analysis = Map(page.Analysis, includeFindings: false),
            Findings = page.Findings.Select(MapFinding).ToArray(),
            TotalFiltered = page.TotalFiltered,
        };

    private static ImpactSummaryResponseModel MapSummary(ImpactSummary s) =>
        new()
        {
            TotalChanges = s.TotalChanges,
            Info = s.Info,
            Low = s.Low,
            Medium = s.Medium,
            High = s.High,
            Critical = s.Critical,
            Blocking = s.Blocking,
            Advisory = s.Advisory,
            DestructiveChanges = s.DestructiveChanges,
            MissingDependencies = s.MissingDependencies,
            AffectedDependents = s.AffectedDependents,
            Conflicts = s.Conflicts,
            Unknown = s.Unknown,
            OverallRisk = s.OverallRisk.ToString(),
            PlanningReadiness = s.PlanningReadiness.ToString(),
            ByKind = s.ByKind,
            ByDifferenceState = s.ByDifferenceState,
            ByChangeNature = s.ByChangeNature,
        };

    private static ImpactFindingResponseModel MapFinding(ImpactFinding f) =>
        new()
        {
            Id = f.Id,
            DifferenceStableKey = f.DifferenceStableKey,
            Kind = f.Kind.ToString(),
            DifferenceState = f.DifferenceState.ToString(),
            DisplayName = f.DisplayName,
            ChangeNature = f.ChangeNature.ToString(),
            RiskLevel = f.RiskLevel.ToString(),
            RiskScore = f.RiskScore,
            Disposition = f.Disposition.ToString(),
            BlocksAutomaticPlanning = f.BlocksAutomaticPlanning,
            DirectDependentCount = f.DirectDependentCount,
            TransitiveDependentCount = f.TransitiveDependentCount,
            DirectDependents = f.DirectDependents,
            TransitiveDependents = f.TransitiveDependents,
            MissingDependencies = f.MissingDependencies,
            BrokenDependencies = f.BrokenDependencies,
            DestructiveChanges = f.DestructiveChanges.Select(d => new DestructiveChangeResponseModel
            {
                Code = d.Code,
                Description = d.Description,
                EvidencePath = d.EvidencePath,
            }).ToArray(),
            RiskFactors = f.RiskFactors.Select(r => new RiskFactorResponseModel
            {
                Code = r.Code,
                Contribution = r.Contribution,
                Message = r.Message,
                Evidence = r.Evidence,
                BlocksAutomaticPlanning = r.BlocksAutomaticPlanning,
            }).ToArray(),
            Reasons = f.Reasons,
            Evidence = f.Evidence,
            Truncated = f.Truncated,
        };
}
