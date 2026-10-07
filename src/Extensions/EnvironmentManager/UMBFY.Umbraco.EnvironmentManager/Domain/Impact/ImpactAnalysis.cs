using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Result of analyzing ENV-03 comparison + ENV-05 dependency graph for impact/risk.
/// </summary>
public sealed class ImpactAnalysis
{
    public ImpactAnalysis(
        Guid id,
        Guid comparisonId,
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        DateTimeOffset createdUtc,
        string schemaVersion,
        string policyVersion,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        string impactFingerprint,
        IReadOnlyList<ImpactFinding> findings,
        ImpactSummary summary,
        bool truncated = false,
        string? truncationDetail = null,
        bool targetHasActiveDrift = false)
    {
        Id = id;
        ComparisonId = comparisonId;
        SourceSnapshotId = sourceSnapshotId;
        TargetSnapshotId = targetSnapshotId;
        CreatedUtc = createdUtc;
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        ComparisonFingerprint = Ensure.NotEmpty(comparisonFingerprint, nameof(comparisonFingerprint));
        DependencyGraphFingerprint = Ensure.NotEmpty(dependencyGraphFingerprint, nameof(dependencyGraphFingerprint));
        ImpactFingerprint = Ensure.NotEmpty(impactFingerprint, nameof(impactFingerprint));
        Findings = Ensure.NotNull(findings, nameof(findings)).ToArray();
        Summary = Ensure.NotNull(summary, nameof(summary));
        Truncated = truncated;
        TruncationDetail = truncationDetail;
        TargetHasActiveDrift = targetHasActiveDrift;
    }

    public Guid Id { get; }
    public Guid ComparisonId { get; }
    public Guid SourceSnapshotId { get; }
    public Guid TargetSnapshotId { get; }
    public DateTimeOffset CreatedUtc { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public string ComparisonFingerprint { get; }
    public string DependencyGraphFingerprint { get; }
    public string ImpactFingerprint { get; }
    public IReadOnlyList<ImpactFinding> Findings { get; }
    public ImpactSummary Summary { get; }
    public bool Truncated { get; }
    public string? TruncationDetail { get; }
    public bool TargetHasActiveDrift { get; }
}
