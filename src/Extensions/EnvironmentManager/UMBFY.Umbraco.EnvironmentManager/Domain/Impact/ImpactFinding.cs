using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Impact + risk result for a single ENV-03 difference.</summary>
public sealed class ImpactFinding
{
    public ImpactFinding(
        Guid id,
        string differenceStableKey,
        SnapshotItemKind kind,
        DifferenceState differenceState,
        string displayName,
        ChangeNature changeNature,
        ImpactRiskLevel riskLevel,
        int riskScore,
        ImpactDisposition disposition,
        bool blocksAutomaticPlanning,
        IReadOnlyList<string> directDependents,
        IReadOnlyList<string> transitiveDependents,
        IReadOnlyList<string> missingDependencies,
        IReadOnlyList<string> brokenDependencies,
        IReadOnlyList<DestructiveChange> destructiveChanges,
        IReadOnlyList<RiskFactor> riskFactors,
        IReadOnlyList<string> reasons,
        IReadOnlyList<string> evidence,
        bool truncated = false)
    {
        Id = id;
        DifferenceStableKey = Ensure.NotEmpty(differenceStableKey, nameof(differenceStableKey));
        Kind = kind;
        DifferenceState = differenceState;
        DisplayName = Ensure.NotEmpty(displayName, nameof(displayName));
        ChangeNature = changeNature;
        RiskLevel = riskLevel;
        RiskScore = Math.Clamp(riskScore, 0, 100);
        Disposition = disposition;
        BlocksAutomaticPlanning = blocksAutomaticPlanning;
        DirectDependents = Ensure.NotNull(directDependents, nameof(directDependents)).ToArray();
        TransitiveDependents = Ensure.NotNull(transitiveDependents, nameof(transitiveDependents)).ToArray();
        MissingDependencies = Ensure.NotNull(missingDependencies, nameof(missingDependencies)).ToArray();
        BrokenDependencies = Ensure.NotNull(brokenDependencies, nameof(brokenDependencies)).ToArray();
        DestructiveChanges = Ensure.NotNull(destructiveChanges, nameof(destructiveChanges)).ToArray();
        RiskFactors = Ensure.NotNull(riskFactors, nameof(riskFactors)).ToArray();
        Reasons = Ensure.NotNull(reasons, nameof(reasons)).ToArray();
        Evidence = Ensure.NotNull(evidence, nameof(evidence)).ToArray();
        Truncated = truncated;
    }

    public Guid Id { get; }
    public string DifferenceStableKey { get; }
    public SnapshotItemKind Kind { get; }
    public DifferenceState DifferenceState { get; }
    public string DisplayName { get; }
    public ChangeNature ChangeNature { get; }
    public ImpactRiskLevel RiskLevel { get; }
    public int RiskScore { get; }
    public ImpactDisposition Disposition { get; }
    public bool BlocksAutomaticPlanning { get; }
    public IReadOnlyList<string> DirectDependents { get; }
    public IReadOnlyList<string> TransitiveDependents { get; }
    public IReadOnlyList<string> MissingDependencies { get; }
    public IReadOnlyList<string> BrokenDependencies { get; }
    public IReadOnlyList<DestructiveChange> DestructiveChanges { get; }
    public IReadOnlyList<RiskFactor> RiskFactors { get; }
    public IReadOnlyList<string> Reasons { get; }
    public IReadOnlyList<string> Evidence { get; }
    public bool Truncated { get; }

    public int DirectDependentCount => DirectDependents.Count;
    public int TransitiveDependentCount => TransitiveDependents.Count;
}
