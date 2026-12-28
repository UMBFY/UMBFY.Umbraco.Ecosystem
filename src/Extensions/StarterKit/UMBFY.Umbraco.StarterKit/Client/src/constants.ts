export const STARTER_KIT_PACKAGE_ID = "UMBFY.Umbraco.StarterKit";
export const STARTER_KIT_ALIAS_PREFIX = "Umbfy.StarterKit";
export const STARTER_KIT_ASSETS_PATH = "/App_Plugins/UMBFY.StarterKit/";

/** Management API base path (appended to OpenAPI base). */
export const STARTER_KIT_API_BASE_PATH =
  "/umbraco/management/api/v1/umbfy/starter-kit";

/** Property editor UI aliases (mirror PropertyEditorCatalog). */
export const PE_THEME_SELECTOR = "Umbfy.StarterKit.PropertyEditorUi.ThemeSelector";
export const PE_COLOR_TOKEN_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker";
export const PE_TYPOGRAPHY_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.TypographyPicker";
export const PE_HEADING_EDITOR =
  "Umbfy.StarterKit.PropertyEditorUi.HeadingEditor";
export const PE_MEDIA_SOURCE =
  "Umbfy.StarterKit.PropertyEditorUi.MediaSource";
export const PE_PAGE_LAYOUT_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.PageLayoutPicker";
export const PE_ANALYTICS_PROVIDER_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.AnalyticsProviderPicker";
export const PE_BREADCRUMB_STYLE_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.BreadcrumbStylePicker";
export const PE_PAGE_BANNER_STYLE_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.PageBannerStylePicker";
export const PE_BREADCRUMB_PLACEMENT_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.BreadcrumbPlacementPicker";
export const PE_SPACING_PICKER = "Umbfy.StarterKit.PropertyEditorUi.SpacingPicker";
export const PE_LAYOUT_PICKER = "Umbfy.StarterKit.PropertyEditorUi.LayoutPicker";
export const PE_BACKGROUND_EDITOR =
  "Umbfy.StarterKit.PropertyEditorUi.BackgroundEditor";
export const PE_RESPONSIVE_EDITOR =
  "Umbfy.StarterKit.PropertyEditorUi.ResponsiveEditor";
export const PE_SECTION_APPEARANCE =
  "Umbfy.StarterKit.PropertyEditorUi.SectionAppearance";
export const PE_BUTTON_STYLE_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.ButtonStylePicker";
export const PE_SECTION_STYLE_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.SectionStylePicker";
export const PE_TRACKING_SETTINGS =
  "Umbfy.StarterKit.PropertyEditorUi.TrackingSettings";

export const ALL_PROPERTY_EDITOR_ALIASES = [
  PE_THEME_SELECTOR,
  PE_COLOR_TOKEN_PICKER,
  PE_TYPOGRAPHY_PICKER,
  PE_HEADING_EDITOR,
  PE_MEDIA_SOURCE,
  PE_SPACING_PICKER,
  PE_LAYOUT_PICKER,
  PE_BACKGROUND_EDITOR,
  PE_RESPONSIVE_EDITOR,
  PE_SECTION_APPEARANCE,
  PE_BUTTON_STYLE_PICKER,
  PE_SECTION_STYLE_PICKER,
  PE_TRACKING_SETTINGS,
] as const;

/** Site Builder editors (non-JSON schemas, so they are listed separately). */
export const PE_VARIANT_PICKER = "Umbfy.StarterKit.PropertyEditorUi.VariantPicker";
export const PE_ICON_PICKER = "Umbfy.StarterKit.PropertyEditorUi.IconPicker";
export const PE_CHOICE = "Umbfy.StarterKit.PropertyEditorUi.Choice";
export const PE_DROPDOWN_CHIP_PICKER =
  "Umbfy.StarterKit.PropertyEditorUi.DropdownChipPicker";
