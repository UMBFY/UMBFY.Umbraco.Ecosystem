using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Directed dependency edge: <see cref="FromStableKey"/> depends on <see cref="ToStableKey"/>.
/// </summary>
public sealed class DependencyEdge
{
    public DependencyEdge(
        string fromStableKey,
        string toStableKey,
        DependencyType type,
        DependencyRequirement requirement,
        DependencyResolution resolution,
        MatchConfidence confidence,
        string evidencePath,
        string? toDisplayName = null,
        string? detail = null)
    {
        FromStableKey = Ensure.NotEmpty(fromStableKey, nameof(fromStableKey));
        ToStableKey = Ensure.NotEmpty(toStableKey, nameof(toStableKey));
        Type = type;
        Requirement = requirement;
        Resolution = resolution;
        Confidence = confidence;
        EvidencePath = Ensure.NotEmpty(evidencePath, nameof(evidencePath));
        ToDisplayName = toDisplayName;
        Detail = detail;
    }

    public string FromStableKey { get; }
    public string ToStableKey { get; }
    public DependencyType Type { get; }
    public DependencyRequirement Requirement { get; }
    public DependencyResolution Resolution { get; }
    public MatchConfidence Confidence { get; }
    public string EvidencePath { get; }
    public string? ToDisplayName { get; }
    public string? Detail { get; }
}
