using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Theme configuration document binding tokens to a theme id.
/// SK-00 fields preserved; SK-02 adds optional presets and sparse overrides.
/// </summary>
public sealed record ThemeConfiguration(
    string SchemaVersion,
    string ThemeId,
    DesignTokens Tokens,
    string PreferredColorScheme,
    IReadOnlyList<string>? AvailableColorSchemes = null,
    IReadOnlyDictionary<string, ComponentAppearanceSettings>? ComponentPresets = null,
    IReadOnlyDictionary<string, ButtonStylePreset>? ButtonPresets = null,
    IReadOnlyDictionary<string, string>? SparseTokenOverrides = null)
{
    public const string ColorSchemeLight = "light";
    public const string ColorSchemeDark = "dark";
    public const string ColorSchemeSystem = "system";

    public static ThemeConfiguration CreateNeutral() =>
        new(
            SchemaVersion: StarterKitSchemaVersions.ThemeConfiguration,
            ThemeId: StarterKitConstants.DefaultThemeId,
            Tokens: DesignTokens.CreateNeutralDefaults(),
            PreferredColorScheme: ColorSchemeLight,
            AvailableColorSchemes:
            [
                ColorSchemeLight,
                ColorSchemeDark,
                ColorSchemeSystem,
            ],
            ComponentPresets: CreateNeutralComponentPresets(),
            ButtonPresets: ButtonStylePreset.NeutralDefaults.ToDictionary(p => p.Id, StringComparer.Ordinal),
            SparseTokenOverrides: null);

    public IReadOnlyList<string> ResolvedAvailableColorSchemes =>
        AvailableColorSchemes is { Count: > 0 }
            ? AvailableColorSchemes
            : [ColorSchemeLight, ColorSchemeDark, ColorSchemeSystem];

    public IReadOnlyDictionary<string, ComponentAppearanceSettings> ResolvedComponentPresets =>
        ComponentPresets ?? CreateNeutralComponentPresets();

    public IReadOnlyDictionary<string, ButtonStylePreset> ResolvedButtonPresets =>
        ButtonPresets ?? ButtonStylePreset.NeutralDefaults.ToDictionary(p => p.Id, StringComparer.Ordinal);

    public static IReadOnlyDictionary<string, ComponentAppearanceSettings> CreateNeutralComponentPresets() =>
        new Dictionary<string, ComponentAppearanceSettings>(StringComparer.Ordinal)
        {
            ["umbfy.preset.section.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "section",
            },
            ["umbfy.preset.hero.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "hero",
                // Match umbfy-site.css (.umbfy-component--hero → space-20), not the compact text-section default.
                PaddingTokenId = DesignTokenIds.Space20,
                SpacingPreset = SpacingPreset.Spacious,
                BackgroundTokenId = DesignTokenIds.ColorSurfaceSecondary,
            },
            ["umbfy.preset.card.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "card",
                BorderRadius = BorderRadiusPreset.Medium,
                Shadow = ShadowPreset.Small,
                SpacingPreset = SpacingPreset.Compact,
            },
            ["umbfy.preset.content.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "content",
            },
            ["umbfy.preset.cta.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "cta",
                BackgroundTokenId = DesignTokenIds.ColorPrimary,
                TextTokenId = DesignTokenIds.ColorButtonPrimaryFg,
                SpacingPreset = SpacingPreset.Comfortable,
                Alignment = "center",
            },
            ["umbfy.preset.button.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "button",
                SpacingPreset = SpacingPreset.Compact,
                BorderRadius = BorderRadiusPreset.Medium,
            },
            ["umbfy.preset.navigation.default"] = ComponentAppearanceSettings.TextSectionDefaults with
            {
                SchemaId = ComponentAppearanceSettings.ExtendedSchemaId,
                LayoutPreset = "navigation",
                SpacingPreset = SpacingPreset.Compact,
                BackgroundTokenId = DesignTokenIds.ColorSurfacePrimary,
            },
        };
}
