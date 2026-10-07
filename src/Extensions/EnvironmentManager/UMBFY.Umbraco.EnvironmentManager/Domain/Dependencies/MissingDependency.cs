using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>A required dependency referenced by a Source change but absent from Target.</summary>
public sealed class MissingDependency
{
    public MissingDependency(
        string requiredByStableKey,
        string requiredByDisplayName,
        SnapshotItemKind requiredByKind,
        DifferenceState? comparisonState,
        DependencyType type,
        string missingStableKey,
        string? missingDisplayName,
        string? missingLogicalIdentity,
        string evidencePath,
        DependencyRequirement requirement)
    {
        RequiredByStableKey = Ensure.NotEmpty(requiredByStableKey, nameof(requiredByStableKey));
        RequiredByDisplayName = Ensure.NotEmpty(requiredByDisplayName, nameof(requiredByDisplayName));
        RequiredByKind = requiredByKind;
        ComparisonState = comparisonState;
        Type = type;
        MissingStableKey = Ensure.NotEmpty(missingStableKey, nameof(missingStableKey));
        MissingDisplayName = missingDisplayName;
        MissingLogicalIdentity = missingLogicalIdentity;
        EvidencePath = Ensure.NotEmpty(evidencePath, nameof(evidencePath));
        Requirement = requirement;
    }

    public string RequiredByStableKey { get; }
    public string RequiredByDisplayName { get; }
    public SnapshotItemKind RequiredByKind { get; }
    public DifferenceState? ComparisonState { get; }
    public DependencyType Type { get; }
    public string MissingStableKey { get; }
    public string? MissingDisplayName { get; }
    public string? MissingLogicalIdentity { get; }
    public string EvidencePath { get; }
    public DependencyRequirement Requirement { get; }
}
