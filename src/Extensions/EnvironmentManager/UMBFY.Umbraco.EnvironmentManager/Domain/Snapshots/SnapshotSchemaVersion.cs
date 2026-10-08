namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>
/// Snapshot serialization/schema version. Independent of NuGet, Umbraco, and protocol versions.
/// </summary>
public static class SnapshotSchemaVersion
{
    public const int Current = 1;

    public const string CurrentLabel = "1";

    public static bool IsCompatible(int remoteSchemaVersion) =>
        remoteSchemaVersion == Current;

    public static bool IsCompatible(string? remoteSchemaVersion) =>
        int.TryParse(remoteSchemaVersion, out int value) && IsCompatible(value);
}
