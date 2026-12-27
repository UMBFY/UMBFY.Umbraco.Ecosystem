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
    public const string PageBannerStylePicker = "Umbfy.StarterKit.PropertyEditorUi.PageBannerStylePicker";
    public const string BreadcrumbPlacementPicker = "Umbfy.StarterKit.PropertyEditorUi.BreadcrumbPlacementPicker";
    /// <summary>Visual checkbox/chip UI for DropDown.Flexible (Button Size / Shape / Icon Position, etc.).</summary>
    public const string DropdownChipPicker = "Umbfy.StarterKit.PropertyEditorUi.DropdownChipPicker";
    public const string BackgroundEditor = "Umbfy.StarterKit.PropertyEditorUi.BackgroundEditor";
    public const string ResponsiveEditor = "Umbfy.StarterKit.PropertyEditorUi.ResponsiveEditor";
    public const string SectionAppearance = "Umbfy.StarterKit.PropertyEditorUi.SectionAppearance";
    public const string ButtonStylePicker = "Umbfy.StarterKit.PropertyEditorUi.ButtonStylePicker";

    /// <summary>0.104: picks one of the page theme's section styles for a block (ADR-0022 level 3).</summary>
    public const string SectionStylePicker = "Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker";
    public const string ThemeDesigner = "Umbfy.StarterKit.PropertyEditorUi.ThemeDesigner";

    /// <summary>
    /// ADR-0020: the theme's "Based on" field. Lists the package presets and fills the theme's own tabs in from
    /// the one picked, so no preset is applied behind the properties' back.
    /// </summary>
    public const string ThemePresetPicker = "Umbfy.StarterKit.PropertyEditorUi.ThemePresetPicker";

    /// <summary>
    /// ADR-0020: shows the derived <c>design</c> snapshot without letting anyone edit it. The native tabs are
    /// the editing surface; the snapshot is written by the projection on save.
    /// </summary>
    public const string DesignSnapshot = "Umbfy.StarterKit.PropertyEditorUi.DesignSnapshot";
    public const string HeaderDesigner = "Umbfy.StarterKit.PropertyEditorUi.HeaderDesigner";
    public const string MenuDesigner = "Umbfy.StarterKit.PropertyEditorUi.MenuDesigner";
    public const string FooterDesigner = "Umbfy.StarterKit.PropertyEditorUi.FooterDesigner";
    public const string ComponentDesigner = "Umbfy.StarterKit.PropertyEditorUi.ComponentDesigner";

    /// <summary>SK-08.8: read-only sketch of a Header or Footer Layout (config <c>kind</c>: header | footer).</summary>
    public const string LayoutPreview = "Umbfy.StarterKit.PropertyEditorUi.LayoutPreview";

    public const string NewsletterTarget = "Umbfy.StarterKit.PropertyEditorUi.NewsletterTarget";
    public const string TrackingSettings = "Umbfy.StarterKit.PropertyEditorUi.TrackingSettings";

    /// <summary>Visual radio cards for DropDown.Flexible choices (layouts, card types, …).</summary>
    public const string Choice = "Umbfy.StarterKit.PropertyEditorUi.Choice";

    /// <summary>Per-component Style (variant) picker with previews.</summary>
    public const string VariantPicker = "Umbfy.StarterKit.PropertyEditorUi.VariantPicker";

    public const string IconPicker = "Umbfy.StarterKit.PropertyEditorUi.IconPicker";

    /// <summary>0.76: DropDown.Flexible choices drawn as pictures (card type, image position / shape, card size).</summary>
    public const string VisualChoice = "Umbfy.StarterKit.PropertyEditorUi.VisualChoice";

    /// <summary>0.76: grid columns (Umbraco.Integer) drawn as pictures.</summary>
    public const string ColumnsPicker = "Umbfy.StarterKit.PropertyEditorUi.ColumnsPicker";
    public const string AngleDial = "Umbfy.StarterKit.PropertyEditorUi.AngleDial";
    public const string ColourPalette = "Umbfy.StarterKit.PropertyEditorUi.ColourPalette";

    /// <summary>0.105: ready heading + body font pairings that fill the Fonts tab, as palettes fill Colours.</summary>
    public const string FontSet = "Umbfy.StarterKit.PropertyEditorUi.FontSet";
    public const string StyleLibrary = "Umbfy.StarterKit.PropertyEditorUi.StyleLibrary";

    /// <summary>
    /// V1 issue #435: a True/False switch whose empty (never saved) value counts as on. `showIntro` was added
    /// to blocks that had always shown their intro, so Umbraco's own toggle drew it off while the page showed
    /// the intro; a data type preset only covers new content, not an empty stored value.
    /// </summary>
    public const string DefaultOnToggle = "Umbfy.StarterKit.PropertyEditorUi.DefaultOnToggle";

    /// <summary>
    /// V1 issue #434: a field naming one of the theme's own styles, stored as its stable id and shown as the
    /// style actually looks. The options come from the scoped design API, so they cannot be a fixed value list.
    /// </summary>
    public const string StyleIdPicker = "Umbfy.StarterKit.PropertyEditorUi.StyleIdPicker";

    /// <summary>V1 issue #434: the theme's heading and body font fields.</summary>
    public const string FontPicker = "Umbfy.StarterKit.PropertyEditorUi.FontPicker";

    /// <summary>
    /// V1 issue #434: a theme colour field. The core eye-dropper gives no value, no keyword and no account of
    /// the empty (derived) state, so the theme tabs use this instead.
    /// </summary>
    public const string ThemeColor = "Umbfy.StarterKit.PropertyEditorUi.ThemeColor";

    /// <summary>
    /// V1 issue #434: the Design Picker on a field that stores what Umbraco's own drop-down stores. Its
    /// default source is the theme's colour schemes, drawn in their own colours; the data type's
    /// <c>source</c> setting can point it at any of the theme's registries, as it can the one above. The two
    /// differ only in how the value is stored.
    /// </summary>
    public const string SchemePicker = "Umbfy.StarterKit.PropertyEditorUi.SchemePicker";
    public const string SectionSurfacePicker = "Umbfy.StarterKit.PropertyEditorUi.SectionSurfacePicker";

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
        new(SectionStylePicker, "Section Style Picker", GroupLayout, "icon-layout", "sectionStyle", "Choose one of the theme's section styles for this block."),
        new(TrackingSettings, "Tracking Settings", GroupTracking, "icon-chart", "tracking", "Configure interaction tracking metadata."),
        new(PageLayoutPicker, "Page Layout Picker", GroupLayout, "icon-layout", "pageLayout", "Page width preset (default, narrow, wide, full, landing)."),
        new(AnalyticsProviderPicker, "Analytics Provider Picker", GroupTracking, "icon-chart", "analyticsProvider", "Choose the website's analytics provider."),
        new(BreadcrumbStylePicker, "Breadcrumb Style Picker", GroupLayout, "icon-navigation-horizontal", "breadcrumbStyle", "Choose how breadcrumbs look."),
        new(PageBannerStylePicker, "Page Banner Style Picker", GroupLayout, "icon-application-window-alt", "pageBannerStyle", "Choose how the page title band looks."),
        new(BreadcrumbPlacementPicker, "Breadcrumb Placement Picker", GroupLayout, "icon-navigation-horizontal", "breadcrumbPlacement", "Choose where breadcrumbs appear."),
        new(DropdownChipPicker, "Dropdown Chip Picker", GroupAdvanced, "icon-bulleted-list", "dropdown", "Chip buttons for a short list of choices."),
        new(Choice, "Choice Cards", GroupAdvanced, "icon-thumbnails-small", "dropdown", "Visual cards for a list of choices."),
        new(VariantPicker, "Style Picker", GroupLayout, "icon-thumbnails-small", "variant", "Choose a component's Style, with previews."),
        new(IconPicker, "Icon Picker", GroupAdvanced, "icon-favorite", "icon", "Choose an icon from the package icon set."),
        new(ThemeDesigner, "Theme Designer", GroupTheme, "icon-palette", "themeRecipe", "Design a theme: colours, fonts, buttons, text and section styles."),
        new(ThemePresetPicker, "Theme Preset Picker", GroupTheme, "icon-palette", "basedOn", "Start a theme from a ready-made design; it fills in the theme's tabs."),
        new(DesignSnapshot, "Design Snapshot", GroupTheme, "icon-document", "themeRecipe", "Read-only view of the design the theme's tabs compile to."),
        new(HeaderDesigner, "Header Designer", GroupLayout, "icon-navigation-top", "headerDesign", "Header layout, behaviour and look."),
        new(MenuDesigner, "Menu Designer", GroupLayout, "icon-navigation", "menuDesign", "Menu look and mega-menu options."),
        new(FooterDesigner, "Footer Designer", GroupLayout, "icon-navigation-bottom", "footerDesign", "Footer layout and look."),
        new(ComponentDesigner, "Component Designer", GroupAdvanced, "icon-brush", "componentDesign", "Panel style, hover and entrance motion of a block."),
        new(LayoutPreview, "Layout Preview", GroupLayout, "icon-eye", "none", "Read-only sketch of a Header or Footer Layout."),
        new(NewsletterTarget, "Newsletter Target", GroupAdvanced, "icon-message", "newsletterTarget", "Choose the newsletter connection and list."),
        new(VisualChoice, "Visual Choice", GroupLayout, "icon-thumbnails-small", "dropdown", "A short list of choices drawn as pictures."),
        new(ColumnsPicker, "Columns Picker", GroupLayout, "icon-columns", "integer", "Items per row drawn as pictures."),
        new(AngleDial, "Angle Dial", GroupTheme, "icon-navigation", "integer", "A gradient's direction, turned on a dial that draws it."),
        new(StyleLibrary, "Style Library", GroupTheme, "icon-layers", "string", "A theme's base and named styles as cards, each edited in a sidebar with a live preview."),
        new(ColourPalette, "Colour Palette", GroupTheme, "icon-colorpicker", "string", "Ready colour combinations that fill a theme's Colours tab in one pick."),
        new(FontSet, "Font Set", GroupTheme, "icon-font", "string", "Ready heading and body font pairings that fill a theme's Fonts tab in one pick."),
        new(StyleIdPicker, "Design Picker", GroupTheme, "icon-palette", "styleId", "One of this theme's own styles — a button, a band or a font — with a preview of each."),
        new(FontPicker, "Font Picker", GroupTheme, "icon-font", "fontId", "Choose a font: system, Google Fonts or a font of your own, each drawn in itself."),
        new(ThemeColor, "Theme Colour", GroupTheme, "icon-colorpicker", "color", "A theme colour: a swatch, its hex value and the palette's own colours to pick from."),
        new(SectionSurfacePicker, "Section Surface Colours", GroupTheme, "icon-colorpicker", "dropdown", "Select a theme or custom colour and one of its shades."),
        new(SchemePicker, "Design Picker (list value)", GroupTheme, "icon-colorpicker", "dropdown", "The same picker on a drop-down field: by default a colour scheme of this theme, drawn in its own colours."),
        new(DefaultOnToggle, "Default-On Toggle", GroupAdvanced, "icon-checkbox", "defaultOnToggle", "A switch that reads an empty value as on, for a field added to content that already behaved that way."),
    ];
}
