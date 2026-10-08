namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>How a dependency reference was resolved against the evaluated snapshot.</summary>
public enum DependencyResolution
{
    Resolved = 0,
    Missing = 1,
    Ambiguous = 2,
    Unsupported = 3,
    Invalid = 4,
}
