using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Persisted/read-only comparison of two EnvironmentSnapshots (Source → Target).
/// Comparison ID and CreatedUtc never affect <see cref="ComparisonFingerprint"/>.
/// </summary>
public sealed class EnvironmentComparison
{
    public EnvironmentComparison(
        Guid id,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        DateTimeOffset createdUtc,
        string comparisonSchemaVersion,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        DateTimeOffset sourceSnapshotCapturedUtc,
        DateTimeOffset targetSnapshotCapturedUtc,
        IEnumerable<EnvironmentDifference> differences,
        string? comparisonFingerprint = null,
        ComparisonSummary? summary = null)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Comparison identity must be a non-empty GUID.", nameof(id));
        }

        if (sourceEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Source environment identity must be a non-empty GUID.", nameof(sourceEnvironmentId));
        }

        if (targetEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Target environment identity must be a non-empty GUID.", nameof(targetEnvironmentId));
        }

        if (sourceSnapshotId == Guid.Empty)
        {
            throw new ArgumentException("Source snapshot identity must be a non-empty GUID.", nameof(sourceSnapshotId));
        }

        if (targetSnapshotId == Guid.Empty)
        {
            throw new ArgumentException("Target snapshot identity must be a non-empty GUID.", nameof(targetSnapshotId));
        }

        Id = id;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        SourceSnapshotId = sourceSnapshotId;
        TargetSnapshotId = targetSnapshotId;
        CreatedUtc = createdUtc;
        ComparisonSchemaVersion = Ensure.NotEmpty(comparisonSchemaVersion, nameof(comparisonSchemaVersion));
        SourceSnapshotFingerprint = Ensure.NotEmpty(sourceSnapshotFingerprint, nameof(sourceSnapshotFingerprint));
        TargetSnapshotFingerprint = Ensure.NotEmpty(targetSnapshotFingerprint, nameof(targetSnapshotFingerprint));
        SourceSnapshotCapturedUtc = sourceSnapshotCapturedUtc;
        TargetSnapshotCapturedUtc = targetSnapshotCapturedUtc;
        Differences = OrderDifferences(differences ?? throw new ArgumentNullException(nameof(differences)));
        Summary = summary ?? ComparisonSummary.FromDifferences(Differences);
        ComparisonFingerprint = string.IsNullOrWhiteSpace(comparisonFingerprint)
            ? ComparisonFingerprintCalculator.Compute(
                ComparisonSchemaVersion,
                SourceSnapshotFingerprint,
                TargetSnapshotFingerprint,
                Differences)
            : comparisonFingerprint.Trim();
    }

    public Guid Id { get; }

    public Guid SourceEnvironmentId { get; }

    public Guid TargetEnvironmentId { get; }

    public Guid SourceSnapshotId { get; }

    public Guid TargetSnapshotId { get; }

    public DateTimeOffset CreatedUtc { get; }

    public string ComparisonSchemaVersion { get; }

    public string SourceSnapshotFingerprint { get; }

    public string TargetSnapshotFingerprint { get; }

    public DateTimeOffset SourceSnapshotCapturedUtc { get; }

    public DateTimeOffset TargetSnapshotCapturedUtc { get; }

    public ComparisonSummary Summary { get; }

    public IReadOnlyList<EnvironmentDifference> Differences { get; }

    public string ComparisonFingerprint { get; }

    public static IReadOnlyList<EnvironmentDifference> OrderDifferences(IEnumerable<EnvironmentDifference> differences) =>
        differences
            .OrderBy(d => d.Kind)
            .ThenBy(d => d.State)
            .ThenBy(d => d.StableKey, StringComparer.Ordinal)
            .ToArray();
}

/// <summary>ENV-00 foundation alias kept for existing domain tests.</summary>
public sealed class EnvironmentComparisonResult
{
    public EnvironmentComparisonResult(
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        DateTimeOffset comparedUtc,
        IEnumerable<EnvironmentDifference> differences)
    {
        if (sourceEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Source environment identity must be a non-empty GUID.", nameof(sourceEnvironmentId));
        }

        if (targetEnvironmentId == Guid.Empty)
        {
            throw new ArgumentException("Target environment identity must be a non-empty GUID.", nameof(targetEnvironmentId));
        }

        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        ComparedUtc = comparedUtc;
        Differences = EnvironmentComparison.OrderDifferences(differences ?? throw new ArgumentNullException(nameof(differences)));
    }

    public Guid SourceEnvironmentId { get; }

    public Guid TargetEnvironmentId { get; }

    public DateTimeOffset ComparedUtc { get; }

    public IReadOnlyList<EnvironmentDifference> Differences { get; }
}
