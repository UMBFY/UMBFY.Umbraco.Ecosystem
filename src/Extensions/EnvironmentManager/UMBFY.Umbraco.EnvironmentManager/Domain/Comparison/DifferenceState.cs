namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Outcome of comparing a source item against a target item.</summary>
public enum DifferenceState
{
    Unchanged = 0,
    Added = 1,
    Modified = 2,
    Removed = 3,
    Conflict = 4,
    Unknown = 5,
}
