namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>How a native theme property stores its value, so the schema installer can pick a data type.</summary>
public enum NativeThemeValueKind
{
    /// <summary>Free text (font name, CSS).</summary>
    Text,

    /// <summary>A colour: a HEX value, or one of the named backgrounds the recipe allows.</summary>
    Color,

    /// <summary>A whole number.</summary>
    Integer,

    /// <summary>A true/false toggle.</summary>
    Boolean,

    /// <summary>One of <see cref="NativeThemeProperty.Allowed"/>, or empty to inherit.</summary>
    Choice,

    /// <summary>
    /// A theme preset id, stored as text. The editor fills the other tabs in from the preset, so the native
    /// properties stay the one owner of every value (ADR-0020).
    /// </summary>
    Preset,

    /// <summary>
    /// A native collection (Block List) of repeating entries, such as the Section Style registry. Its value is
    /// block JSON, so <see cref="ThemeRecipeProjection"/> reads it with its own reader and
    /// <see cref="ThemeRecipeProjection.Flatten"/> does not emit it: there is nothing to backfill a collection
    /// from, and a scalar write-back could not describe one.
    /// </summary>
    Collection,

    /// <summary>
    /// V1 issue #434: a stable id of one of the theme's own styles (a button style, a band style), stored as
    /// plain text. Its options come from the theme itself through the scoped design API, so there is no fixed
    /// value list to provision; the compiler validates the id and drops one it does not know.
    /// </summary>
    StyleId,

    /// <summary>
    /// V1 issue #434: a font from the catalogue, stored as its id (<c>system:sans</c>, <c>google:inter</c>,
    /// <c>custom</c>). The catalogue grows with the package, so there is no fixed value list to provision: the
    /// Font Picker fills its options from the scoped API and draws every web font in itself.
    /// </summary>
    Font,

    /// <summary>
    /// V1 issue #434: the font files of a custom font, picked in the Media library. The value is a media
    /// picker's own JSON, so, like <see cref="Collection"/>, <see cref="ThemeRecipeProjection.Flatten"/> does
    /// not emit it: a stored file URL cannot name the Media item it came from.
    /// </summary>
    MediaFiles,

    /// <summary>A whole number of degrees, drawn as a dial.</summary>
    Angle,

    /// <summary>
    /// The ready colour palette last applied (<see cref="ThemePaletteCatalog"/>). Picking one fills the Colours
    /// tab's own fields; the id itself is only a record of the choice, so the projection never reads it.
    /// </summary>
    Palette,

    /// <summary>
    /// 0.105: a ready heading + body font pairing, stored as its id. Picking one fills the Heading font and Body
    /// font fields on the draft, which stay the owners of the values; the recipe reads those, never this.
    /// </summary>
    FontSet,

    /// <summary>
    /// 0.105: a style library (<see cref="StyleLibraries"/>): cards and a sidebar over other fields. It owns no
    /// value, so the projection never reads it.
    /// </summary>
    Library,
}

/// <summary>A tab of the Theme document type. Aliases and sort orders are a public contract (ADR-0020).</summary>
public sealed record NativeThemeTab(string Alias, string Name, int SortOrder);

