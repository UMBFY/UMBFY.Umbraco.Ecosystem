namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>
/// Independent dependency-graph schema version.
/// Not the package, protocol, snapshot, or comparison schema version.
/// </summary>
public static class DependencyGraphSchemaVersion
{
    public const int Current = 1;

    public const string CurrentLabel = "1";

    public static bool IsCompatible(string? schemaVersion) =>
        string.Equals(schemaVersion?.Trim(), CurrentLabel, StringComparison.Ordinal);
}
