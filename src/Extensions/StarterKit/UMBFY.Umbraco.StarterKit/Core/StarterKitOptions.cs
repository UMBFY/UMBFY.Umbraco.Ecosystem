namespace UMBFY.Umbraco.StarterKit.Core;

/// <summary>
/// Host configuration for UMBFY Starter Kit.
/// </summary>
public sealed class StarterKitOptions
{
    public const string SectionName = "UMBFY:StarterKit";

    /// <summary>
    /// Theme id resolved when no request-scoped override is active.
    /// </summary>
    public string ActiveThemeId { get; set; } = StarterKitConstants.DefaultThemeId;

    /// <summary>
    /// When true, composer registers the neutral demonstration theme and text-section component.
    /// </summary>
    public bool RegisterBuiltInDefaults { get; set; } = true;
}
