using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IComparisonStore
{
    Task<EnvironmentComparison> SaveAsync(EnvironmentComparison comparison, CancellationToken cancellationToken = default);

    Task<EnvironmentComparison?> GetByIdAsync(Guid comparisonId, CancellationToken cancellationToken = default);

    Task<EnvironmentComparison?> GetLatestForPairAsync(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);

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

    Task<bool> IsSnapshotReferencedAsync(Guid snapshotId, CancellationToken cancellationToken = default);
}

public sealed record ComparisonListEntry(
    Guid Id,
    Guid SourceEnvironmentId,
    Guid TargetEnvironmentId,
    Guid SourceSnapshotId,
    Guid TargetSnapshotId,
    DateTimeOffset CreatedUtc,
    string ComparisonSchemaVersion,
    string ComparisonFingerprint,
    int Total,
    int Added,
    int Modified,
    int Removed,
    int Conflict,
    int Unchanged,
    int Unknown);
