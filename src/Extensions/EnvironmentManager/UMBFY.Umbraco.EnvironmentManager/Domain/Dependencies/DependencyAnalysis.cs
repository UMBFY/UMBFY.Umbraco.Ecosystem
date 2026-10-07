using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Result of analyzing a snapshot graph, optionally overlaid with comparison-aware findings.
/// </summary>
public sealed class DependencyAnalysis
{
    public DependencyAnalysis(
        Guid id,
        Guid snapshotId,
        Guid? comparisonId,
        DateTimeOffset createdUtc,
        string graphSchemaVersion,
        string snapshotFingerprint,
        string graphFingerprint,
        IReadOnlyList<DependencyNode> nodes,
        IReadOnlyList<DependencyEdge> edges,
        IReadOnlyList<MissingDependency> missingDependencies,
        IReadOnlyList<DependencyEdge> ambiguousDependencies,
        IReadOnlyList<DependencyCycle> cycles,
        DependencyOrder order,
        DependencySummary summary,
        bool truncated,
        string? truncationDetail = null)
    {
        Id = id;
        SnapshotId = snapshotId;
        ComparisonId = comparisonId;
        CreatedUtc = createdUtc;
        GraphSchemaVersion = Ensure.NotEmpty(graphSchemaVersion, nameof(graphSchemaVersion));
        SnapshotFingerprint = Ensure.NotEmpty(snapshotFingerprint, nameof(snapshotFingerprint));
        GraphFingerprint = Ensure.NotEmpty(graphFingerprint, nameof(graphFingerprint));
        Nodes = Ensure.NotNull(nodes, nameof(nodes)).ToArray();
        Edges = Ensure.NotNull(edges, nameof(edges)).ToArray();
        MissingDependencies = Ensure.NotNull(missingDependencies, nameof(missingDependencies)).ToArray();
        AmbiguousDependencies = Ensure.NotNull(ambiguousDependencies, nameof(ambiguousDependencies)).ToArray();
        Cycles = Ensure.NotNull(cycles, nameof(cycles)).ToArray();
        Order = Ensure.NotNull(order, nameof(order));
        Summary = Ensure.NotNull(summary, nameof(summary));
        Truncated = truncated;
        TruncationDetail = truncationDetail;
    }

    public Guid Id { get; }
    public Guid SnapshotId { get; }
    public Guid? ComparisonId { get; }
    public DateTimeOffset CreatedUtc { get; }
    public string GraphSchemaVersion { get; }
    public string SnapshotFingerprint { get; }
    public string GraphFingerprint { get; }
    public IReadOnlyList<DependencyNode> Nodes { get; }
    public IReadOnlyList<DependencyEdge> Edges { get; }
    public IReadOnlyList<MissingDependency> MissingDependencies { get; }
    public IReadOnlyList<DependencyEdge> AmbiguousDependencies { get; }
    public IReadOnlyList<DependencyCycle> Cycles { get; }
    public DependencyOrder Order { get; }
    public DependencySummary Summary { get; }
    public bool Truncated { get; }
    public string? TruncationDetail { get; }
}