/// <summary>
/// One native property of the Theme document type: the authoritative persisted value for the part of the
/// <see cref="ThemeRecipe"/> named by <see cref="RecipePath"/> (ADR-0020).
/// </summary>
/// <param name="Alias">Umbraco property alias. Stable; never renamed.</param>
/// <param name="Label">Backoffice label.</param>
/// <param name="Description">Backoffice description.</param>
/// <param name="Tab">Alias of the owning tab, from <see cref="NativeThemeProperties.Tabs"/>.</param>
/// <param name="Group">Property group inside the tab.</param>
/// <param name="SortOrder">Sort order inside the group.</param>
/// <param name="Kind">How the value is stored.</param>
/// <param name="RecipePath">
/// Dotted path of the recipe value this property owns, e.g. <c>Colors.Primary</c>. Exactly one property owns a
/// path, and <see cref="ThemeRecipeProjection"/> is the only writer of that path.
/// </param>
/// <param name="ChoiceSetId">
/// For <see cref="NativeThemeValueKind.Choice"/>, the <see cref="ThemeChoiceSets"/> entry whose data type backs
/// this property; null otherwise. The set owns the allowed values, so one dropdown data type serves every
/// property that means the same thing.
/// </param>
public sealed record NativeThemeProperty(
    string Alias,
    string Label,
    string Description,
    string Tab,
    string Group,
    int SortOrder,
    NativeThemeValueKind Kind,
    string RecipePath,
    string? ChoiceSetId)
{
    /// <summary>Allowed values, from the choice set; empty for every other kind.</summary>
    public IReadOnlyList<string> Allowed => ThemeChoiceSets.TryById(ChoiceSetId)?.Values ?? [];

    public static NativeThemeProperty Choice(
        string alias, string label, string description, string tab, string group, int sort, string recipePath,
        string choiceSetId) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Choice, recipePath, choiceSetId);

    public static NativeThemeProperty Color(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Color, recipePath, null);

    public static NativeThemeProperty Text(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Text, recipePath, null);

    public static NativeThemeProperty Integer(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Integer, recipePath, null);

    /// <summary>A ready colour palette: picking one fills the Colours tab.</summary>
    public static NativeThemeProperty Library(StyleLibrary library, int sort) =>
        new(library.Alias, library.Label, library.Description, library.Tab, "library", sort, NativeThemeValueKind.Library,
            "Library." + library.Kind, null);

    public static NativeThemeProperty Palette(
        string alias, string label, string description, string tab, string group, int sort) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Palette, "Palette", null);

    public static NativeThemeProperty FontSet(
        string alias, string label, string description, string tab, string group, int sort) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.FontSet, "FontSet", null);

    /// <summary>A whole number of degrees, turned on the dial that draws the gradient it is setting.</summary>
    public static NativeThemeProperty Angle(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Angle, recipePath, null);

    public static NativeThemeProperty Collection(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Collection, recipePath, null);

    public static NativeThemeProperty Boolean(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Boolean, recipePath, null);

    /// <summary>A field naming one of the theme's own styles, stored as its id (V1 issue #434).</summary>
    public static NativeThemeProperty StyleId(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.StyleId, recipePath, null);

    /// <summary>A font from the catalogue, stored as its id (V1 issue #434).</summary>
    public static NativeThemeProperty Font(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Font, recipePath, null);

    /// <summary>Font files of a custom font, picked in the Media library (V1 issue #434).</summary>
    public static NativeThemeProperty MediaFiles(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.MediaFiles, recipePath, null);

    public static NativeThemeProperty Preset(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Preset, recipePath, null);
}

/// <summary>
/// The native properties of the Theme document type (ADR-0020): the authoritative persisted theme values,
/// replacing the single <c>design</c> JSON property as the editing surface. <c>design</c> stays as the derived
/// snapshot that <see cref="ThemeRecipeProjection"/> writes, so every existing reader and the whole CSS
/// pipeline keep their current input.
/// <para>
/// Aliases, tab aliases and recipe paths are a public contract. Add properties; never rename or repurpose one.
/// Every entry here must be read by <see cref="ThemeRecipeProjection"/> — a property that is persisted and not
/// projected is a value the compiler silently ignores, which a test prevents.
/// </para>
/// <para>
/// The Sections and Components tabs arrive with the section-style and component-default work (#433), and the
/// repeating collections (colour schemes, text styles, button styles) stay in the carried-forward recipe until
/// then, so no value is lost in the meantime.
/// </para>
/// </summary>
public static class NativeThemeProperties
{
    public const string GeneralTab = "themeGeneral";
    public const string ColoursTab = "themeColours";
    public const string FontsTab = "themeFonts";
    public const string HeadingsTab = "themeHeadings";

    /// <summary>
    /// The groups of the Fonts tab, in order (0.105): the fonts the theme may use, then body text, then headings,
    /// then per-role heading styles, then the smaller text details. Each Fonts property's <c>Group</c> names one;
    /// the installer creates them inside the tab and moves an upgraded site's fields into them.
    /// </summary>
    public static IReadOnlyList<(string Alias, string Name, int SortOrder)> AdvancedGroups { get; } =
    [
        // 0.105: the theme's nine colours, set through the palettes on the Colours tab. Kept here, not removed,
        // so every theme keeps its values and an expert can still type one in.
        ("colourValues", "Colour values", 0),
        ("sectionValues", "Section style values", 10),
        ("buttonValues", "Button style values", 20),
        ("headingValues", "Heading style values", 30),
        // 0.105: the fine-tuning of text, off the Fonts tab so it shows what an editor needs.
        ("textDetails", "Text details", 40),
        // 0.105: the earlier "Your own font" fields. Fonts are uploaded once, under Fonts › Your fonts; these keep
        // a theme that used them working and stay editable here.
        ("ownFontFiles", "Own font (earlier versions)", 50),
    ];

    /// <summary>The groups of the Fonts tab, in order (0.105).</summary>
    public static IReadOnlyList<(string Alias, string Name, int SortOrder)> FontsGroups { get; } =
    [
        // 0.105: what an editor needs, in the order they decide it: the set (or the two fonts), then body text,
        // then their own uploaded fonts. Fine-tuning moved to Advanced › Text details.
        ("families", "Fonts", 0),
        ("body", "Body text", 10),
        ("library", "Your fonts", 20),
    ];
    public const string SpacesTab = "themeSpaces";
    public const string ButtonsTab = "themeButtons";
    public const string SectionsTab = "themeSections";
    public const string EffectsTab = "themeEffects";
    public const string AdvancedTab = "themeAdvanced";

