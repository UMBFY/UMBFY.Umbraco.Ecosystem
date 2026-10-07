using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

public sealed class PromotionStep
{
    public PromotionStep(
        Guid id,
        int sequence,
        PlanOperation operation,
        SnapshotItemKind kind,
        string differenceStableKey,
        string displayName,
        string? sourceIdentity,
        string? targetIdentity,
        string? logicalIdentity,
        SelectionReason selectionReason,
        IReadOnlyList<string> dependencyStepStableKeys,
        ImpactRiskLevel riskLevel,
        int riskScore,
        bool destructive,
        Guid? impactFindingId,
        IReadOnlyList<StepCondition> preconditions,
        IReadOnlyList<StepCondition> postconditions,
        IReadOnlyList<string> evidence,
        string fingerprint,
        string? requiredCapability = null,
        string? inclusionReason = null)
    {
        Id = id;
        Sequence = sequence;
        Operation = operation;
        Kind = kind;
        DifferenceStableKey = Ensure.NotEmpty(differenceStableKey, nameof(differenceStableKey));
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        SourceIdentity = string.IsNullOrWhiteSpace(sourceIdentity) ? null : sourceIdentity.Trim();
        TargetIdentity = string.IsNullOrWhiteSpace(targetIdentity) ? null : targetIdentity.Trim();
        LogicalIdentity = string.IsNullOrWhiteSpace(logicalIdentity) ? null : logicalIdentity.Trim();
        SelectionReason = selectionReason;
        DependencyStepStableKeys = Ensure.NotNull(dependencyStepStableKeys, nameof(dependencyStepStableKeys)).ToArray();
        RiskLevel = riskLevel;
        RiskScore = Math.Clamp(riskScore, 0, 100);
        Destructive = destructive;
        ImpactFindingId = impactFindingId;
        Preconditions = Ensure.NotNull(preconditions, nameof(preconditions)).ToArray();
        Postconditions = Ensure.NotNull(postconditions, nameof(postconditions)).ToArray();
        Evidence = Ensure.NotNull(evidence, nameof(evidence)).ToArray();
        Fingerprint = Ensure.NotEmpty(fingerprint, nameof(fingerprint));
        RequiredCapability = string.IsNullOrWhiteSpace(requiredCapability) ? null : requiredCapability.Trim();
        InclusionReason = string.IsNullOrWhiteSpace(inclusionReason) ? null : inclusionReason.Trim();
    }

    public Guid Id { get; }
    public int Sequence { get; }
    public PlanOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string DifferenceStableKey { get; }
    public string DisplayName { get; }
    public string? SourceIdentity { get; }
    public string? TargetIdentity { get; }
    public string? LogicalIdentity { get; }
    public SelectionReason SelectionReason { get; }
    public IReadOnlyList<string> DependencyStepStableKeys { get; }
    public ImpactRiskLevel RiskLevel { get; }
    public int RiskScore { get; }
    public bool Destructive { get; }
    public Guid? ImpactFindingId { get; }
    public IReadOnlyList<StepCondition> Preconditions { get; }
    public IReadOnlyList<StepCondition> Postconditions { get; }
    public IReadOnlyList<string> Evidence { get; }
    public string Fingerprint { get; }
    public string? RequiredCapability { get; }
    public string? InclusionReason { get; }
}
