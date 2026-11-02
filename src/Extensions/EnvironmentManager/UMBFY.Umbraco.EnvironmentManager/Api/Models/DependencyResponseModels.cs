using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

namespace UMBFY.Umbraco.EnvironmentManager.Api.Models;

public sealed class DependencyAnalysisResponseModel
{
    public required Guid Id { get; init; }
    public required Guid SnapshotId { get; init; }
    public Guid? ComparisonId { get; init; }
    public required DateTimeOffset CreatedUtc { get; init; }
    public required string GraphSchemaVersion { get; init; }
    public required string SnapshotFingerprint { get; init; }
    public required string GraphFingerprint { get; init; }
    public required DependencySummaryResponseModel Summary { get; init; }
    public required IReadOnlyList<DependencyCycleResponseModel> Cycles { get; init; }
    public required DependencyOrderResponseModel Order { get; init; }
    public required bool Truncated { get; init; }
    public string? TruncationDetail { get; init; }
    public required IReadOnlyList<DependencyNodeResponseModel> Nodes { get; init; }
    public required IReadOnlyList<DependencyEdgeResponseModel> Edges { get; init; }
    public required IReadOnlyList<MissingDependencyResponseModel> MissingDependencies { get; init; }
    public required IReadOnlyList<DependencyEdgeResponseModel> AmbiguousDependencies { get; init; }
}

public sealed class DependencySummaryResponseModel
{
    public required int Nodes { get; init; }
    public required int Edges { get; init; }
    public required int Resolved { get; init; }
    public required int Missing { get; init; }
    public required int Ambiguous { get; init; }
    public required int Unsupported { get; init; }
    public required int Invalid { get; init; }
    public required int Cycles { get; init; }
    public required IReadOnlyDictionary<string, int> ByDependencyType { get; init; }
    public required IReadOnlyDictionary<string, int> ByItemKind { get; init; }
}

public sealed class DependencyNodeResponseModel
{
    public required string Kind { get; init; }
    public required string StableKey { get; init; }
    public string? LogicalIdentity { get; init; }
    public required string DisplayName { get; init; }
    public required string Fingerprint { get; init; }
}

public sealed class DependencyEdgeResponseModel
{
    public required string FromStableKey { get; init; }
    public required string ToStableKey { get; init; }
    public required string Type { get; init; }
    public required string Requirement { get; init; }
    public required string Resolution { get; init; }
    public required string Confidence { get; init; }
    public required string EvidencePath { get; init; }
    public string? ToDisplayName { get; init; }
    public string? Detail { get; init; }
    public bool? IsDirect { get; init; }
    public DependencyNodeResponseModel? ToNode { get; init; }
}

public sealed class MissingDependencyResponseModel
{
    public required string RequiredByStableKey { get; init; }
    public required string RequiredByDisplayName { get; init; }
    public required string RequiredByKind { get; init; }
    public string? ComparisonState { get; init; }
    public required string Type { get; init; }
    public required string MissingStableKey { get; init; }
    public string? MissingDisplayName { get; init; }
    public string? MissingLogicalIdentity { get; init; }
    public required string EvidencePath { get; init; }
    public required string Requirement { get; init; }
}

public sealed class DependencyCycleResponseModel
{
    public required IReadOnlyList<string> Path { get; init; }
    public required string Display { get; init; }
}

public sealed class DependencyOrderResponseModel
{
    public required IReadOnlyList<string> OrderedStableKeys { get; init; }
    public required bool IsComplete { get; init; }
    public required IReadOnlyList<DependencyCycleResponseModel> ExcludedCycles { get; init; }
}

public sealed class DependencyEdgePageResponseModel
{
    public required DependencyAnalysisResponseModel Analysis { get; init; }
    public required string RootStableKey { get; init; }
    public required IReadOnlyList<DependencyEdgeResponseModel> Items { get; init; }
    public required int TotalFiltered { get; init; }
    public required bool Truncated { get; init; }
}

public sealed class MissingDependencyPageResponseModel
{
    public required DependencyAnalysisResponseModel Analysis { get; init; }
    public required IReadOnlyList<MissingDependencyResponseModel> Items { get; init; }
    public required int TotalFiltered { get; init; }
}