    public static IReadOnlyList<NativeThemeTab> Tabs { get; } =
    [
        new(GeneralTab, "General", 0),
        new(ColoursTab, "Colours", 10),
        new(FontsTab, "Fonts", 20),
        new(HeadingsTab, "Headings", 25),
        new(SpacesTab, "Spaces", 30),
        new(ButtonsTab, "Buttons", 40),
        new(SectionsTab, "Sections", 50),
        new(EffectsTab, "Effects", 60),
        new(AdvancedTab, "Advanced", 90),
    ];

    public static IReadOnlyList<NativeThemeProperty> All { get; } =
    [
        // --- General ---
        NativeThemeProperty.Preset(
            "basedOn", "Based on",
            "Start from a ready-made design. Picking one fills in the tabs below, which you can then change; "
            + "it is saved with the rest of the theme.",
            GeneralTab, "general", 0, "BasedOn"),
        NativeThemeProperty.Choice(
            "darkMode", "Dark mode", "Follow the visitor's system setting, or stay light.",
            GeneralTab, "general", 10, "DarkMode", "dark-mode"),

        // --- Colours ---
        NativeThemeProperty.Palette(
            "colorPalette", "Palettes",
            "The theme's colours come from the palette in use. Open a palette to see it, use it, or copy it; open "
            + "one of your own to rename it or change a colour. The built-in ones are checked for readable text.",
            ColoursTab, "brand", -10),

        // --- Fonts ---
        NativeThemeProperty.FontSet(
            "fontSet", "Font set",
            "Ready pairings for headings and body text. Picking one fills the Heading font and Body font below; "
            + "either can still be changed on its own.",
            FontsTab, "families", -10),
        NativeThemeProperty.Font(
            "fontHeadingId", "Heading font", "Used by every heading (H1 to H6). Change it here to differ from the set; the Headings tab styles each level.",
            FontsTab, "families", 20, "Fonts.Heading.Id"),
        NativeThemeProperty.Font(
            "fontBodyId", "Body font", "Used by paragraphs, lists, buttons and forms. System fonts download nothing.",
            FontsTab, "families", 30, "Fonts.Body.Id"),
        NativeThemeProperty.Choice(
            "fontHosting", "Font hosting", "Self-hosted fonts mean visitors never contact Google.",
            FontsTab, "families", 40, "Fonts.Hosting", "font-hosting"),
        NativeThemeProperty.Integer(
            "typeBaseSize", "Base text size", "Body text size in pixels, 15 to 20.",
            FontsTab, "body", 140, "Type.BaseSize"),
        NativeThemeProperty.Choice(
            "typeLineHeight", "Body line height", "Space between lines of body text.",
            FontsTab, "body", 160, "Type.LineHeight", "line-height"),

        NativeThemeProperty.Collection(
            SiteBuilder.SiteBuilderAliases.ThemeFonts,
            "Your fonts",
            "The one place to add a font of your own: upload its .woff2 files to the Media library and add an "
            + "entry here, one per cut (regular, italic, bold). It then appears under \"Your fonts\" in the "
            + "Heading font and Body font pickers. Not needed for Google or system fonts.",
            FontsTab,
            "library",
            0,
            "Fonts.Library"),

        // --- Headings (0.105: the library; its fields are in Advanced › Heading style values) ---
        NativeThemeProperty.Library(StyleLibraries.Headings, 0),

        // --- Spaces ---
        NativeThemeProperty.Integer(
            "spacingBase", "Spacing step (px)",
            "The size of one step of the spacing scale, 2 to 8. Every space on the site is a multiple of it.",
            SpacesTab, "scale", 0, "Spacing.BaseStep"),
        NativeThemeProperty.Choice(
            "spacingUnit", "Spacing scale", "Overall tightness of the whole site.",
            SpacesTab, "scale", 0, "Spacing.Unit", "spacing-unit"),
        NativeThemeProperty.Choice(
            "spacingSection", "Section padding", "Space above and below each section.",
            SpacesTab, "sections", 10, "Spacing.Section", "section-padding"),
        NativeThemeProperty.Choice(
            "spacingMobile", "Section padding on mobile", "Reduce section padding on small screens.",
            SpacesTab, "sections", 20, "Spacing.Mobile", "mobile-padding"),
        NativeThemeProperty.Choice(
            "spacingGutter", "Container gutters", "Space between content and the edge of the screen.",
            SpacesTab, "sections", 30, "Spacing.Gutter", "gutter"),
        NativeThemeProperty.Choice(
            "spacingCardPadding", "Card padding", "Space inside cards and panels.",
            SpacesTab, "components", 40, "Spacing.CardPadding", "card-padding"),
        NativeThemeProperty.Choice(
            "spacingGap", "Grid gap", "Space between columns and grid items.",
            SpacesTab, "components", 50, "Spacing.Gap", "grid-gap"),
        NativeThemeProperty.Choice(
            "spacingRhythm", "Vertical rhythm", "Space between headings, text and buttons inside a section.",
            SpacesTab, "components", 60, "Spacing.Rhythm", "rhythm"),
        NativeThemeProperty.Choice(
            "layoutWidth", "Content width", "Maximum width of page content.",
            SpacesTab, "layout", 70, "Layout.Width", "content-width"),
        NativeThemeProperty.Choice(
            "layoutDensity", "Layout density", "How tightly components pack together.",
            SpacesTab, "layout", 80, "Layout.Density", "density"),
        NativeThemeProperty.Choice(
            "layoutSectionWidth", "Section width", "Default container width for sections.",
            SpacesTab, "layout", 90, "Layout.SectionWidth", "section-width"),
        NativeThemeProperty.Choice(
            "layoutHeadingAlign", "Heading alignment", "Default alignment of section headings.",
            SpacesTab, "layout", 100, "Layout.HeadingAlign", "align"),

        // --- Buttons (0.105: the library; its fields are in Advanced › Button style values) ---
        NativeThemeProperty.Library(StyleLibraries.Buttons, 0),

        // --- Sections (0.105: the library; its fields are in Advanced › Section style values) ---
        NativeThemeProperty.Library(StyleLibraries.Sections, 0),

        // --- Effects ---
        NativeThemeProperty.Choice(
            "shapeCorners", "Corner radius", "Default corner shape across the site.",
            EffectsTab, "surfaces", 0, "Shape.Corners", "corners"),
        NativeThemeProperty.Choice(
            "shapeCards", "Card corners", "Leave empty to follow the default corner radius.",
            EffectsTab, "surfaces", 10, "Shape.Cards", "element-corners"),
        NativeThemeProperty.Choice(
            "shapeImages", "Image corners", "Leave empty to follow the default corner radius.",
            EffectsTab, "surfaces", 20, "Shape.Images", "element-corners"),
        NativeThemeProperty.Choice(
            "shapeInputs", "Field corners", "Corner shape of form fields.",
            EffectsTab, "surfaces", 30, "Shape.Inputs", "input-corners"),
        NativeThemeProperty.Choice(
            "shapeDropdowns", "Menu corners", "Corner shape of dropdown menus.",
            EffectsTab, "surfaces", 40, "Shape.Dropdowns", "menu-corners"),
        NativeThemeProperty.Choice(
            "shapeBorderWidth", "Border width", "Thickness of borders on cards, fields and sections.",
            EffectsTab, "surfaces", 50, "Shape.BorderWidth", "border-width"),
        NativeThemeProperty.Choice(
            "shapeShadows", "Shadows", "Overall shadow strength.",
            EffectsTab, "shadows", 60, "Shape.Shadows", "shadow-strength"),
        NativeThemeProperty.Choice(
            "shapeCardShadow", "Card shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 70, "Shape.CardShadow", "shadow-preset"),
        NativeThemeProperty.Choice(
            "shapeDropdownShadow", "Menu shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 80, "Shape.DropdownShadow", "shadow-preset"),
        NativeThemeProperty.Choice(
            "shapeHeaderShadow", "Header shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 90, "Shape.HeaderShadow", "shadow-preset"),
        NativeThemeProperty.Choice(
            "motionSpeed", "Motion speed", "How fast transitions and animations run.",
            EffectsTab, "motion", 100, "Motion.Speed", "motion-speed"),
        NativeThemeProperty.Choice(
            "motionEasing", "Motion easing", "The curve transitions follow.",
            EffectsTab, "motion", 110, "Motion.Easing", "motion-easing"),
        NativeThemeProperty.Choice(
            "motionHoverLift", "Hover lift", "How far cards and buttons rise on hover.",
            EffectsTab, "motion", 120, "Motion.HoverLift", "hover-lift"),

        // --- Advanced: colour values (0.105, set through the palettes on the Colours tab) ---
        NativeThemeProperty.Color(
            "colorPrimary", "Primary", "Main brand colour. Buttons, links and accents derive from it.",
            AdvancedTab, "colourValues", 0, "Colors.Primary"),
        NativeThemeProperty.Color(
            "colorPrimaryHover", "Primary hover", "Leave empty to derive it from the primary colour.",
            AdvancedTab, "colourValues", 10, "Colors.PrimaryHover"),
        NativeThemeProperty.Color(
            "colorSecondary", "Secondary", "Optional second brand colour.",
            AdvancedTab, "colourValues", 20, "Colors.Secondary"),
        NativeThemeProperty.Color(
            "colorAccent", "Accent", "Optional highlight colour.",
            AdvancedTab, "colourValues", 30, "Colors.Accent"),
        NativeThemeProperty.Color(
            "colorBackground", "Page background", "A HEX value, or one of white, warm, cool, tinted.",
            AdvancedTab, "colourValues", 40, "Colors.Background"),
        NativeThemeProperty.Color(
            "colorText", "Body text", "Leave empty to derive a readable colour from the background.",
            AdvancedTab, "colourValues", 50, "Colors.Text"),
        NativeThemeProperty.Color(
            "colorHeading", "Heading text", "Leave empty to use the body text colour.",
            AdvancedTab, "colourValues", 60, "Colors.Heading"),
        NativeThemeProperty.Color(
            "colorLinkHover", "Link hover", "Leave empty to derive it from the primary colour.",
            AdvancedTab, "colourValues", 70, "Colors.LinkHover"),
        NativeThemeProperty.Color(
            "colorDark", "Dark surface", "Background of dark sections and the dark colour scheme.",
            AdvancedTab, "colourValues", 80, "Colors.Dark"),

        // --- Advanced: button style values (0.105, edited through the Buttons library) ---
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseBase,
            "Base button style",
            "The look every named button style starts from. A named style that leaves a field empty uses the "
                + "value set here.",
            AdvancedTab, "buttonValues", 300, "Buttons.Base.Base", "button-style-base"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseScheme,
            "Base button colours",
            "Colour scheme of the base button.",
            AdvancedTab, "buttonValues", 301, "Buttons.Base.Scheme", "button-style-scheme"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseShape,
            "Base button corners",
            "Corner shape of the base button. Empty follows the theme's own button corners.",
            AdvancedTab, "buttonValues", 302, "Buttons.Base.Shape", "button-corners"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseSize,
            "Base button padding",
            "Padding of the base button. Empty follows the theme.",
            AdvancedTab, "buttonValues", 303, "Buttons.Base.Size", "button-style-size"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseCase,
            "Base button label case",
            "Label case of the base button. Empty follows the theme.",
            AdvancedTab, "buttonValues", 304, "Buttons.Base.Case", "text-case"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseWeight,
            "Base button label weight",
            "Label weight of the base button. Empty follows the theme.",
            AdvancedTab, "buttonValues", 305, "Buttons.Base.Weight", "text-weight"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseBorderWidth,
            "Base button border width",
            "Border drawn around the base button. Empty follows the theme.",
            AdvancedTab, "buttonValues", 306, "Buttons.Base.BorderWidth", "border-width"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseFont,
            "Base button label font",
            "Which of the theme's two fonts button labels use. Empty keeps the page's font.",
            AdvancedTab, "buttonValues", 313, "Buttons.Base.Font", "button-style-font"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseLetterSpacing,
            "Base button letter spacing",
            "Tracking of the base button's label. Empty follows the theme.",
            AdvancedTab, "buttonValues", 314, "Buttons.Base.LetterSpacing", "button-style-tracking"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseIconSize,
            "Base button icon size",
            "Size of an icon next to the label. Empty keeps the shipped size.",
            AdvancedTab, "buttonValues", 315, "Buttons.Base.IconSize", "button-style-icon-size"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseIconGap,
            "Base button icon spacing",
            "Space between the icon and the label. Empty follows the theme.",
            AdvancedTab, "buttonValues", 316, "Buttons.Base.IconGap", "button-style-icon-gap"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseMobileSize,
            "Base button padding on mobile",
            "Empty keeps the padding the base button already has.",
            AdvancedTab, "buttonValues", 317, "Buttons.Base.MobileSize", "button-style-size"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.ButtonBaseMobileWidth,
            "Base button width on mobile",
            "Full makes the button span the width of its container on a small screen.",
            AdvancedTab, "buttonValues", 318, "Buttons.Base.MobileWidth", "button-style-mobile-width"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseBackgroundColor,
            "Base button fill",
            "Empty derives the fill from the button's kind and colour scheme, as it always has.",
            AdvancedTab, "buttonValues", 307, "Buttons.Base.BackgroundColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseTextColor,
            "Base button label colour",
            "Empty derives the label colour from the colour scheme.",
            AdvancedTab, "buttonValues", 308, "Buttons.Base.TextColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseBorderColor,
            "Base button border colour",
            "Empty derives the border colour from the colour scheme.",
            AdvancedTab, "buttonValues", 309, "Buttons.Base.BorderColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseHoverBackgroundColor,
            "Base button fill on hover, focus and press",
            "One value for all three states, so they cannot disagree.",
            AdvancedTab, "buttonValues", 310, "Buttons.Base.HoverBackgroundColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseHoverTextColor,
            "Base button label on hover, focus and press",
            "One value for all three states, so they cannot disagree.",
            AdvancedTab, "buttonValues", 311, "Buttons.Base.HoverTextColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.ButtonBaseHoverBorderColor,
            "Base button border on hover, focus and press",
            "One value for all three states, so they cannot disagree.",
            AdvancedTab, "buttonValues", 312, "Buttons.Base.HoverBorderColor"),
        NativeThemeProperty.Choice(
            "shapeButtons", "Button corners", "Corner shape of every button.",
            AdvancedTab, "buttonValues", 400, "Shape.Buttons", "button-corners"),
        NativeThemeProperty.Choice(
            "shapeButtonCase", "Button text case", "Render button labels in capitals.",
            AdvancedTab, "buttonValues", 410, "Shape.ButtonCase", "text-case"),

        NativeThemeProperty.Collection(
            SiteBuilder.SiteBuilderAliases.ThemeButtonStyles,
            "Button styles",
            "Named looks a button can take: base, colours, corners, padding and label. Leave a field empty to "
            + "follow the Base Button and the settings above. Every style keeps its own identity, so a button "
            + "using one keeps its look when the style is renamed.",
            AdvancedTab,
            "buttonValues",
            500,
            "Buttons"),

        // --- Advanced: section style values (0.105, edited through the Sections library) ---
        // The permanent Base Content Section. Native fields rather than a collection entry: it cannot be
        // deleted, renamed or reordered, and every named style inherits from it (V1 issue #433).
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseScheme,
            "Base colours",
            "Colour scheme every content section starts from. Empty keeps the page background.",
            AdvancedTab, "sectionValues", 100, "Sections.Base.Scheme", "section-style-scheme"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseGradientFrom,
            "Base gradient from",
            "Set both ends to start every section from a gradient instead of a flat scheme.",
            AdvancedTab, "sectionValues", 101, "Sections.Base.GradientFrom", "section-style-scheme"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseGradientTo,
            "Base gradient to",
            "End of the base gradient.",
            AdvancedTab, "sectionValues", 102, "Sections.Base.GradientTo", "section-style-scheme"),
        NativeThemeProperty.Angle(
            SiteBuilder.SiteBuilderAliases.SectionBaseGradientAngle,
            "Base gradient angle",
            "Turn the dial, which draws the direction it is setting. Empty follows 135, a diagonal.",
            AdvancedTab, "sectionValues", 103, "Sections.Base.GradientAngle"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseGradientType,
            "Base gradient shape",
            "Linear blends in a straight line at the angle; Radial spreads from the centre; Angular turns round the "
            + "centre, starting at the angle. Empty is linear.",
            AdvancedTab, "sectionValues", 103, "Sections.Base.GradientType", "gradient-type"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBasePadding,
            "Base padding",
            "Vertical space inside a content section. Choosing None means no padding at all.",
            AdvancedTab, "sectionValues", 104, "Sections.Base.Padding", "section-style-padding"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseBorder,
            "Base frame",
            "Border drawn around a content section.",
            AdvancedTab, "sectionValues", 105, "Sections.Base.Border", "border-width"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseRadius,
            "Base corners",
            "Corner radius of a content section.",
            AdvancedTab, "sectionValues", 106, "Sections.Base.Radius", "section-style-corners"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseShadow,
            "Base shadow",
            "Elevation under a content section.",
            AdvancedTab, "sectionValues", 107, "Sections.Base.Shadow", "section-style-shadow"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseAlign,
            "Base text alignment",
            "Alignment inside a content section. A block's own alignment still wins.",
            AdvancedTab, "sectionValues", 108, "Sections.Base.Align", "align"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseHeadingColor,
            "Base heading colour",
            "Heading colour inside the band. Empty follows the band's colour scheme, as it always has.",
            AdvancedTab, "sectionValues", 109, "Sections.Base.HeadingColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseTextColor,
            "Base text colour",
            "Body text colour inside the band. Empty follows the band's colour scheme.",
            AdvancedTab, "sectionValues", 110, "Sections.Base.TextColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseMutedColor,
            "Base muted text colour",
            "Descriptions, captions and secondary copy. Empty follows the band's colour scheme.",
            AdvancedTab, "sectionValues", 111, "Sections.Base.MutedColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowColor,
            "Base eyebrow colour",
            "The small label above a heading. Empty keeps the theme's own eyebrow colour.",
            AdvancedTab, "sectionValues", 112, "Sections.Base.EyebrowColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseLinkColor,
            "Base link colour",
            "Links inside the band. Empty follows the band's colour scheme.",
            AdvancedTab, "sectionValues", 113, "Sections.Base.LinkColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseLinkHoverColor,
            "Base link hover and focus colour",
            "Used for both hover and keyboard focus, so the two never disagree.",
            AdvancedTab, "sectionValues", 114, "Sections.Base.LinkHoverColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseMarkerColor,
            "Base list marker colour",
            "Bullets and numbers inside the band. Empty uses the text colour.",
            AdvancedTab, "sectionValues", 115, "Sections.Base.MarkerColor"),
        NativeThemeProperty.Color(
            SiteBuilder.SiteBuilderAliases.SectionBaseBorderColor,
            "Base border colour",
            "Borders and rules inside the band, including its own frame.",
            AdvancedTab, "sectionValues", 116, "Sections.Base.BorderColor"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseGap,
            "Base inner spacing",
            "Space between a heading, its text and its buttons inside the band. Empty follows the theme's own "
                + "vertical rhythm; None means no space at all.",
            AdvancedTab, "sectionValues", 117, "Sections.Base.Gap", "section-style-gap"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowPosition,
            "Base eyebrow position",
            "Where the small label sits: above the heading, or below it.",
            AdvancedTab, "sectionValues", 118, "Sections.Base.EyebrowPosition", "section-style-eyebrow"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowLine,
            "Base eyebrow rule",
            "A short decorative rule above or below the eyebrow.",
            AdvancedTab, "sectionValues", 119, "Sections.Base.EyebrowLine", "section-style-eyebrow-line"),
        NativeThemeProperty.StyleId(
            SiteBuilder.SiteBuilderAliases.SectionBaseButtons,
            "Base buttons",
            "The button style the band's own buttons use. A button that already carries a style of its own "
                + "keeps it.",
            AdvancedTab, "sectionValues", 120, "Sections.Base.Buttons"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseMobilePadding,
            "Base padding on mobile",
            "Vertical space inside the band on a small screen. Empty follows the padding above and the theme's "
                + "own mobile reduction.",
            AdvancedTab, "sectionValues", 121, "Sections.Base.MobilePadding", "section-style-padding"),
        NativeThemeProperty.Choice(
            SiteBuilder.SiteBuilderAliases.SectionBaseMobileAlign,
            "Base text alignment on mobile",
            "Alignment on a small screen. A block's own alignment still wins.",
            AdvancedTab, "sectionValues", 122, "Sections.Base.MobileAlign", "align"),

        NativeThemeProperty.Collection(
            SiteBuilder.SiteBuilderAliases.ThemeSectionStyles,
            "Section styles",
            "Named bands a component can sit in: background, padding, frame and alignment. Leave a field empty "
            + "to inherit the Base Content Section. Every style keeps its own identity, so a page using one "
            + "keeps its look when the style is renamed.",
            AdvancedTab,
            "sectionValues",
            200,
            "Sections"),

        // --- Heading style values (0.105: set through the Headings library) ---
        NativeThemeProperty.Choice(
            "typeScale", "Heading scale", "How much bigger each heading level is than the last.",
            AdvancedTab, "headingValues", 300, "Type.Scale", "type-scale"),

        NativeThemeProperty.Integer(
            "typeHeadingWeight", "Heading weight", "400 to 900, in hundreds.",
            AdvancedTab, "headingValues", 310, "Type.HeadingWeight"),

        NativeThemeProperty.Boolean(
            "typeUppercaseHeadings", "Uppercase headings", "Render headings in capitals.",
            AdvancedTab, "headingValues", 320, "Type.UppercaseHeadings"),

        NativeThemeProperty.Choice(
            "typeHeadingLineHeight", "Heading line height", "Leave empty to follow the body line height.",
            AdvancedTab, "headingValues", 330, "Type.HeadingLineHeight", "line-height"),

        NativeThemeProperty.Choice(
            "typeHeadingTracking", "Heading letter spacing", "Leave empty for the font's own spacing.",
            AdvancedTab, "headingValues", 340, "Type.HeadingTracking", "heading-tracking"),

        NativeThemeProperty.Collection(
            SiteBuilder.SiteBuilderAliases.ThemeTypography,
            "Typography",
            "Set a role by hand: which font from the library it uses, its line height, letter spacing, case and "
            + "its size at each screen width. Every field is optional and an empty one follows the settings "
            + "above, so a row only changes what it fills in.",
            AdvancedTab,
            "headingValues",
            400,
            "Type.Roles"),

        // --- Advanced: text details (0.105, off the Fonts tab) ---
        NativeThemeProperty.Choice(
            "typeBodyWeight", "Body weight", "Leave empty for the font's regular weight.",
            AdvancedTab, "textDetails", 150, "Type.BodyWeight", "body-weight"),
        NativeThemeProperty.Choice(
            "typeBodyTracking", "Body letter spacing", "Leave empty for the font's own spacing.",
            AdvancedTab, "textDetails", 170, "Type.BodyTracking", "body-tracking"),
        NativeThemeProperty.Choice(
            "typeParagraphSpacing", "Paragraph spacing", "Gap between paragraphs.",
            AdvancedTab, "textDetails", 180, "Type.ParagraphSpacing", "paragraph-spacing"),
        NativeThemeProperty.Choice(
            "typeStrongWeight", "Bold text weight", "How heavy bold text is, in text and rich text.",
            AdvancedTab, "textDetails", 400, "Type.StrongWeight", "text-weight"),
        NativeThemeProperty.Choice(
            "typeListIndent", "List indent", "How far bulleted and numbered lists are indented.",
            AdvancedTab, "textDetails", 410, "Type.ListIndent", "list-indent"),
        NativeThemeProperty.Choice(
            "typeListItemSpace", "List item spacing", "Gap between items in a list.",
            AdvancedTab, "textDetails", 420, "Type.ListItemSpace", "list-item-space"),
        NativeThemeProperty.Choice(
            "typeTableHeadWeight", "Table header weight", "How heavy table header cells are.",
            AdvancedTab, "textDetails", 430, "Type.TableHeadWeight", "text-weight"),
        NativeThemeProperty.Choice(
            "typeLinkUnderline", "Link underline", "Whether links in text are underlined.",
            AdvancedTab, "textDetails", 440, "Type.LinkUnderline", "link-underline"),

        // --- Advanced: own font, earlier versions (0.105: fonts are added once, under Fonts › Your fonts) ---
        NativeThemeProperty.Text(
            "fontHeadingName", "Heading font name", "Shown in the backoffice. Leave empty to use the catalogue name.",
            AdvancedTab, "ownFontFiles", 210, "Fonts.Heading.Name"),
        NativeThemeProperty.Text(
            "fontHeadingCategory", "Heading font category", "Catalogue category, e.g. serif or sans-serif.",
            AdvancedTab, "ownFontFiles", 220, "Fonts.Heading.Category"),
        NativeThemeProperty.MediaFiles(
            "fontHeadingFiles", "Heading font files", "Only for your own font: .woff2 (or .woff) files from the Media library, one per weight.",
            AdvancedTab, "ownFontFiles", 230, "Fonts.Heading.Files"),
        NativeThemeProperty.Text(
            "fontBodyName", "Body font name", "Shown in the backoffice. Leave empty to use the catalogue name.",
            AdvancedTab, "ownFontFiles", 110, "Fonts.Body.Name"),
        NativeThemeProperty.Text(
            "fontBodyCategory", "Body font category", "Catalogue category, e.g. serif or sans-serif.",
            AdvancedTab, "ownFontFiles", 120, "Fonts.Body.Category"),
        NativeThemeProperty.MediaFiles(
            "fontBodyFiles", "Body font files", "Only for your own font: .woff2 (or .woff) files from the Media library, one per weight.",
            AdvancedTab, "ownFontFiles", 130, "Fonts.Body.Files"),

        // --- Advanced ---
        NativeThemeProperty.Choice(
            "breakpointPreset", "Breakpoints", "Screen widths the responsive layout switches at.",
            AdvancedTab, "responsive", 0, "Breakpoints.Preset", "breakpoints"),
        NativeThemeProperty.Choice(
            "logoSize", "Logo size", "Ignored when a logo height is set.",
            AdvancedTab, "logo", 10, "Logo.Size", "logo-size"),
        NativeThemeProperty.Integer(
            "logoHeight", "Logo height", "Height in pixels, 20 to 120. Overrides the logo size.",
            AdvancedTab, "logo", 20, "Logo.Height"),
        NativeThemeProperty.Boolean(
            "logoShowName", "Show site name beside the logo", "Useful for a mark-only logo.",
            AdvancedTab, "logo", 30, "Logo.ShowName"),
        NativeThemeProperty.Text(
            "customCss", "Custom CSS", "Sanitised before it is published. Prefer theme settings where one exists.",
            AdvancedTab, "custom", 40, "CustomCss"),
        NativeThemeProperty.Text(
            "customJs", "Custom JavaScript", "Published as its own file, never inlined. Sanitised before publishing.",
            AdvancedTab, "custom", 50, "CustomJs"),
    ];

    /// <summary>Every native theme property alias.</summary>
    public static IReadOnlySet<string> Aliases { get; } =
        All.Select(p => p.Alias).ToHashSet(StringComparer.Ordinal);

    /// <summary>Every recipe path owned by a native property.</summary>
    public static IReadOnlySet<string> RecipePaths { get; } =
        All.Select(p => p.RecipePath).ToHashSet(StringComparer.Ordinal);

    public static NativeThemeProperty? TryGet(string alias) =>
        All.FirstOrDefault(p => string.Equals(p.Alias, alias, StringComparison.Ordinal));
}
