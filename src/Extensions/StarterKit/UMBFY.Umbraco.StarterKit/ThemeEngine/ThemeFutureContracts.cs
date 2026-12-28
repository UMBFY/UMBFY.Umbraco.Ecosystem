namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves parent→child theme inheritance into an effective configuration.
/// </summary>
public interface IThemeInheritanceResolver
{
    /// <summary>
    /// Resolves an effective theme definition (tokens merged) by walking parent links.
    /// </summary>
    ThemeDefinition ResolveInherited(string themeId);

    /// <summary>
    /// Resolves full effective theme including provenance and presets.
    /// </summary>
    EffectiveTheme ResolveEffective(string themeId);
}

/// <summary>
/// Website color-scheme policy selection (light / dark / system).
/// </summary>
public interface IThemeVariantSelector
{
    ThemeDefinition SelectVariant(string themeId, string colorScheme);
}
