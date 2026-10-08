using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Theme configuration document binding tokens to a theme id.
/// </summary>
public sealed record ThemeConfiguration(
    string SchemaVersion,
    string ThemeId,
    DesignTokens Tokens,
    string PreferredColorScheme)
{
    public const string ColorSchemeLight = "light";
    public const string ColorSchemeDark = "dark";
    public const string ColorSchemeSystem = "system";

    public static ThemeConfiguration CreateNeutral() =>
        new(
            SchemaVersion: StarterKitSchemaVersions.ThemeConfiguration,
            ThemeId: StarterKitConstants.DefaultThemeId,
            Tokens: DesignTokens.CreateNeutralDefaults(),
            PreferredColorScheme: ColorSchemeLight);
}
