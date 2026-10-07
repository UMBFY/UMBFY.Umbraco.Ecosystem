using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Orchestrates snapshot resolution + pure comparison engine + persistence.
/// Controllers must not contain comparison algorithms.
/// </summary>
public sealed class EnvironmentComparisonService : IEnvironmentComparisonService
{
    private readonly IEnvironmentRegistry _registry;
    private readonly ISnapshotStore _snapshots;
    private readonly IComparisonStore _comparisons;
    private readonly SnapshotComparisonEngine _engine;

    public EnvironmentComparisonService(
        IEnvironmentRegistry registry,
        ISnapshotStore snapshots,
        IComparisonStore comparisons,
        SnapshotComparisonEngine engine)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _comparisons = Ensure.NotNull(comparisons, nameof(comparisons));
        _engine = Ensure.NotNull(engine, nameof(engine));
    }

    public async Task<EnvironmentComparison> CompareAsync(
        ComparisonRequest request,
        string? actor = null,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(request, nameof(request));
        _ = actor;

        if (request.SourceEnvironmentId == request.TargetEnvironmentId)
        {
            throw new InvalidOperationException(
                "Source and Target environments must differ for normal environment comparison.");
        }

        ManagedEnvironment? sourceEnv = await _registry.GetByIdAsync(request.SourceEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        ManagedEnvironment? targetEnv = await _registry.GetByIdAsync(request.TargetEnvironmentId, cancellationToken)
            .ConfigureAwait(false);
        if (sourceEnv is null || targetEnv is null)
        {
            throw new InvalidOperationException("Source or Target environment was not found.");
        }

        EnvironmentSnapshot source = await ResolveSnapshotAsync(
                request.SourceEnvironmentId,
                request.SourceSnapshotId,
                request.UseLatestSuccessfulSnapshots,
                "Source",
                cancellationToken)
            .ConfigureAwait(false);
        EnvironmentSnapshot target = await ResolveSnapshotAsync(
                request.TargetEnvironmentId,
                request.TargetSnapshotId,
                request.UseLatestSuccessfulSnapshots,
                "Target",
                cancellationToken)
            .ConfigureAwait(false);

        EnvironmentComparison comparison = _engine.Compare(source, target);
        return await _comparisons.SaveAsync(comparison, cancellationToken).ConfigureAwait(false);
    }

    public Task<EnvironmentComparison?> GetAsync(Guid comparisonId, CancellationToken cancellationToken = default) =>
        _comparisons.GetByIdAsync(comparisonId, cancellationToken);

    public Task<IReadOnlyList<ComparisonListEntry>> ListAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default) =>
        _comparisons.ListAsync(sourceEnvironmentId, targetEnvironmentId, skip, take, cancellationToken);

    public Task<int> CountAsync(
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        CancellationToken cancellationToken = default) =>
        _comparisons.CountAsync(sourceEnvironmentId, targetEnvironmentId, cancellationToken);

    public async Task<ComparisonDetailPage> GetDifferencesAsync(
        Guid comparisonId,
        DifferenceState? state = null,
        SnapshotItemKind? kind = null,
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        EnvironmentComparison comparison = await _comparisons.GetByIdAsync(comparisonId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Comparison '{comparisonId}' was not found.");

        skip = Math.Max(0, skip);
        take = Math.Clamp(take, 1, 200);
        string? needle = string.IsNullOrWhiteSpace(search) ? null : search.Trim();

        IEnumerable<EnvironmentDifference> query = comparison.Differences;
        if (state is not null)
        {
            query = query.Where(d => d.State == state);
        }

        if (kind is not null)
        {
            query = query.Where(d => d.Kind == kind);
        }

        if (needle is not null)
        {
            query = query.Where(d =>
                d.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || d.StableKey.Contains(needle, StringComparison.OrdinalIgnoreCase)
                || (d.LogicalIdentity?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (d.SourceIdentity?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false)
                || (d.TargetIdentity?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false));
        }

        EnvironmentDifference[] filtered = query.ToArray();
        IReadOnlyList<EnvironmentDifference> page = filtered.Skip(skip).Take(take).ToArray();
        return new ComparisonDetailPage(comparison, page, filtered.Length);
    }

    private async Task<EnvironmentSnapshot> ResolveSnapshotAsync(
        Guid environmentId,
        Guid? snapshotId,
        bool useLatest,
        string label,
        CancellationToken cancellationToken)
    {
        if (snapshotId is not null && snapshotId != Guid.Empty)
        {
            return await _snapshots.GetByIdAsync(environmentId, snapshotId.Value, cancellationToken).ConfigureAwait(false)
                ?? throw new InvalidOperationException($"{label} snapshot '{snapshotId}' was not found.");
        }

        if (!useLatest)
        {
            throw new InvalidOperationException($"{label} snapshot id is required when useLatestSuccessfulSnapshots is false.");
        }

        return await _snapshots.GetLatestSuccessfulAsync(environmentId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"{label} environment has no successful snapshot.");
    }
}
