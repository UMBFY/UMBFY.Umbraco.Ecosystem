namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Appearance settings referenced by component descriptors.
/// </summary>
public sealed record ComponentAppearanceSettings(
    string SchemaId,
    string PaddingTokenId,
    string BackgroundTokenId,
    string TextTokenId)
{
    public const string DefaultSchemaId = "umbfy.appearance.basic/1";

    public static ComponentAppearanceSettings TextSectionDefaults { get; } = new(
        SchemaId: DefaultSchemaId,
        PaddingTokenId: DesignTokenIds.Space6,
        BackgroundTokenId: DesignTokenIds.ColorSurface,
        TextTokenId: DesignTokenIds.ColorForeground);
}
