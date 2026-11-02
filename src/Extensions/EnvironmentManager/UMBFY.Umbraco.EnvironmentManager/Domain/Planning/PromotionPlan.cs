using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>
/// Immutable promotion plan artifact. ENV-07 generates and validates; it does not approve or execute.
/// </summary>
public sealed class PromotionPlan
{
    public PromotionPlan(
        Guid id,
        Guid sourceEnvironmentId,
        Guid targetEnvironmentId,
        Guid sourceSnapshotId,
        Guid targetSnapshotId,
        Guid comparisonId,
        Guid? dependencyAnalysisId,
        Guid impactAnalysisId,
        DateTimeOffset createdUtc,
        string? createdBy,
        string schemaVersion,
        string policyVersion,
        PlanStatus status,
        PlanningReadiness planningReadiness,
        PlanSelection selection,
        string sourceSnapshotFingerprint,
        string targetSnapshotFingerprint,
        string comparisonFingerprint,
        string dependencyGraphFingerprint,
        string impactFingerprint,
        string planFingerprint,
        IReadOnlyList<PromotionStep> steps,
        IReadOnlyList<PlanWarning> warnings,
        IReadOnlyList<PlanBlocker> blockers,
        PlanSummary summary,
        string? expectedTargetStateDescriptor = null,
        string? staleReason = null,
        Guid? supersededByPlanId = null,
        string? targetRemoteIdentity = null)
    {
        Id = id;
        SourceEnvironmentId = sourceEnvironmentId;
        TargetEnvironmentId = targetEnvironmentId;
        SourceSnapshotId = sourceSnapshotId;
        TargetSnapshotId = targetSnapshotId;
        ComparisonId = comparisonId;
        DependencyAnalysisId = dependencyAnalysisId;
        ImpactAnalysisId = impactAnalysisId;
        CreatedUtc = createdUtc;
        CreatedBy = string.IsNullOrWhiteSpace(createdBy) ? null : createdBy.Trim();
        SchemaVersion = Ensure.NotEmpty(schemaVersion, nameof(schemaVersion));
        PolicyVersion = Ensure.NotEmpty(policyVersion, nameof(policyVersion));
        Status = status;
        PlanningReadiness = planningReadiness;
        Selection = Ensure.NotNull(selection, nameof(selection));
        SourceSnapshotFingerprint = Ensure.NotEmpty(sourceSnapshotFingerprint, nameof(sourceSnapshotFingerprint));
        TargetSnapshotFingerprint = Ensure.NotEmpty(targetSnapshotFingerprint, nameof(targetSnapshotFingerprint));
        ComparisonFingerprint = Ensure.NotEmpty(comparisonFingerprint, nameof(comparisonFingerprint));
        DependencyGraphFingerprint = Ensure.NotEmpty(dependencyGraphFingerprint, nameof(dependencyGraphFingerprint));
        ImpactFingerprint = Ensure.NotEmpty(impactFingerprint, nameof(impactFingerprint));
        PlanFingerprint = Ensure.NotEmpty(planFingerprint, nameof(planFingerprint));
        Steps = Ensure.NotNull(steps, nameof(steps)).ToArray();
        Warnings = Ensure.NotNull(warnings, nameof(warnings)).ToArray();
        Blockers = Ensure.NotNull(blockers, nameof(blockers)).ToArray();
        Summary = Ensure.NotNull(summary, nameof(summary));
        ExpectedTargetStateDescriptor = string.IsNullOrWhiteSpace(expectedTargetStateDescriptor)
            ? null
            : expectedTargetStateDescriptor.Trim();
        StaleReason = string.IsNullOrWhiteSpace(staleReason) ? null : staleReason.Trim();
        SupersededByPlanId = supersededByPlanId;
        TargetRemoteIdentity = string.IsNullOrWhiteSpace(targetRemoteIdentity) ? null : targetRemoteIdentity.Trim();
    }

    public Guid Id { get; }
    public Guid SourceEnvironmentId { get; }
    public Guid TargetEnvironmentId { get; }
    public Guid SourceSnapshotId { get; }
    public Guid TargetSnapshotId { get; }
    public Guid ComparisonId { get; }
    public Guid? DependencyAnalysisId { get; }
    public Guid ImpactAnalysisId { get; }
    public DateTimeOffset CreatedUtc { get; }
    public string? CreatedBy { get; }
    public string SchemaVersion { get; }
    public string PolicyVersion { get; }
    public PlanStatus Status { get; }
    public PlanningReadiness PlanningReadiness { get; }
    public PlanSelection Selection { get; }
    public string SourceSnapshotFingerprint { get; }
    public string TargetSnapshotFingerprint { get; }
    public string ComparisonFingerprint { get; }
    public string DependencyGraphFingerprint { get; }
    public string ImpactFingerprint { get; }
    public string PlanFingerprint { get; }
    public IReadOnlyList<PromotionStep> Steps { get; }
    public IReadOnlyList<PlanWarning> Warnings { get; }
    public IReadOnlyList<PlanBlocker> Blockers { get; }
    public PlanSummary Summary { get; }
    public string? ExpectedTargetStateDescriptor { get; }
    public string? StaleReason { get; }
    public Guid? SupersededByPlanId { get; }
    public string? TargetRemoteIdentity { get; }

    public PromotionPlan WithStatus(PlanStatus status, string? staleReason = null, Guid? supersededByPlanId = null) =>
        new(
            Id,
            SourceEnvironmentId,
            TargetEnvironmentId,
            SourceSnapshotId,
            TargetSnapshotId,
            ComparisonId,
            DependencyAnalysisId,
            ImpactAnalysisId,
            CreatedUtc,
            CreatedBy,
            SchemaVersion,
            PolicyVersion,
            status,
            PlanningReadiness,
            Selection,
            SourceSnapshotFingerprint,
            TargetSnapshotFingerprint,
            ComparisonFingerprint,
            DependencyGraphFingerprint,
            ImpactFingerprint,
            PlanFingerprint,
            Steps,
            Warnings,
            Blockers,
            Summary,
            ExpectedTargetStateDescriptor,
            staleReason ?? StaleReason,
            supersededByPlanId ?? SupersededByPlanId,
            TargetRemoteIdentity);

    public PromotionPlan WithTargetRemoteIdentity(string? targetRemoteIdentity) =>
        new(
            Id,
            SourceEnvironmentId,
            TargetEnvironmentId,
            SourceSnapshotId,
            TargetSnapshotId,
            ComparisonId,
            DependencyAnalysisId,
            ImpactAnalysisId,
            CreatedUtc,
            CreatedBy,
            SchemaVersion,
            PolicyVersion,
            Status,
            PlanningReadiness,
            Selection,
            SourceSnapshotFingerprint,
            TargetSnapshotFingerprint,
            ComparisonFingerprint,
            DependencyGraphFingerprint,
            ImpactFingerprint,
            PlanFingerprint,
            Steps,
            Warnings,
            Blockers,
            Summary,
            ExpectedTargetStateDescriptor,
            StaleReason,
            SupersededByPlanId,
            targetRemoteIdentity);
}
