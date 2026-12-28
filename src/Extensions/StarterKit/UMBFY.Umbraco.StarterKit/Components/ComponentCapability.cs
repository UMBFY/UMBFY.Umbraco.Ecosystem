namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Capability flags advertised by a component descriptor.
/// </summary>
[Flags]
public enum ComponentCapability
{
    None = 0,
    SupportsVariants = 1,
    SupportsAppearanceTokens = 2,
    SupportsNesting = 4,
    Previewable = 8,
    SupportsButtonGroup = 16,
    SupportsResponsive = 32,
    SupportsTracking = 64,
}
