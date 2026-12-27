using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies.Extractors;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Pure snapshot→graph dependency analysis engine.
/// Does not query Umbraco, HTTP, or persistence.
/// </summary>
public sealed class DependencyAnalysisEngine
{
    public const int DefaultMaxNodes = 50_000;
    public const int DefaultMaxEdges = 200_000;
    public const int DefaultMaxCycles = DependencyCycleDetector.DefaultMaxCycles;

    private readonly IReadOnlyList<IDependencyExtractor> _extractors;

    public DependencyAnalysisEngine(IEnumerable<IDependencyExtractor>? extractors = null)
    {
        // DI may inject an empty IEnumerable<IDependencyExtractor> when none are registered —
        // treat empty as "use built-in defaults", not as an intentional no-op.
        IDependencyExtractor[] resolved = (extractors ?? Array.Empty<IDependencyExtractor>()).ToArray();
        _extractors = resolved.Length > 0 ? resolved : CreateDefaultExtractors().ToArray();
    }

    public static IReadOnlyList<IDependencyExtractor> CreateDefaultExtractors() =>
    [
        new DocumentTypeDependencyExtractor(),
        new ElementTypeDependencyExtractor(),
        new CompositionDependencyExtractor(),
        new DataTypeDependencyExtractor(),
        new TemplateDependencyExtractor(),
        new DictionaryDependencyExtractor(),
        new LanguageDependencyExtractor(),
        new DomainDependencyExtractor(),
        new ContentDependencyExtractor(),
    ];

    public DependencyAnalysis AnalyzeSnapshot(
        EnvironmentSnapshot snapshot,
        Guid? analysisId = null,
        DateTimeOffset? createdUtc = null,
        int maxNodes = DefaultMaxNodes,
        int maxEdges = DefaultMaxEdges,
        int maxCycles = DefaultMaxCycles)
    {
        Ensure.NotNull(snapshot, nameof(snapshot));
        if (snapshot.Status != SnapshotCaptureStatus.Completed)
        {
            throw new InvalidOperationException("Dependency analysis requires a Completed snapshot.");
        }

        bool truncated = false;
        string? truncationDetail = null;
        IReadOnlyList<SnapshotItem> items = snapshot.Items;
        if (items.Count > maxNodes)
        {
            truncated = true;
            truncationDetail = $"Node count truncated from {items.Count} to {maxNodes}.";
            items = items
                .OrderBy(i => (int)i.Kind)
                .ThenBy(i => i.StableKey, StringComparer.Ordinal)
                .Take(maxNodes)
                .ToArray();
        }

        var nodes = items.Select(DependencyNode.FromSnapshotItem).ToArray();
        var index = new DependencySnapshotIndex(items);
        var edgeSet = new HashSet<string>(StringComparer.Ordinal);
        var edges = new List<DependencyEdge>();

        foreach (SnapshotItem item in items)
        {
            foreach (IDependencyExtractor extractor in _extractors)
            {
                if (!extractor.SupportedKinds.Contains(item.Kind))
                {
                    continue;
                }

                foreach (DependencyReference reference in extractor.Extract(item))
                {
                    DependencyEdge edge = DependencyResolver.Resolve(reference, index);
                    string dedupe =
                        $"{edge.FromStableKey}|{edge.ToStableKey}|{(int)edge.Type}|{edge.EvidencePath}|{(int)edge.Resolution}";
                    if (!edgeSet.Add(dedupe))
                    {
                        continue;
                    }

                    edges.Add(edge);
                    if (edges.Count >= maxEdges)
                    {
                        truncated = true;
                        truncationDetail = (truncationDetail ?? string.Empty) +
                            $" Edge count truncated at {maxEdges}.";
                        break;
                    }
                }

                if (edges.Count >= maxEdges)
                {
                    break;
                }
            }

            if (edges.Count >= maxEdges)
            {
                break;
            }
        }

        var graph = new DependencyGraph(nodes, edges);
        IReadOnlyList<DependencyCycle> cycles = DependencyCycleDetector.Detect(graph, resolvedOnly: true, maxCycles);
        DependencyOrder order = DependencyTopologicalSorter.Sort(graph, cycles);
        string fingerprint = DependencyGraphFingerprint.Compute(
            DependencyGraphSchemaVersion.CurrentLabel,
            snapshot.StateFingerprint,
            graph.Nodes,
            graph.Edges);

        DependencySummary summary = BuildSummary(graph, cycles);

        return new DependencyAnalysis(
            analysisId ?? Guid.NewGuid(),
            snapshot.SnapshotId,
            comparisonId: null,
            createdUtc ?? DateTimeOffset.UtcNow,
            DependencyGraphSchemaVersion.CurrentLabel,
            snapshot.StateFingerprint,
            fingerprint,
            graph.Nodes,
            graph.Edges,
            missingDependencies: Array.Empty<MissingDependency>(),
            ambiguousDependencies: graph.Edges.Where(e => e.Resolution == DependencyResolution.Ambiguous).ToArray(),
            cycles,
            order,
            summary,
            truncated,
            truncationDetail);
    }

