namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Deterministic theme registration and lookup.
/// </summary>
public interface IThemeRegistry
{
    void Register(ThemeDefinition theme);

    bool TryGet(string themeId, out ThemeDefinition? theme);

    ThemeDefinition GetRequired(string themeId);

    IReadOnlyCollection<ThemeDefinition> GetAll();
}
