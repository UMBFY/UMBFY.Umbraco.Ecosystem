namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Lifecycle state for a theme configuration revision.
/// </summary>
public enum ThemeRevisionState
{
    Draft = 0,
    Published = 1,
    Archived = 2,
}

/// <summary>
/// Site-scope identifier for multi-site theme activation.
/// Prefer stable keys (e.g. root content key), never ephemeral URLs.
/// </summary>
public sealed record ThemeSiteScope(string ScopeId)
{
    public static ThemeSiteScope Default { get; } = new(ThemeConstants.DefaultSiteScopeId);

    public static ThemeSiteScope FromRootKey(Guid rootContentKey) =>
        new("site:root:" + rootContentKey.ToString("N"));
}
