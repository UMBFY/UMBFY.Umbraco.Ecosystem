namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Per-session stale-edit awareness. Minimal COL-06 states only.
/// </summary>
public enum ConflictState
{
    /// <summary>Baseline matches latest known persisted revision (or no baseline yet).</summary>
    None = 0,

    /// <summary>Remote revision differs; local session has no unsaved changes.</summary>
    RemoteChangeAvailable = 1,

    /// <summary>Remote revision differs; local session has unsaved/editing based on old baseline.</summary>
    ConflictRisk = 2,
}
