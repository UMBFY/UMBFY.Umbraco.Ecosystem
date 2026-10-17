namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>
/// Authoritative catalog of SK-03 property editor UIs.
/// </summary>
public static class PropertyEditorCatalog
{
    public const string GroupTheme = "Theme";
    public const string GroupColors = "Colors";
    public const string GroupTypography = "Typography";
    public const string GroupLayout = "Layout";
    public const string GroupSpacing = "Spacing";
    public const string GroupBackground = "Background";
    public const string GroupResponsive = "Responsive";
    public const string GroupButtons = "Buttons";
    public const string GroupTracking = "Tracking";
    public const string GroupAdvanced = "Advanced";

    public const string ThemeSelector = "Umbfy.StarterKit.PropertyEditorUi.ThemeSelector";
    public const string ColorTokenPicker = "Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker";
    public const string TypographyPicker = "Umbfy.StarterKit.PropertyEditorUi.TypographyPicker";
    public const string HeadingEditor = "Umbfy.StarterKit.PropertyEditorUi.HeadingEditor";
    public const string MediaSource = "Umbfy.StarterKit.PropertyEditorUi.MediaSource";
    public const string SpacingPicker = "Umbfy.StarterKit.PropertyEditorUi.SpacingPicker";
    public const string LayoutPicker = "Umbfy.StarterKit.PropertyEditorUi.LayoutPicker";
    public const string PageLayoutPicker = "Umbfy.StarterKit.PropertyEditorUi.PageLayoutPicker";
    public const string AnalyticsProviderPicker = "Umbfy.StarterKit.PropertyEditorUi.AnalyticsProviderPicker";
    public const string BreadcrumbStylePicker = "Umbfy.StarterKit.PropertyEditorUi.BreadcrumbStylePicker";
    public const string BreadcrumbPlacementPicker = "Umbfy.StarterKit.PropertyEditorUi.BreadcrumbPlacementPicker";
    /// <summary>Visual checkbox/chip UI for DropDown.Flexible (Button Size / Shape / Icon Position, etc.).</summary>
    public const string DropdownChipPicker = "Umbfy.StarterKit.PropertyEditorUi.DropdownChipPicker";
    public const string BackgroundEditor = "Umbfy.StarterKit.PropertyEditorUi.BackgroundEditor";
    public const string ResponsiveEditor = "Umbfy.StarterKit.PropertyEditorUi.ResponsiveEditor";
    public const string SectionAppearance = "Umbfy.StarterKit.PropertyEditorUi.SectionAppearance";
    public const string ButtonStylePicker = "Umbfy.StarterKit.PropertyEditorUi.ButtonStylePicker";
    public const string ContentStylePicker = "Umbfy.StarterKit.PropertyEditorUi.ContentStylePicker";
    public const string SectionStylePicker = "Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker";
    public const string ThemeDesigner = "Umbfy.StarterKit.PropertyEditorUi.ThemeDesigner";
    public const string HeaderDesigner = "Umbfy.StarterKit.PropertyEditorUi.HeaderDesigner";
    public const string MenuDesigner = "Umbfy.StarterKit.PropertyEditorUi.MenuDesigner";
    public const string FooterDesigner = "Umbfy.StarterKit.PropertyEditorUi.FooterDesigner";
    public const string ComponentDesigner = "Umbfy.StarterKit.PropertyEditorUi.ComponentDesigner";

    /// <summary>SK-08.8: read-only sketch of a Header or Footer Layout (config <c>kind</c>: header | footer).</summary>
    public const string LayoutPreview = "Umbfy.StarterKit.PropertyEditorUi.LayoutPreview";

    public const string NewsletterTarget = "Umbfy.StarterKit.PropertyEditorUi.NewsletterTarget";
    public const string TrackingSettings = "Umbfy.StarterKit.PropertyEditorUi.TrackingSettings";

    public static IReadOnlyList<PropertyEditorDescriptor> All { get; } =
    [
        new(ThemeSelector, "Theme Selector", GroupTheme, "icon-palette", "themeSelector", "Select a permitted theme for this content item."),
        new(ColorTokenPicker, "Color Token Picker", GroupColors, "icon-colorpicker", "colorToken", "Choose a semantic color token."),
        new(TypographyPicker, "Typography Picker", GroupTypography, "icon-font", "typography", "Choose a typography role and alignment."),
        new(HeadingEditor, "Heading Editor", GroupTypography, "icon-heading-1", "heading", "Compact preview and Heading Settings (tag, typography, eyebrow, line)."),
        new(MediaSource, "Media Source", GroupBackground, "icon-picture", "mediaSource", "Image, video file, YouTube or Vimeo for a hero (or similar)."),
        new(SpacingPicker, "Spacing Picker", GroupSpacing, "icon-indentation", "spacing", "Choose spacing presets or linked sides."),
        new(LayoutPicker, "Layout Picker", GroupLayout, "icon-layout", "layout", "Configure container width and layout presets."),
        new(BackgroundEditor, "Background Editor", GroupBackground, "icon-picture", "background", "Configure section backgrounds and overlays."),
        new(ResponsiveEditor, "Responsive Settings", GroupResponsive, "icon-phone", "responsive", "Override values per breakpoint."),
        new(SectionAppearance, "Section Appearance", GroupAdvanced, "icon-browser-window", "sectionAppearance", "Composite section appearance settings."),
        new(ButtonStylePicker, "Button Style Picker", GroupButtons, "icon-button", "buttonStyle", "Choose button appearance presets."),
        new(ContentStylePicker, "Content Style Picker", GroupTypography, "icon-font", "contentStyle", "Choose a Content Style from the theme registry."),
        new(SectionStylePicker, "Section Style Picker", GroupAdvanced, "icon-browser-window", "sectionStyle", "Choose a Section Style from the theme registry."),
        new(TrackingSettings, "Tracking Settings", GroupTracking, "icon-chart", "tracking", "Configure interaction tracking metadata."),
    ];
}
