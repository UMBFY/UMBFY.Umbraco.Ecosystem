namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>
/// Privacy-safe Collaboration defaults (COL-09). Cannot bypass Umbraco permissions.
/// </summary>
public sealed class CollaborationPrivacyOptions
{
    public const string SectionName = CollaborationConstants.OptionsSectionName + ":Privacy";

    /// <summary>
    /// When true, authorized resource display names may be shown. Never reveals inaccessible resources.
    /// </summary>
    public bool ShowResourceNames { get; set; } = true;

    /// <summary>
    /// When true, Viewing/Editing/UnsavedChanges awareness is emitted. Presence Online/Away remains.
    /// </summary>
    public bool ShowEditingState { get; set; } = true;
}
