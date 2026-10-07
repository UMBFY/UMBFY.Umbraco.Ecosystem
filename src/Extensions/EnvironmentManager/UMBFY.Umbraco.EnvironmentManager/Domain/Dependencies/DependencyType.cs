namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Explicit dependency relationship kinds proven from snapshot data.</summary>
public enum DependencyType
{
    Composition = 0,
    DataType = 1,
    Template = 2,
    Parent = 3,
    Language = 4,
    ConfigurationReference = 5,
}
