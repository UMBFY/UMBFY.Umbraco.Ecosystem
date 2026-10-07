using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentComparisonService
{
    Task<EnvironmentComparison> CompareAsync(
        ComparisonRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default);

    Task<EnvironmentComparison?> GetAsync(Guid comparisonId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ComparisonListEntry>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        CancellationToken cancellationToken = default);

    Task<ComparisonDetailPage> GetDifferencesAsync(
        Guid comparisonId,
        DifferenceState? state = null,
        SnapshotItemKind? kind = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}

public sealed record ComparisonRequest(
    Guid SourceEnvironmentId,
    Guid TargetEnvironmentId,
    Guid? SourceSnapshotId = null,
    Guid? TargetSnapshotId = null,
    bool UseLatestSuccessfulSnapshots = true);

public sealed record ComparisonDetailPage(
    EnvironmentComparison Comparison,
    IReadOnlyList<EnvironmentDifference> Differences,
    int TotalFiltered);
