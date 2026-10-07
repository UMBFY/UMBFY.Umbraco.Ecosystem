namespace UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;

/// <summary>
/// Independent comparison result schema version.
/// Not the package version, protocol version, or snapshot schema version.
/// </summary>
public static class ComparisonSchemaVersion
{
    public const int Current = 1;

    public const string CurrentLabel = "1";

    public static bool IsCompatible(string? schemaVersion) =>
        string.Equals(schemaVersion?.Trim(), CurrentLabel, StringComparison.Ordinal);
}
