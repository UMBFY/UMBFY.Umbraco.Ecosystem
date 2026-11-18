namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Supplies one or more theme definitions for registration.
/// </summary>
public interface IThemeProvider
{
    IEnumerable<ThemeDefinition> GetThemes();
}
