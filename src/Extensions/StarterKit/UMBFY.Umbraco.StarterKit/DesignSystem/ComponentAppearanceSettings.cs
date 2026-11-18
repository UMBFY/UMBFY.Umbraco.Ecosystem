namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Appearance settings referenced by component descriptors.
/// SK-00 Padding/Background/Text token ids are preserved; SK-01 adds layout/spacing presets
/// and responsive overrides without requiring content data.
/// </summary>
public sealed record ComponentAppearanceSettings(
    string SchemaId,
    string PaddingTokenId,
    string BackgroundTokenId,
    string TextTokenId,
    string? LayoutPreset = null,
    string? BackgroundPreset = null,
    string? TextColorPreset = null,
    ContainerWidthPreset? ContainerWidth = null,
    SpacingPreset? SpacingPreset = null,
    string? Alignment = null,
    BorderRadiusPreset? BorderRadius = null,
    ShadowPreset? Shadow = null,
    IReadOnlyDictionary<string, ComponentAppearanceOverride>? ResponsiveOverrides = null)
{
    public const string DefaultSchemaId = "umbfy.appearance.basic/1";
    public const string ExtendedSchemaId = "umbfy.appearance.component/1";

    public static ComponentAppearanceSettings TextSectionDefaults { get; } = new(
        SchemaId: DefaultSchemaId,
        PaddingTokenId: DesignTokenIds.Space6,
        BackgroundTokenId: DesignTokenIds.ColorSurface,
        TextTokenId: DesignTokenIds.ColorForeground,
        LayoutPreset: "stack",
        BackgroundPreset: "surface",
        TextColorPreset: "primary",
        ContainerWidth: ContainerWidthPreset.Standard,
        SpacingPreset: DesignSystem.SpacingPreset.Comfortable,
        Alignment: "start",
        BorderRadius: BorderRadiusPreset.None,
        Shadow: ShadowPreset.None,
        ResponsiveOverrides: null);
}

/// <summary>
/// Partial appearance override applied at a named breakpoint (mobile-first).
/// Unspecified fields inherit from the parent appearance.
/// </summary>
public sealed record ComponentAppearanceOverride(
    string? PaddingTokenId = null,
    string? BackgroundTokenId = null,
    string? TextTokenId = null,
    ContainerWidthPreset? ContainerWidth = null,
    SpacingPreset? SpacingPreset = null,
    string? Alignment = null,
    BorderRadiusPreset? BorderRadius = null,
    ShadowPreset? Shadow = null);
