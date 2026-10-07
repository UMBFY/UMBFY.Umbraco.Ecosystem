namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>Field-level change relative to Source → Target direction.</summary>
public enum FieldChangeType
{
    Added = 0,
    Removed = 1,
    Changed = 2,
}
