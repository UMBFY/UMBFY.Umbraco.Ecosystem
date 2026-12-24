using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

using UMBFY.Umbraco.StarterKit.Components.Rendering;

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
    string ThemeScopeAttribute,
    string CssClasses,
    string? InlineStyle = null,
    string? AnchorId = null,
    int HeadingLevel = 2,
    UmbfyTextStyle? HeadingStyle = null,
    UmbfyTextStyle? LeadStyle = null,
    HeadingValue? Heading = null,
    // 0.104 (#435/#436): the intro's own switch, and the optional closing block under the body.
    bool ShowIntro = true,
    OutroValue? Outro = null);
