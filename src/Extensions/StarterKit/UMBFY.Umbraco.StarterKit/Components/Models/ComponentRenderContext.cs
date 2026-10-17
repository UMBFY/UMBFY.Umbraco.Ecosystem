using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Components.Models;

/// <summary>
/// Strongly typed rendering context for a resolved component instance.
/// </summary>
public sealed record ComponentRenderContext(
    IComponentDescriptor Component,
    ComponentVariant Variant,
    string ViewPath,
    object Content,
    object Settings,
    EffectiveTheme Theme,
    ResolvedAppearance Appearance,
    ThemeStylesheetReference? Stylesheet,
    IReadOnlyList<string> AssetDependencies,
    IReadOnlyList<string> Diagnostics,
    bool IsSuccess,
    string? ErrorCode = null,
    string? ErrorMessage = null)
{
    public static ComponentRenderContext Failure(
        string errorCode,
        string publicMessage,
        IComponentDescriptor? component = null) =>
        new(
            Component: component ?? TextSectionComponent.Instance,
            Variant: new ComponentVariant("default", "Default", string.Empty),
            ViewPath: string.Empty,
            Content: new object(),
            Settings: new object(),
            Theme: null!,
            Appearance: null!,
            Stylesheet: null,
            AssetDependencies: Array.Empty<string>(),
            Diagnostics: [errorCode],
            IsSuccess: false,
            ErrorCode: errorCode,
            ErrorMessage: publicMessage);
}

/// <summary>
/// Text Section-specific render model for Razor views.
/// </summary>
public sealed record TextSectionRenderModel(
    TextSectionContent Content,
    TextSectionSettings Settings,
    ComponentVariant Variant,
    EffectiveTheme Theme,
    ResolvedAppearance Appearance,
    ThemeStylesheetReference? Stylesheet,
    string ThemeScopeAttribute,
    string CssClasses,
    string? InlineStyle = null,
    string? AnchorId = null,
    int HeadingLevel = 2,
    UmbfyTextStyle? HeadingStyle = null,
    UmbfyTextStyle? LeadStyle = null,
    HeadingValue? Heading = null);
