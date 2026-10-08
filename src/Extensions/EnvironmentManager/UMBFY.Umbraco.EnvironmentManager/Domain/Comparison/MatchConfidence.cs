namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>How a Source↔Target item pair was resolved.</summary>
public enum MatchConfidence
{
    None = 0,
    Strong = 1,
    Logical = 2,
    Ambiguous = 3,
}
