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
/// <param name="Allowed">Allowed values for <see cref="NativeThemeValueKind.Choice"/>; empty otherwise.</param>
public sealed record NativeThemeProperty(
    string Alias,
    string Label,
    string Description,
    string Tab,
    string Group,
    int SortOrder,
    NativeThemeValueKind Kind,
    string RecipePath,
    IReadOnlyList<string> Allowed)
{
    public static NativeThemeProperty Choice(
        string alias, string label, string description, string tab, string group, int sort, string recipePath,
        params string[] allowed) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Choice, recipePath, allowed);

    public static NativeThemeProperty Color(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Color, recipePath, []);

    public static NativeThemeProperty Text(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Text, recipePath, []);

    public static NativeThemeProperty Integer(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Integer, recipePath, []);

    public static NativeThemeProperty Boolean(
        string alias, string label, string description, string tab, string group, int sort, string recipePath) =>
        new(alias, label, description, tab, group, sort, NativeThemeValueKind.Boolean, recipePath, []);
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
    public const string SpacesTab = "themeSpaces";
    public const string ButtonsTab = "themeButtons";
    public const string EffectsTab = "themeEffects";
    public const string AdvancedTab = "themeAdvanced";

    public static IReadOnlyList<NativeThemeTab> Tabs { get; } =
    [
        new(GeneralTab, "General", 0),
        new(ColoursTab, "Colours", 10),
        new(FontsTab, "Fonts", 20),
        new(SpacesTab, "Spaces", 30),
        new(ButtonsTab, "Buttons", 40),
        new(EffectsTab, "Effects", 60),
        new(AdvancedTab, "Advanced", 90),
    ];

    public static IReadOnlyList<NativeThemeProperty> All { get; } =
    [
        // --- General ---
        NativeThemeProperty.Text(
            "basedOn", "Based on", "Preset this theme started from. Kept for reference; changing it restyles nothing.",
            GeneralTab, "general", 0, "BasedOn"),
        NativeThemeProperty.Choice(
            "darkMode", "Dark mode", "Follow the visitor's system setting, or stay light.",
            GeneralTab, "general", 10, "DarkMode", "off", "auto"),

        // --- Colours ---
        NativeThemeProperty.Color(
            "colorPrimary", "Primary", "Main brand colour. Buttons, links and accents derive from it.",
            ColoursTab, "brand", 0, "Colors.Primary"),
        NativeThemeProperty.Color(
            "colorPrimaryHover", "Primary hover", "Leave empty to derive it from the primary colour.",
            ColoursTab, "brand", 10, "Colors.PrimaryHover"),
        NativeThemeProperty.Color(
            "colorSecondary", "Secondary", "Optional second brand colour.",
            ColoursTab, "brand", 20, "Colors.Secondary"),
        NativeThemeProperty.Color(
            "colorAccent", "Accent", "Optional highlight colour.",
            ColoursTab, "brand", 30, "Colors.Accent"),
        NativeThemeProperty.Color(
            "colorBackground", "Page background", "A HEX value, or one of white, warm, cool, tinted.",
            ColoursTab, "surfaces", 40, "Colors.Background"),
        NativeThemeProperty.Color(
            "colorText", "Body text", "Leave empty to derive a readable colour from the background.",
            ColoursTab, "text", 50, "Colors.Text"),
        NativeThemeProperty.Color(
            "colorHeading", "Heading text", "Leave empty to use the body text colour.",
            ColoursTab, "text", 60, "Colors.Heading"),
        NativeThemeProperty.Color(
            "colorLinkHover", "Link hover", "Leave empty to derive it from the primary colour.",
            ColoursTab, "text", 70, "Colors.LinkHover"),
        NativeThemeProperty.Color(
            "colorDark", "Dark surface", "Background of dark sections and the dark colour scheme.",
            ColoursTab, "surfaces", 80, "Colors.Dark"),

        // --- Fonts ---
        NativeThemeProperty.Text(
            "fontHeadingId", "Heading font", "Id from the font catalogue.",
            FontsTab, "families", 0, "Fonts.Heading.Id"),
        NativeThemeProperty.Text(
            "fontHeadingName", "Heading font name", "Shown in the backoffice. Leave empty to use the catalogue name.",
            FontsTab, "families", 10, "Fonts.Heading.Name"),
        NativeThemeProperty.Text(
            "fontHeadingCategory", "Heading font category", "Catalogue category, e.g. serif or sans-serif.",
            FontsTab, "families", 20, "Fonts.Heading.Category"),
        NativeThemeProperty.Text(
            "fontBodyId", "Body font", "Id from the font catalogue.",
            FontsTab, "families", 30, "Fonts.Body.Id"),
        NativeThemeProperty.Text(
            "fontBodyName", "Body font name", "Shown in the backoffice. Leave empty to use the catalogue name.",
            FontsTab, "families", 40, "Fonts.Body.Name"),
        NativeThemeProperty.Text(
            "fontBodyCategory", "Body font category", "Catalogue category, e.g. serif or sans-serif.",
            FontsTab, "families", 50, "Fonts.Body.Category"),
        NativeThemeProperty.Choice(
            "fontHosting", "Font hosting", "Self-hosted fonts mean visitors never contact Google.",
            FontsTab, "families", 60, "Fonts.Hosting", "google", "self"),
        NativeThemeProperty.Integer(
            "typeBaseSize", "Base text size", "Body text size in pixels, 15 to 20.",
            FontsTab, "scale", 70, "Type.BaseSize"),
        NativeThemeProperty.Choice(
            "typeScale", "Heading scale", "How much bigger each heading level is than the last.",
            FontsTab, "scale", 80, "Type.Scale", "compact", "balanced", "dramatic"),
        NativeThemeProperty.Integer(
            "typeHeadingWeight", "Heading weight", "400 to 900, in hundreds.",
            FontsTab, "scale", 90, "Type.HeadingWeight"),
        NativeThemeProperty.Boolean(
            "typeUppercaseHeadings", "Uppercase headings", "Render headings in capitals.",
            FontsTab, "scale", 100, "Type.UppercaseHeadings"),
        NativeThemeProperty.Choice(
            "typeLineHeight", "Body line height", "Space between lines of body text.",
            FontsTab, "rhythm", 110, "Type.LineHeight", "tight", "normal", "relaxed"),
        NativeThemeProperty.Choice(
            "typeHeadingLineHeight", "Heading line height", "Leave empty to follow the body line height.",
            FontsTab, "rhythm", 120, "Type.HeadingLineHeight", "tight", "normal", "relaxed"),
        NativeThemeProperty.Choice(
            "typeHeadingTracking", "Heading letter spacing", "Leave empty for the font's own spacing.",
            FontsTab, "rhythm", 130, "Type.HeadingTracking", "tight", "normal", "wide"),
        NativeThemeProperty.Choice(
            "typeBodyTracking", "Body letter spacing", "Leave empty for the font's own spacing.",
            FontsTab, "rhythm", 140, "Type.BodyTracking", "normal", "wide"),
        NativeThemeProperty.Choice(
            "typeParagraphSpacing", "Paragraph spacing", "Gap between paragraphs.",
            FontsTab, "rhythm", 150, "Type.ParagraphSpacing", "compact", "normal", "relaxed"),
        NativeThemeProperty.Choice(
            "typeBodyWeight", "Body weight", "Leave empty for the font's regular weight.",
            FontsTab, "rhythm", 160, "Type.BodyWeight", "light", "regular", "medium"),

        // --- Spaces ---
        NativeThemeProperty.Choice(
            "spacingUnit", "Spacing scale", "Overall tightness of the whole site.",
            SpacesTab, "scale", 0, "Spacing.Unit", "compact", "standard", "roomy"),
        NativeThemeProperty.Choice(
            "spacingSection", "Section padding", "Space above and below each section.",
            SpacesTab, "sections", 10, "Spacing.Section", "compact", "comfortable", "spacious", "extra"),
        NativeThemeProperty.Choice(
            "spacingMobile", "Section padding on mobile", "Reduce section padding on small screens.",
            SpacesTab, "sections", 20, "Spacing.Mobile", "same", "reduced", "compact"),
        NativeThemeProperty.Choice(
            "spacingGutter", "Container gutters", "Space between content and the edge of the screen.",
            SpacesTab, "sections", 30, "Spacing.Gutter", "tight", "standard", "roomy"),
        NativeThemeProperty.Choice(
            "spacingCardPadding", "Card padding", "Space inside cards and panels.",
            SpacesTab, "components", 40, "Spacing.CardPadding", "compact", "comfortable", "spacious"),
        NativeThemeProperty.Choice(
            "spacingGap", "Grid gap", "Space between columns and grid items.",
            SpacesTab, "components", 50, "Spacing.Gap", "tight", "standard", "loose"),
        NativeThemeProperty.Choice(
            "spacingRhythm", "Vertical rhythm", "Space between headings, text and buttons inside a section.",
            SpacesTab, "components", 60, "Spacing.Rhythm", "tight", "normal", "relaxed"),
        NativeThemeProperty.Choice(
            "layoutWidth", "Content width", "Maximum width of page content.",
            SpacesTab, "layout", 70, "Layout.Width", "narrow", "standard", "wide", "fluid"),
        NativeThemeProperty.Choice(
            "layoutDensity", "Layout density", "How tightly components pack together.",
            SpacesTab, "layout", 80, "Layout.Density", "compact", "balanced", "airy"),
        NativeThemeProperty.Choice(
            "layoutSectionWidth", "Section width", "Default container width for sections.",
            SpacesTab, "layout", 90, "Layout.SectionWidth", "standard", "wide", "extra-wide", "full"),
        NativeThemeProperty.Choice(
            "layoutHeadingAlign", "Heading alignment", "Default alignment of section headings.",
            SpacesTab, "layout", 100, "Layout.HeadingAlign", "start", "center", "end"),

        // --- Buttons ---
        NativeThemeProperty.Choice(
            "shapeButtons", "Button corners", "Corner shape of every button.",
            ButtonsTab, "shape", 0, "Shape.Buttons", "square", "rounded", "pill"),
        NativeThemeProperty.Choice(
            "shapeButtonCase", "Button text case", "Render button labels in capitals.",
            ButtonsTab, "shape", 10, "Shape.ButtonCase", "normal", "uppercase"),

        // --- Effects ---
        NativeThemeProperty.Choice(
            "shapeCorners", "Corner radius", "Default corner shape across the site.",
            EffectsTab, "surfaces", 0, "Shape.Corners", "sharp", "subtle", "soft", "rounded", "extra", "pill"),
        NativeThemeProperty.Choice(
            "shapeCards", "Card corners", "Leave empty to follow the default corner radius.",
            EffectsTab, "surfaces", 10, "Shape.Cards",
            "sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"),
        NativeThemeProperty.Choice(
            "shapeImages", "Image corners", "Leave empty to follow the default corner radius.",
            EffectsTab, "surfaces", 20, "Shape.Images",
            "sharp", "subtle", "soft", "rounded", "extra", "pill", "leaf"),
        NativeThemeProperty.Choice(
            "shapeInputs", "Field corners", "Corner shape of form fields.",
            EffectsTab, "surfaces", 30, "Shape.Inputs", "sharp", "subtle", "soft", "rounded", "pill"),
        NativeThemeProperty.Choice(
            "shapeDropdowns", "Menu corners", "Corner shape of dropdown menus.",
            EffectsTab, "surfaces", 40, "Shape.Dropdowns", "sharp", "subtle", "soft", "rounded", "extra"),
        NativeThemeProperty.Choice(
            "shapeBorderWidth", "Border width", "Thickness of borders on cards, fields and sections.",
            EffectsTab, "surfaces", 50, "Shape.BorderWidth", "none", "thin", "medium", "thick"),
        NativeThemeProperty.Choice(
            "shapeShadows", "Shadows", "Overall shadow strength.",
            EffectsTab, "shadows", 60, "Shape.Shadows", "none", "subtle", "strong"),
        NativeThemeProperty.Choice(
            "shapeCardShadow", "Card shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 70, "Shape.CardShadow",
            "none", "subtle", "soft", "elevated", "floating", "strong"),
        NativeThemeProperty.Choice(
            "shapeDropdownShadow", "Menu shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 80, "Shape.DropdownShadow",
            "none", "subtle", "soft", "elevated", "floating", "strong"),
        NativeThemeProperty.Choice(
            "shapeHeaderShadow", "Header shadow", "Leave empty to follow the overall shadow strength.",
            EffectsTab, "shadows", 90, "Shape.HeaderShadow",
            "none", "subtle", "soft", "elevated", "floating", "strong"),
        NativeThemeProperty.Choice(
            "motionSpeed", "Motion speed", "How fast transitions and animations run.",
            EffectsTab, "motion", 100, "Motion.Speed", "instant", "fast", "normal", "slow"),
        NativeThemeProperty.Choice(
            "motionEasing", "Motion easing", "The curve transitions follow.",
            EffectsTab, "motion", 110, "Motion.Easing", "standard", "smooth", "snappy", "gentle"),
        NativeThemeProperty.Choice(
            "motionHoverLift", "Hover lift", "How far cards and buttons rise on hover.",
            EffectsTab, "motion", 120, "Motion.HoverLift", "none", "subtle", "normal", "strong"),

        // --- Advanced ---
        NativeThemeProperty.Choice(
            "breakpointPreset", "Breakpoints", "Screen widths the responsive layout switches at.",
            AdvancedTab, "responsive", 0, "Breakpoints.Preset", "compact", "standard", "wide"),
        NativeThemeProperty.Choice(
            "logoSize", "Logo size", "Ignored when a logo height is set.",
            AdvancedTab, "logo", 10, "Logo.Size", "small", "medium", "large", "xlarge"),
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