    public DependencyAnalysis AnalyzeComparison(
        EnvironmentSnapshot sourceSnapshot,
        EnvironmentSnapshot targetSnapshot,
        EnvironmentComparison comparison,
        Guid? analysisId = null,
        DateTimeOffset? createdUtc = null)
    {
        Ensure.NotNull(comparison, nameof(comparison));
        DependencyAnalysis sourceAnalysis = AnalyzeSnapshot(sourceSnapshot, analysisId, createdUtc);
        var sourceGraph = new DependencyGraph(sourceAnalysis.Nodes, sourceAnalysis.Edges);
        ComparisonDependencyAnalyzer.ComparisonOverlay overlay =
            ComparisonDependencyAnalyzer.Analyze(sourceGraph, comparison, targetSnapshot);

        DependencySummary summary = new(
            sourceAnalysis.Summary.Nodes,
            sourceAnalysis.Summary.Edges,
            sourceAnalysis.Summary.Resolved,
            overlay.Missing.Count,
            sourceAnalysis.Summary.Ambiguous,
            sourceAnalysis.Summary.Unsupported,
            sourceAnalysis.Summary.Invalid,
            sourceAnalysis.Summary.Cycles,
            sourceAnalysis.Summary.ByDependencyType,
            sourceAnalysis.Summary.ByItemKind);

        return new DependencyAnalysis(
            sourceAnalysis.Id,
            sourceAnalysis.SnapshotId,
            comparison.Id,
            sourceAnalysis.CreatedUtc,
            sourceAnalysis.GraphSchemaVersion,
            sourceAnalysis.SnapshotFingerprint,
            sourceAnalysis.GraphFingerprint,
            sourceAnalysis.Nodes,
            sourceAnalysis.Edges,
            overlay.Missing,
            sourceAnalysis.AmbiguousDependencies,
            sourceAnalysis.Cycles,
            sourceAnalysis.Order,
            summary,
            sourceAnalysis.Truncated,
            sourceAnalysis.TruncationDetail);
    }

    public DependencyGraph BuildGraph(EnvironmentSnapshot snapshot)
    {
        DependencyAnalysis analysis = AnalyzeSnapshot(snapshot);
        return new DependencyGraph(analysis.Nodes, analysis.Edges);
    }

    private static DependencySummary BuildSummary(DependencyGraph graph, IReadOnlyList<DependencyCycle> cycles)
    {
        int resolved = graph.Edges.Count(e => e.Resolution == DependencyResolution.Resolved);
        int missing = graph.Edges.Count(e => e.Resolution == DependencyResolution.Missing);
        int ambiguous = graph.Edges.Count(e => e.Resolution == DependencyResolution.Ambiguous);
        int unsupported = graph.Edges.Count(e => e.Resolution == DependencyResolution.Unsupported);
        int invalid = graph.Edges.Count(e => e.Resolution == DependencyResolution.Invalid);

        var byType = graph.Edges
            .GroupBy(e => e.Type.ToString())
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        var byKind = graph.Nodes
            .GroupBy(n => n.Kind.ToString())
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);

        return new DependencySummary(
            graph.Nodes.Count,
            graph.Edges.Count,
            resolved,
            missing,
            ambiguous,
            unsupported,
            invalid,
            cycles.Count,
            byType,
            byKind);
    }
}
