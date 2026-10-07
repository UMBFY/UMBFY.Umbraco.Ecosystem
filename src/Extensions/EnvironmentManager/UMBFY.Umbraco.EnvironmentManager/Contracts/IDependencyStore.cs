using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IDependencyStore
{
    Task<DependencyAnalysis> SaveAsync(DependencyAnalysis analysis, CancellationToken cancellationToken = default);

    Task<DependencyAnalysis?> GetByIdAsync(Guid analysisId, CancellationToken cancellationToken = default);

    Task<DependencyAnalysis?> GetBySnapshotFingerprintAsync(
        Guid snapshotId,
        string snapshotFingerprint,
        string graphSchemaVersion,
        Guid? comparisonId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DependencyAnalysisListEntry>> ListAsync(
        Guid? snapshotId = null,
        Guid? comparisonId = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);
}

public sealed record DependencyAnalysisListEntry(
    Guid Id,
    Guid SnapshotId,
    Guid? ComparisonId,
    DateTimeOffset CreatedUtc,
    string GraphSchemaVersion,
    string SnapshotFingerprint,
    string GraphFingerprint,
    int Nodes,
    int Edges,
    int Missing,
    int Ambiguous,
    int Cycles);
