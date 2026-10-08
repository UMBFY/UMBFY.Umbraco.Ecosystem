namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>Structural nature of a compared change for impact analysis.</summary>
public enum ChangeNature
{
    Additive = 0,
    Modification = 1,
    Destructive = 2,
    Conflict = 3,
    Unknown = 4,
}
