using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Bootstrap;

/// <summary>
/// Fresh-bootstrap preview. Detects whether target is an empty/near-empty managed schema
/// candidate relative to source. Does not mutate Umbraco state.
/// </summary>
public sealed class BootstrapPreview
{
    public BootstrapPreview(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        Guid? sourceSnapshotId,
        Guid? targetSnapshotId,
        IReadOnlyDictionary<SnapshotItemKind, int> sourceItemCountsByKind,
        IReadOnlyDictionary<SnapshotItemKind, int> targetItemCountsByKind,
        int sourceManagedItemCount,
        int targetManagedItemCount,
        bool isBootstrapCandidate,
        BootstrapReadiness readiness,
        IReadOnlyList<string> unsupportedRequiredOperations,
        IReadOnlyList<string> blockingReasons,
        IReadOnlyList<string> warnings)
    {
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        SourceSnapshotId = sourceSnapshotId;
        TargetSnapshotId = targetSnapshotId;
        SourceItemCountsByKind = sourceItemCountsByKind ?? new Dictionary<SnapshotItemKind, int>();
        TargetItemCountsByKind = targetItemCountsByKind ?? new Dictionary<SnapshotItemKind, int>();
        SourceManagedItemCount = sourceManagedItemCount;
        TargetManagedItemCount = targetManagedItemCount;
        IsBootstrapCandidate = isBootstrapCandidate;
        Readiness = readiness;
        UnsupportedRequiredOperations = (unsupportedRequiredOperations ?? Array.Empty<string>()).ToArray();
        BlockingReasons = (blockingReasons ?? Array.Empty<string>()).ToArray();
        Warnings = (warnings ?? Array.Empty<string>()).ToArray();
    }

    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public Guid? SourceSnapshotId { get; }
    public Guid? TargetSnapshotId { get; }
    public IReadOnlyDictionary<SnapshotItemKind, int> SourceItemCountsByKind { get; }
    public IReadOnlyDictionary<SnapshotItemKind, int> TargetItemCountsByKind { get; }
    public int SourceManagedItemCount { get; }
    public int TargetManagedItemCount { get; }
    public bool IsBootstrapCandidate { get; }
    public BootstrapReadiness Readiness { get; }
    public IReadOnlyList<string> UnsupportedRequiredOperations { get; }
    public IReadOnlyList<string> BlockingReasons { get; }
    public IReadOnlyList<string> Warnings { get; }
}
