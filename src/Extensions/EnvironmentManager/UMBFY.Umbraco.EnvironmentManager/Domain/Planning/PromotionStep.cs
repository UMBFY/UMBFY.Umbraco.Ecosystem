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

    /// <summary><see cref="LogicalIdentity"/> without its <c>kind:</c>, as Umbraco knows it.</summary>
    public string? LogicalAlias => LogicalIdentity?[(LogicalIdentity.IndexOf(':') + 1)..];

    /// <summary>
    /// The item this step is about: by key, else by alias. A document type and its template often share an alias, so
    /// only an item of the same kind counts then.
    /// </summary>
    public SnapshotItem? FindIn(IReadOnlyCollection<SnapshotItem> items) =>
        items.FirstOrDefault(i => string.Equals(i.StableKey, DifferenceStableKey, StringComparison.Ordinal))
        ?? items.FirstOrDefault(i =>
            string.Equals(i.StableKey, SourceIdentity, StringComparison.Ordinal)
            || string.Equals(i.StableKey, TargetIdentity, StringComparison.Ordinal))
        ?? (string.IsNullOrWhiteSpace(LogicalAlias)
            ? null
            : items.FirstOrDefault(i =>
                i.Kind == Kind && string.Equals(i.LogicalAlias, LogicalAlias, StringComparison.OrdinalIgnoreCase)));
}
