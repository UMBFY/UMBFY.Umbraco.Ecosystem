namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Per-session resource activity (COL-04). Distinct from user Online/Away/Offline.
/// </summary>
public enum ResourceActivity
{
    Viewing,
    Editing,
    UnsavedChanges,
}