public static class DependencyMapper
{
    public static DependencyAnalysisResponseModel Map(DependencyAnalysis analysis, bool includeGraph = true) =>
        new()
        {
            Id = analysis.Id,
            SnapshotId = analysis.SnapshotId,
            ComparisonId = analysis.ComparisonId,
            CreatedUtc = analysis.CreatedUtc,
            GraphSchemaVersion = analysis.GraphSchemaVersion,
            SnapshotFingerprint = analysis.SnapshotFingerprint,
            GraphFingerprint = analysis.GraphFingerprint,
            Summary = new DependencySummaryResponseModel
            {
                Nodes = analysis.Summary.Nodes,
                Edges = analysis.Summary.Edges,
                Resolved = analysis.Summary.Resolved,
                Missing = analysis.Summary.Missing,
                Ambiguous = analysis.Summary.Ambiguous,
                Unsupported = analysis.Summary.Unsupported,
                Invalid = analysis.Summary.Invalid,
                Cycles = analysis.Summary.Cycles,
                ByDependencyType = analysis.Summary.ByDependencyType,
                ByItemKind = analysis.Summary.ByItemKind,
            },
            Cycles = analysis.Cycles.Select(MapCycle).ToArray(),
            Order = new DependencyOrderResponseModel
            {
                OrderedStableKeys = analysis.Order.OrderedStableKeys,
                IsComplete = analysis.Order.IsComplete,
                ExcludedCycles = analysis.Order.ExcludedCycles.Select(MapCycle).ToArray(),
            },
            Truncated = analysis.Truncated,
            TruncationDetail = analysis.TruncationDetail,
            Nodes = includeGraph ? analysis.Nodes.Select(MapNode).ToArray() : Array.Empty<DependencyNodeResponseModel>(),
            Edges = includeGraph ? analysis.Edges.Select(e => MapEdge(e)).ToArray() : Array.Empty<DependencyEdgeResponseModel>(),
            MissingDependencies = analysis.MissingDependencies.Select(MapMissing).ToArray(),
            AmbiguousDependencies = analysis.AmbiguousDependencies.Select(e => MapEdge(e)).ToArray(),
        };

    public static DependencyEdgePageResponseModel MapPage(DependencyNodePage page) =>
        new()
        {
            Analysis = Map(page.Analysis, includeGraph: false),
            RootStableKey = page.RootStableKey,
            Items = page.Items.Select(v => MapEdge(v.Edge, v.ToNode, v.IsDirect)).ToArray(),
            TotalFiltered = page.TotalFiltered,
            Truncated = page.Truncated,
        };

    public static MissingDependencyPageResponseModel MapMissingPage(MissingDependencyPage page) =>
        new()
        {
            Analysis = Map(page.Analysis, includeGraph: false),
            Items = page.Items.Select(MapMissing).ToArray(),
            TotalFiltered = page.TotalFiltered,
        };

    private static DependencyNodeResponseModel MapNode(DependencyNode n) =>
        new()
        {
            Kind = n.Kind.ToString(),
            StableKey = n.StableKey,
            LogicalIdentity = n.LogicalIdentity,
            DisplayName = n.DisplayName,
            Fingerprint = n.Fingerprint,
        };

    private static DependencyEdgeResponseModel MapEdge(
        DependencyEdge e,
        DependencyNode? toNode = null,
        bool? isDirect = null) =>
        new()
        {
            FromStableKey = e.FromStableKey,
            ToStableKey = e.ToStableKey,
            Type = e.Type.ToString(),
            Requirement = e.Requirement.ToString(),
            Resolution = e.Resolution.ToString(),
            Confidence = e.Confidence.ToString(),
            EvidencePath = e.EvidencePath,
            ToDisplayName = e.ToDisplayName,
            Detail = e.Detail,
            IsDirect = isDirect,
            ToNode = toNode is null ? null : MapNode(toNode),
        };

    private static MissingDependencyResponseModel MapMissing(MissingDependency m) =>
        new()
        {
            RequiredByStableKey = m.RequiredByStableKey,
            RequiredByDisplayName = m.RequiredByDisplayName,
            RequiredByKind = m.RequiredByKind.ToString(),
            ComparisonState = m.ComparisonState?.ToString(),
            Type = m.Type.ToString(),
            MissingStableKey = m.MissingStableKey,
            MissingDisplayName = m.MissingDisplayName,
            MissingLogicalIdentity = m.MissingLogicalIdentity,
            EvidencePath = m.EvidencePath,
            Requirement = m.Requirement.ToString(),
        };

    private static DependencyCycleResponseModel MapCycle(DependencyCycle c) =>
        new()
        {
            Path = c.Path,
            Display = c.ToString(),
        };
}
