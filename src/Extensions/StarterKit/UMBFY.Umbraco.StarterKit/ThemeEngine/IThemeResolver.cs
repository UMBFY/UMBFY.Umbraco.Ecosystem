using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves the active theme and its design tokens.
/// </summary>
public interface IThemeResolver
{
    ThemeDefinition ResolveActiveTheme();

    ThemeDefinition ResolveTheme(string themeId);

    DesignTokens ResolveTokens(string? themeId = null);

    string? TryGetTokenValue(string tokenId, string? themeId = null);
}
