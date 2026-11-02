using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentDependencyService
{
    Task<DependencyAnalysis> AnalyzeSnapshotAsync(
        Guid snapshotId,
        bool persist = true,
        CancellationToken cancellationToken = default);

    Task<DependencyAnalysis> AnalyzeComparisonAsync(
        Guid comparisonId,
        bool persist = true,
        CancellationToken cancellationToken = default);

    Task<DependencyAnalysis?> GetAsync(Guid analysisId, CancellationToken cancellationToken = default);

    Task<DependencyNodePage> GetDependenciesAsync(
        Guid snapshotId,
        string identity,
        bool transitive = false,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        DependencyResolution? resolution = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<DependencyNodePage> GetDependentsAsync(
        Guid snapshotId,
        string identity,
        bool transitive = false,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        DependencyResolution? resolution = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<MissingDependencyPage> GetMissingDependenciesAsync(
        Guid comparisonId,
        SnapshotItemKind? kind = null,
        DependencyType? dependencyType = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}

public sealed record DependencyNodePage(
    DependencyAnalysis Analysis,
    string RootStableKey,
    IReadOnlyList<DependencyEdgeView> Items,
    int TotalFiltered,
    bool Truncated);

public sealed record DependencyEdgeView(
    DependencyEdge Edge,
    DependencyNode? ToNode,
    bool IsDirect);

public sealed record MissingDependencyPage(
    DependencyAnalysis Analysis,
    IReadOnlyList<MissingDependency> Items,
    int TotalFiltered);
