namespace UMBFY.Umbraco.EnvironmentManager.Domain.Impact;

/// <summary>
/// Independent impact-analysis schema version.
/// Not package, protocol, snapshot, comparison, or dependency-graph schema.
/// </summary>
public static class ImpactAnalysisSchemaVersion
{
    public const int Current = 1;
    public const string CurrentLabel = "1";

    public static bool IsCompatible(string? schemaVersion) =>
        string.Equals(schemaVersion?.Trim(), CurrentLabel, StringComparison.Ordinal);
}