export const PE_THEME_DESIGNER = "Umbfy.StarterKit.PropertyEditorUi.ThemeDesigner";
/** ADR-0020: the theme's "Based on" field, which fills the other tabs in from a preset. */
export const PE_THEME_PRESET_PICKER = "Umbfy.StarterKit.PropertyEditorUi.ThemePresetPicker";
/** ADR-0020: read-only view of the design the theme's tabs compile to. */
export const PE_DESIGN_SNAPSHOT = "Umbfy.StarterKit.PropertyEditorUi.DesignSnapshot";
export const PE_NEWSLETTER_TARGET = "Umbfy.StarterKit.PropertyEditorUi.NewsletterTarget";
export const PE_HEADER_DESIGNER = "Umbfy.StarterKit.PropertyEditorUi.HeaderDesigner";
export const PE_MENU_DESIGNER = "Umbfy.StarterKit.PropertyEditorUi.MenuDesigner";
export const PE_FOOTER_DESIGNER = "Umbfy.StarterKit.PropertyEditorUi.FooterDesigner";
export const PE_COMPONENT_DESIGNER = "Umbfy.StarterKit.PropertyEditorUi.ComponentDesigner";
export const PE_LAYOUT_PREVIEW = "Umbfy.StarterKit.PropertyEditorUi.LayoutPreview";
/** 0.76: drop-down choices as pictures (card type, image position, image shape, card size). */
export const PE_VISUAL_CHOICE = "Umbfy.StarterKit.PropertyEditorUi.VisualChoice";
/** 0.76: grid columns (a number) as pictures. */
export const PE_COLUMNS_PICKER = "Umbfy.StarterKit.PropertyEditorUi.ColumnsPicker";
export const PE_ANGLE_DIAL = "Umbfy.StarterKit.PropertyEditorUi.AngleDial";
export const PE_COLOUR_PALETTE = "Umbfy.StarterKit.PropertyEditorUi.ColourPalette";
export const PE_FONT_SET = "Umbfy.StarterKit.PropertyEditorUi.FontSet";
export const PE_STYLE_LIBRARY = "Umbfy.StarterKit.PropertyEditorUi.StyleLibrary";
export const PE_STYLE_ID_PICKER = "Umbfy.StarterKit.PropertyEditorUi.StyleIdPicker";
/** V1 issue #434: the theme's heading and body font fields. */
export const PE_FONT_PICKER = "Umbfy.StarterKit.PropertyEditorUi.FontPicker";
export const PE_DEFAULT_ON_TOGGLE = "Umbfy.StarterKit.PropertyEditorUi.DefaultOnToggle";
/** V1 issue #434: the theme's own colour fields, with the palette's colours offered as swatches. */
export const PE_THEME_COLOR = "Umbfy.StarterKit.PropertyEditorUi.ThemeColor";
/** V1 issue #434: the colour scheme of a base button or a section style, drawn in the theme's own colours. */
export const PE_SECTION_SURFACE_PICKER = "Umbfy.StarterKit.PropertyEditorUi.SectionSurfacePicker";
export const PE_SCHEME_PICKER = "Umbfy.StarterKit.PropertyEditorUi.SchemePicker";

export const SITE_BUILDER_EDITOR_ALIASES = [PE_VARIANT_PICKER, PE_ICON_PICKER, PE_THEME_DESIGNER, PE_THEME_PRESET_PICKER, PE_DESIGN_SNAPSHOT, PE_NEWSLETTER_TARGET, PE_HEADER_DESIGNER, PE_MENU_DESIGNER, PE_FOOTER_DESIGNER, PE_COMPONENT_DESIGNER, PE_LAYOUT_PREVIEW, PE_PAGE_LAYOUT_PICKER, PE_ANALYTICS_PROVIDER_PICKER, PE_BREADCRUMB_STYLE_PICKER, PE_PAGE_BANNER_STYLE_PICKER, PE_BREADCRUMB_PLACEMENT_PICKER, PE_CHOICE, PE_DROPDOWN_CHIP_PICKER, PE_VISUAL_CHOICE, PE_FONT_PICKER, PE_STYLE_ID_PICKER, PE_ANGLE_DIAL, PE_STYLE_LIBRARY, PE_COLOUR_PALETTE, PE_FONT_SET, PE_COLUMNS_PICKER, PE_DEFAULT_ON_TOGGLE, PE_THEME_COLOR, PE_SCHEME_PICKER, PE_SECTION_SURFACE_PICKER] as const;
