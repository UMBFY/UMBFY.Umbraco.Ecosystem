using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// ADR-0020: the native properties of the Theme document type, which are the authoritative persisted theme
/// values. The single <c>design</c> property stays as the derived snapshot that
/// <see cref="ThemeRecipeProjection"/> writes, and moves to the Advanced tab so it is no longer the editing
/// surface.
/// <para>
/// Additive and idempotent, per ADR-0011: properties are ensured and never removed, data types carry fixed
/// keys, and re-running changes nothing.
/// </para>
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    private const int SnapshotSortOrder = 1000;

    private const string SnapshotName = "Stored design (read-only)";

    private const string SnapshotDescription =
        "The compiled design of this theme, written automatically whenever the theme is saved. " +
        "Design the theme on the tabs above; anything changed here is replaced on the next save.";

    /// <summary>
    /// Ensures the data types the native theme tabs need and returns the property definitions for them, in
    /// catalogue order.
    /// </summary>
    private async Task<SchemaPropertyDefinition[]> BuildNativeThemePropertiesAsync(
        StarterKitDataTypeSet dts,
        IDataType preset,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // V1 issue #434: a theme colour, on the package's own control — a swatch, the hex value as text, a
        // Clear button and the palette's own colours as one-click swatches.
        IDataType color = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.ColorKey,
                ThemeChoiceSets.ColorName,
                ThemeChoiceSets.ColorEditorAlias,
                ThemeChoiceSets.ColorEditorUiAlias,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // A gradient's direction, turned on a dial that draws the gradient, rather than typed as a number an
        // editor has to picture. Umbraco.Integer over the same whole number the number box stored, so every
        // angle already saved keeps its meaning and nothing has to be migrated.
        IDataType angle = await EnsureGradientAngleDataTypeAsync(created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // The Colours tab's palettes. The value is the id last applied, or (0.105) JSON that also holds the theme's
        // own palettes: {"selected":"…","custom":[{"id","name","values":{alias:colour}}]}. Text storage, because
        // a few palettes outgrow the 512 characters a Plain.String over Nvarchar holds; the built-in palettes come
        // from the theme designer's options, so a newer package's palettes reach a site without a change here.
        IDataType palette = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ColourPaletteLibraryDataTypeKey,
                "UMBFY - Colour Palettes",
                Constants.PropertyEditors.Aliases.PlainString,
                PropertyEditorCatalog.ColourPalette,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Ntext,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // 0.105: the Fonts tab's ready pairings. The value is a set id; the two font fields own the fonts.
        IDataType fontSet = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.FontSetDataTypeKey,
                "UMBFY - Font Set",
                Constants.PropertyEditors.Aliases.PlainString,
                PropertyEditorCatalog.FontSet,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // 0.105: the style libraries (cards and a sidebar over the fields they edit). They store nothing of their
        // own; the configuration tells the client which fields are the base style and which the named ones.
        Dictionary<string, IDataType> libraries = new(StringComparer.Ordinal);
        foreach (StyleLibrary library in StyleLibraries.All)
        {
            libraries[library.Alias] = await _siteDataTypes.EnsureConfiguredEditorAsync(
                    library.DataTypeKey,
                    library.DataTypeName,
                    Constants.PropertyEditors.Aliases.PlainString,
                    PropertyEditorCatalog.StyleLibrary,
                    SchemaFolderCatalog.DtThemeAppearanceKey,
                    ValueStorageType.Nvarchar,
                    new Dictionary<string, object>(StringComparer.Ordinal) { ["library"] = library.ToConfigJson() },
                    created,
                    skipped,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // The page background is the one colour that also takes a word (white, warm, cool, tinted), so it has
        // a data type of its own: the words are offered there and nowhere else.
        IDataType pageBackground = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.PageBackgroundKey,
                ThemeChoiceSets.PageBackgroundName,
                ThemeChoiceSets.ColorEditorAlias,
                ThemeChoiceSets.ColorEditorUiAlias,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["words"] = "backgrounds" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // V1 issue #434: a field that names one of the theme's own button styles. A theme defines its own, so
        // there is no fixed value list to provision: the id is stored as plain text and the shared Style Id
        // Picker fills its options from the scoped design API, showing each style as it actually looks.
        IDataType buttonStylePicker = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.ButtonStylePickerKey,
                ThemeChoiceSets.ButtonStylePickerName,
                ThemeChoiceSets.StylePickerEditorAlias,
                PropertyEditors.PropertyEditorCatalog.StyleIdPicker,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["registry"] = "buttons" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // V1 issue #434: the heading and body font fields. Plain string storage, so the stored value is the
        // font's id and nothing else; the Font Picker draws the catalogue and a font of the site's own.
        IDataType fontPicker = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.FontPickerKey,
                ThemeChoiceSets.FontPickerName,
                ThemeChoiceSets.StylePickerEditorAlias,
                PropertyEditors.PropertyEditorCatalog.FontPicker,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(),
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType fontFiles = await EnsureFontFilesPickerAsync(created, skipped, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, IDataType> choices = new(StringComparer.Ordinal);
        foreach (ThemeChoiceSet set in ThemeChoiceSets.All)
        {
            // reconcile: the item list is package-owned, so an upgrade that adds a value updates the data type.
            // V1 issue #434: a set with a picture set is drawn by the shared Visual Choice editor — the same
            // tiles a block's settings use. A set that needs the theme's own colours to be drawn names its own
            // editor instead. 0.105: the font host, the last plain drop-down, has tiles too.
            choices[set.Id] = await _siteDataTypes.EnsureDropdownAsync(
                    set.Key,
                    set.Name,
                    SchemaFolderCatalog.DtThemeAppearanceKey,
                    set.Values,
                    set.EditorUi
                        ?? (set.Visual is null
                            ? StarterKitDataTypeCatalog.DropdownUiAlias
                            : PropertyEditors.PropertyEditorCatalog.VisualChoice),
                    reconcile: true,
                    created,
                    skipped,
                    cancellationToken,
                    visual: set.Visual)
                .ConfigureAwait(false);
        }

        IDataType buttonStyles = await EnsureButtonStyleCollectionAsync(
                dts, choices, color, angle, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        IDataType sectionStyles = await EnsureSectionStyleCollectionAsync(
                dts, choices, color, angle, buttonStylePicker, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // V1 issue #434: a field that names one of the theme's own fonts, drawn by the same Style Id Picker as
        // the button styles — the library is per theme, so there is no fixed value list to provision.
        IDataType fontRef = await _siteDataTypes.EnsureConfiguredEditorAsync(
                ThemeChoiceSets.FontRefKey,
                ThemeChoiceSets.FontRefName,
                ThemeChoiceSets.StylePickerEditorAlias,
                PropertyEditors.PropertyEditorCatalog.StyleIdPicker,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                ValueStorageType.Nvarchar,
                new Dictionary<string, object>(StringComparer.Ordinal) { ["registry"] = "fonts" },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType fontLibrary = await EnsureFontLibraryCollectionAsync(
                dts, choices, fontPicker, fontFiles, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        IDataType typography = await EnsureTypographyCollectionAsync(
                dts, choices, fontRef, color, created, skipped, cancellationToken)
            .ConfigureAwait(false);

        // The drop-down the picker replaced (schema v43-v45, never released): an install provisioned with it
        // keeps its stored ids and gets the picker instead.
        Guid[] fromDropdown = [ThemeChoiceSets.RetiredSectionButtonsDropdownKey];
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey,
                SiteBuilderAliases.SectionBaseButtons,
                buttonStylePicker,
                fromDropdown,
                created,
                cancellationToken)
            .ConfigureAwait(false);
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeSectionStyleKey,
                SiteBuilderAliases.SectionStyleButtons,
                buttonStylePicker,
                fromDropdown,
                created,
                cancellationToken)
            .ConfigureAwait(false);

        // The font fields shipped as plain text boxes, where an editor had to type "google:inter": re-point
        // them at the picker. Both store text, so every theme keeps the font id it already has.
        foreach (string alias in NativeThemeProperties.All
                     .Where(p => p.Kind == NativeThemeValueKind.Font)
                     .Select(p => p.Alias))
        {
            await RepointPropertyAsync(
                    SiteBuilderAliases.ThemeDocumentTypeKey,
                    alias,
                    fontPicker,
                    [dts.TextBox.Key],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // Schema v56: the page background moved to a data type of its own so that only it offers the words
        // white / warm / cool / tinted. Both store the same plain string, so a theme keeps the value it has.
        await RepointPropertyAsync(
                SiteBuilderAliases.ThemeDocumentTypeKey,
                "colorBackground",
                pageBackground,
                [ThemeChoiceSets.ColorKey],
                created,
                cancellationToken)
            .ConfigureAwait(false);

        Dictionary<string, string> tabNames = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.Name, StringComparer.Ordinal);
        Dictionary<string, int> tabOrder = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.SortOrder, StringComparer.Ordinal);

        // ApplyProperties orders the tabs by the first appearance of their alias, so the declared tab order has
        // to drive the order of the definitions: sorting here is what makes Tabs' SortOrder mean anything.
        return NativeThemeProperties.All
            .OrderBy(p => tabOrder[p.Tab])
            .ThenBy(p => p.SortOrder)
            .Select(p => Prop(
                p.Alias,
                p.Label,
                DataTypeFor(
                    p, dts, color, pageBackground, choices, preset, sectionStyles, buttonStyles,
                    buttonStylePicker, fontPicker, fontFiles, fontLibrary, typography, angle, palette, fontSet, libraries),
                p.Tab,
                tabNames[p.Tab],
                p.SortOrder,
                p.Description) with
            {
                // Custom CSS and JavaScript need the full panel width.
                LabelOnTop = IsLongText(p),
            })
            .ToArray();
    }

    /// <summary>
    /// THEME-R04: the element type of one button style and the Block List that holds the theme's registry. Like
    /// the section styles, a style's identity is the Block List entry's own key, so renaming or reordering never
    /// changes what a button already referencing it renders.
    /// </summary>
    private async Task<IDataType> EnsureButtonStyleCollectionAsync(
        StarterKitDataTypeSet dts,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType color,
        IDataType angle,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                SiteBuilderAliases.ThemeButtonStyleKey,
                SiteBuilderAliases.ThemeButtonStyle,
                "Button Style",
                "A named look a button can take. Leave a field empty to follow the Base Button and the theme's "
                + "own button settings.",
                "icon-tab",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(
                        SiteBuilderAliases.ButtonStyleName, "Name", dts.TextBox, "style", "Style", 0,
                        "What editors see when they pick this style, e.g. \"Call to action\"."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleBase, "Base", choices["button-style-base"],
                        "style", "Style", 10,
                        "Solid fills the button, outline draws its edge, ghost shows on hover, link reads as text."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleScheme, "Colours", choices["button-style-scheme"],
                        "style", "Style", 20,
                        "Colour scheme the button paints with, in every state."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleShape, "Corners", choices["button-corners"],
                        "style", "Style", 30, "Corner shape. Empty follows the theme's button corners."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleSize, "Padding", choices["button-style-size"],
                        "style", "Style", 40, "Space inside the button. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleCase, "Label case", choices["text-case"],
                        "style", "Style", 50, "Empty follows the theme's button text case."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleWeight, "Label weight", choices["text-weight"],
                        "style", "Style", 60, "Empty follows the theme's body weight."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleBorderWidth, "Border width", choices["border-width"],
                        "style", "Style", 70, "Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleFont, "Label font", choices["button-style-font"],
                        "style", "Style", 80,
                        "Which of the theme's two fonts the label uses. Empty keeps the page's font."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleLetterSpacing, "Label letter spacing",
                        choices["button-style-tracking"],
                        "style", "Style", 90, "Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleIconSize, "Icon size", choices["button-style-icon-size"],
                        "style", "Style", 100, "Size of an icon next to the label. Empty keeps the shipped size."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleIconGap, "Icon spacing", choices["button-style-icon-gap"],
                        "style", "Style", 110, "Space between the icon and the label. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleMobileSize, "Padding on mobile",
                        choices["button-style-size"],
                        "mobile", "Mobile", 0, "Empty keeps the padding the style already has."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleMobileWidth, "Width on mobile",
                        choices["button-style-mobile-width"],
                        "mobile", "Mobile", 10,
                        "Full makes the button span the width of its container on a small screen."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleBackgroundColor, "Fill", color,
                        "ink", "Colours", 0,
                        "Empty derives the fill from the kind and colour scheme, as it always has."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleTextColor, "Label colour", color,
                        "ink", "Colours", 10, "Empty derives the label colour from the colour scheme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleBorderColor, "Border colour", color,
                        "ink", "Colours", 20, "Empty derives the border colour from the colour scheme."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverBackgroundColor,
                        "Fill on hover, focus and press", color,
                        "ink", "Colours", 30, "One value for all three states, so they cannot disagree."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverTextColor,
                        "Label on hover, focus and press", color,
                        "ink", "Colours", 40, "One value for all three states, so they cannot disagree."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverBorderColor,
                        "Border on hover, focus and press", color,
                        "ink", "Colours", 50, "One value for all three states, so they cannot disagree."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverEffect,
                        "Movement on hover and focus", choices["button-style-hover-effect"],
                        "ink", "Colours", 60,
                        "What the button does under the pointer, beside changing colour. Dropped for anyone "
                        + "whose system asks for less motion."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleGradientFrom, "Gradient from", color,
                        "gradient", "Gradient", 0,
                        "A gradient fill instead of the flat one. Both ends must be set, or the button keeps "
                        + "its flat fill."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleGradientTo, "Gradient to", color,
                        "gradient", "Gradient", 10, "The other end of the fill."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleGradientAngle, "Gradient angle", angle,
                        "gradient", "Gradient", 20,
                        "Turn the dial, which draws the direction it is setting. Empty follows 135, a diagonal "
                        + "from the top left."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverGradientFrom,
                        "Gradient from, on hover", color,
                        "gradient", "Gradient", 30, "Also used on keyboard focus and while pressed."),
                    Prop(
                        SiteBuilderAliases.ButtonStyleHoverGradientTo,
                        "Gradient to, on hover", color,
                        "gradient", "Gradient", 40, "Also used on keyboard focus and while pressed."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        return await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.ThemeButtonStylesDataTypeKey,
                "UMBFY - Theme Button Styles",
                SiteBuilderAliases.ThemeButtonStyleKey,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken,
                blockLabel: BlockLabel(SiteBuilderAliases.ButtonStyleName),
                maxBlocks: ButtonStyleCatalog.MaxCustom)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// THEME-R05: the element type of one section style and the Block List that holds the theme's registry.
    /// A style's identity is the Block List entry's own key, so renaming a style or reordering the list never
    /// changes what a page already referencing it renders.
    /// </summary>
    private async Task<IDataType> EnsureSectionStyleCollectionAsync(
        StarterKitDataTypeSet dts,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType color,
        IDataType angle,
        IDataType buttonStylePicker,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                SiteBuilderAliases.ThemeSectionStyleKey,
                SiteBuilderAliases.ThemeSectionStyle,
                "Section Style",
                "A named band a component can sit in. Leave a field empty to inherit the Base Content Section.",
                "icon-layout",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(
                        SiteBuilderAliases.SectionStyleName, "Name", dts.TextBox, "style", "Style", 0,
                        "What editors see when they pick this style, e.g. \"Dark band\"."),
                    Prop(
                        SiteBuilderAliases.SectionStyleScheme, "Colours", choices["section-style-scheme"],
                        "style", "Style", 10,
                        "Colour scheme painted behind the section. Empty keeps the page background."),
                    Prop(
                        SiteBuilderAliases.SectionStyleGradientFrom, "Gradient from",
                        choices["section-style-scheme"], "style", "Style", 11,
                        "Start of a gradient background. Set both ends to paint a gradient instead of the flat "
                        + "colour scheme; leave either empty for no gradient."),
                    Prop(
                        SiteBuilderAliases.SectionStyleGradientTo, "Gradient to",
                        choices["section-style-scheme"], "style", "Style", 12,
                        "End of the gradient."),
                    Prop(
                        SiteBuilderAliases.SectionStyleGradientAngle, "Gradient angle",
                        angle, "style", "Style", 13,
                        "Turn the dial, which draws the direction it is setting. Empty follows 135, a diagonal."),
                    Prop(
                        SiteBuilderAliases.SectionStyleGradientType, "Gradient shape",
                        choices["gradient-type"], "style", "Style", 14,
                        "Linear blends in a straight line at the angle; Radial spreads from the centre; Angular "
                        + "turns round the centre, starting at the angle. Empty is linear."),
                    Prop(
                        SiteBuilderAliases.SectionStylePadding, "Padding", choices["section-style-padding"],
                        "style", "Style", 20, "Vertical space inside the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleBorder, "Frame", choices["border-width"],
                        "style", "Style", 30, "Border drawn around the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleRadius, "Corners", choices["section-style-corners"],
                        "style", "Style", 40, "Corner radius of the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleShadow, "Shadow", choices["section-style-shadow"],
                        "style", "Style", 50, "Elevation under the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleAlign, "Text alignment", choices["align"],
                        "style", "Style", 60,
                        "Alignment inside the band. A block's own alignment still wins."),
                    Prop(
                        SiteBuilderAliases.SectionStyleGap, "Inner spacing", choices["section-style-gap"],
                        "style", "Style", 70,
                        "Space between a heading, its text and its buttons. Empty follows the theme; None means "
                        + "no space at all."),
                    Prop(
                        SiteBuilderAliases.SectionStyleEyebrowPosition, "Eyebrow position",
                        choices["section-style-eyebrow"], "style", "Style", 80,
                        "Where the small label sits: above the heading, or below it."),
                    Prop(
                        SiteBuilderAliases.SectionStyleEyebrowLine, "Eyebrow rule",
                        choices["section-style-eyebrow-line"], "style", "Style", 90,
                        "A short decorative rule above or below the eyebrow."),
                    Prop(
                        SiteBuilderAliases.SectionStyleButtons, "Buttons", buttonStylePicker,
                        "style", "Style", 100,
                        "The button style this band's own buttons use. A button that already carries a style of "
                        + "its own keeps it."),
                    Prop(
                        SiteBuilderAliases.SectionStyleMobilePadding, "Padding on mobile",
                        choices["section-style-padding"],
                        "mobile", "Mobile", 0,
                        "Vertical space inside the band on a small screen. Empty follows the padding above and "
                        + "the theme's own mobile reduction."),
                    Prop(
                        SiteBuilderAliases.SectionStyleMobileAlign, "Text alignment on mobile", choices["align"],
                        "mobile", "Mobile", 10,
                        "Alignment on a small screen. A block's own alignment still wins."),
                    Prop(
                        SiteBuilderAliases.SectionStyleHeadingColor, "Heading colour", color,
                        "ink", "Colours", 0,
                        "Empty inherits the Base Content Section, then the band's colour scheme."),
                    Prop(
                        SiteBuilderAliases.SectionStyleTextColor, "Text colour", color,
                        "ink", "Colours", 10, "Body text inside the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleMutedColor, "Muted text colour", color,
                        "ink", "Colours", 20, "Descriptions, captions and secondary copy."),
                    Prop(
                        SiteBuilderAliases.SectionStyleEyebrowColor, "Eyebrow colour", color,
                        "ink", "Colours", 30, "The small label above a heading."),
                    Prop(
                        SiteBuilderAliases.SectionStyleLinkColor, "Link colour", color,
                        "ink", "Colours", 40, "Links inside the band."),
                    Prop(
                        SiteBuilderAliases.SectionStyleLinkHoverColor, "Link hover and focus colour", color,
                        "ink", "Colours", 50,
                        "Used for both hover and keyboard focus, so the two never disagree."),
                    Prop(
                        SiteBuilderAliases.SectionStyleMarkerColor, "List marker colour", color,
                        "ink", "Colours", 60, "Bullets and numbers. Empty uses the text colour."),
                    Prop(
                        SiteBuilderAliases.SectionStyleBorderColor, "Border colour", color,
                        "ink", "Colours", 70,
                        "Borders and rules inside the band, including its own frame."),
                    Prop(
                        SiteBuilderAliases.SectionStyleHighlightColor, "Highlight background", color,
                        "ink", "Colours", 80,
                        "Behind highlighted text inside the band. Empty leaves the browser's own highlight."),
                    Prop(
                        SiteBuilderAliases.SectionStyleHighlightTextColor, "Highlight text colour", color,
                        "ink", "Colours", 90, "The text sitting on the highlight."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IDataType collection = await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.ThemeSectionStylesDataTypeKey,
                "UMBFY - Theme Section Styles",
                SiteBuilderAliases.ThemeSectionStyleKey,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken,
                blockLabel: BlockLabel(SiteBuilderAliases.SectionStyleName),
                maxBlocks: SectionStyleCatalog.MaxCustom)
            .ConfigureAwait(false);

        return collection;
    }

    /// <summary>
    /// Puts the Theme's tabs in the order <see cref="NativeThemeProperties.Tabs"/> declares. The installer adds
    /// a property group the first time it sees one, which lands it after the groups already there: on an
    /// upgraded site a tab added later (Sections, added after Advanced had shipped) would otherwise sit at the
    /// end rather than in its declared place. Only the package's own tabs are touched, and only their sort
    /// order; a tab a site added keeps its position. Idempotent.
    /// </summary>
    /// <summary>
    /// 0.105: groups the Fonts tab the way an editor works through it (<see cref="NativeThemeProperties.FontsGroups"/>):
    /// the fonts first, then body text, headings, heading styles and text details. The fields shipped loose on
    /// the tab; they are moved into the groups with their values, and nothing is removed.
    /// </summary>
    private async Task ArrangeThemeGroupsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // 0.105: a group an earlier layout used and the arrangement emptied (Fonts › Headings, Fonts › Text details)
        // goes too; RemoveEmptyTabs removes only containers with no field, so no value is touched.
        if (_contentTypes.Get(SiteBuilderAliases.ThemeDocumentTypeKey) is { } theme
            && (ArrangeFontsTab(theme)
                | ArrangeTabGroups(theme, NativeThemeProperties.AdvancedTab, NativeThemeProperties.AdvancedGroups)
                | RemoveEmptyTabs(theme)
                | RenameFontLibrary(theme)))
        {
            await _contentTypes.UpdateAsync(theme, Constants.Security.SuperUserKey).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 0.105: the Font library is now "Your fonts", the one place to add a font of the site's own, and the font
    /// pickers name it so. Renamed only while it still carries the package's earlier name; a site's own wins.
    /// </summary>
    internal static bool RenameFontLibrary(IContentType theme)
    {
        if (theme.PropertyTypes.FirstOrDefault(p => p.Alias == SiteBuilderAliases.ThemeFonts) is not { } library
            || !string.Equals(library.Name, "Font library", StringComparison.Ordinal))
        {
            return false;
        }

        library.Name = "Your fonts";
        return true;
    }

    /// <summary>Puts each Fonts field in its group, in order. True when anything changed.</summary>
    internal static bool ArrangeFontsTab(IContentType theme) =>
        ArrangeTabGroups(theme, NativeThemeProperties.FontsTab, NativeThemeProperties.FontsGroups);

    /// <summary>
    /// Puts each of a tab's declared fields in its group, in order, creating the groups inside the tab and moving
    /// a field from wherever an earlier schema left it (0.105: the colour values moved from Colours to Advanced).
    /// True when anything changed.
    /// </summary>
    internal static bool ArrangeTabGroups(
        IContentType theme, string tab, IReadOnlyList<(string Alias, string Name, int SortOrder)> groups)
    {
        if (!theme.PropertyGroups.Any(g => string.Equals(g.Alias, tab, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        bool dirty = false;
        foreach ((string alias, string name, int sortOrder) in groups)
        {
            NativeThemeProperty[] fields = NativeThemeProperties.All
                .Where(p => p.Tab == tab && p.Group == alias && theme.PropertyTypeExists(p.Alias))
                .ToArray();
            if (fields.Length == 0)
            {
                continue;
            }

            string groupAlias = tab + "/" + alias;
            PropertyGroup? group = FindThemeGroup(theme, groupAlias);
            if (group is null)
            {
                theme.AddPropertyGroup(groupAlias, name);
                group = FindThemeGroup(theme, groupAlias)!;
                dirty = true;
            }

            if (group.Type != PropertyGroupType.Group || group.Name != name || group.SortOrder != sortOrder)
            {
                group.Type = PropertyGroupType.Group;
                group.Name = name;
                group.SortOrder = sortOrder;
                dirty = true;
            }

            foreach (NativeThemeProperty field in fields)
            {
                bool inGroup = group.PropertyTypes?.Any(t => string.Equals(t.Alias, field.Alias, StringComparison.OrdinalIgnoreCase)) == true;
                if (!inGroup && theme.MovePropertyType(field.Alias, groupAlias))
                {
                    dirty = true;
                }

                IPropertyType type = theme.PropertyTypes.First(t => string.Equals(t.Alias, field.Alias, StringComparison.OrdinalIgnoreCase));
                if (type.SortOrder != field.SortOrder)
                {
                    type.SortOrder = field.SortOrder;
                    dirty = true;
                }
            }
        }

        return dirty;
    }

    private static PropertyGroup? FindThemeGroup(IContentType theme, string alias) =>
        theme.PropertyGroups.FirstOrDefault(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));

    private async Task EnsureNativeThemeTabOrderAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(SiteBuilderAliases.ThemeDocumentTypeKey) is not { } theme)
        {
            return;
        }

        Dictionary<string, int> declared = NativeThemeProperties.Tabs
            .ToDictionary(t => t.Alias, t => t.SortOrder, StringComparer.OrdinalIgnoreCase);

        bool changed = false;
        foreach (PropertyGroup group in theme.PropertyGroups)
        {
            if (group.Alias is { } alias
                && declared.TryGetValue(alias, out int sortOrder)
                && group.SortOrder != sortOrder)
            {
                group.SortOrder = sortOrder;
                changed = true;
            }
        }

        if (changed)
        {
            await _contentTypes.UpdateAsync(theme, Constants.Security.SuperUserKey).ConfigureAwait(false);
        }
    }

    /// <summary>Display name of the Advanced tab, where the derived snapshot lives.</summary>
    private static string AdvancedTabName =>
        NativeThemeProperties.Tabs.First(t => t.Alias == NativeThemeProperties.AdvancedTab).Name;

    /// <summary>
    /// V1 issue #434: the Media-library files of a font of the site's own. A core media picker, so an editor
    /// uploads the file once in Media and picks it here; the save handler resolves the selection to the URLs
    /// the theme stores and refuses anything that is not a .woff2/.woff.
    /// </summary>
    private Task<IDataType> EnsureFontFilesPickerAsync(
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            ThemeChoiceSets.FontFilesKey,
            ThemeChoiceSets.FontFilesName,
            Constants.PropertyEditors.Aliases.MediaPicker3,
            StarterKitDataTypeCatalog.MediaPickerUiAlias,
            SchemaFolderCatalog.DtThemeAppearanceKey,
            ValueStorageType.Ntext,
            new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["multiple"] = true,
                ["validationLimit"] = new Dictionary<string, object>(StringComparer.Ordinal) { ["min"] = 0, ["max"] = 8 },
            },
            created,
            skipped,
            cancellationToken);

    private static bool IsLongText(NativeThemeProperty property) =>
        property.Kind == NativeThemeValueKind.Text && property.RecipePath is "CustomCss" or "CustomJs";

    /// <summary>
    /// V1 issue #434: the element type of one font in the theme's Font Library and the Block List that holds
    /// the library. A font's identity is the Block List entry's own key, so renaming or reordering the library
    /// never changes the face text already using it renders in.
    /// </summary>
    private async Task<IDataType> EnsureFontLibraryCollectionAsync(
        StarterKitDataTypeSet dts,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType fontPicker,
        IDataType fontFiles,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                SiteBuilderAliases.ThemeFontKey,
                SiteBuilderAliases.ThemeFont,
                "Theme Font",
                "One family in one style and weight. Add an entry per cut the site needs, e.g. regular, italic "
                + "and bold of the same family.",
                "icon-font",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(
                        SiteBuilderAliases.FontEntrySource, "Source", choices["font-source"],
                        "font", "Font", 0,
                        "System downloads nothing and is the fastest; Google covers most designs; custom serves "
                        + "files you upload to the Media library."),
                    Prop(
                        SiteBuilderAliases.FontEntryFamily, "Family", fontPicker,
                        "font", "Font", 10,
                        "The family, drawn in itself. Leave it alone when the source is custom."),
                    Prop(
                        SiteBuilderAliases.FontEntryStyle, "Style", choices["font-style"],
                        "font", "Font", 20, "Upright or italic."),
                    Prop(
                        SiteBuilderAliases.FontEntryWeight, "Weight", choices["font-weight"],
                        "font", "Font", 30,
                        "400 is regular and 700 is bold. A Google Font is fetched in the weight chosen here."),
                    Prop(
                        SiteBuilderAliases.FontEntryName, "Label", dts.TextBox,
                        "font", "Font", 40,
                        "What this entry is called in font lists. Empty reads as the family, style and weight."),
                    Prop(
                        SiteBuilderAliases.FontEntryCustomName, "Your font's name", dts.TextBox,
                        "custom", "Your own font", 0,
                        "The family name written into the site's CSS, e.g. \"Brand Sans\". Needed when the "
                        + "source is custom."),
                    Prop(
                        SiteBuilderAliases.FontEntryCustomStack, "Fallback stack", choices["font-stack"],
                        "custom", "Your own font", 10,
                        "What the browser draws with while your font loads, and if it never does."),
                    Prop(
                        SiteBuilderAliases.FontEntryCustomFiles, "Font files", fontFiles,
                        "custom", "Your own font", 20,
                        "The .woff2 or .woff files of this cut, from the Media library. Anything else is "
                        + "ignored rather than served."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        return await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.ThemeFontsDataTypeKey,
                "UMBFY - Theme Font Library",
                SiteBuilderAliases.ThemeFontKey,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken,
                blockLabel: BlockLabel(SiteBuilderAliases.FontEntryName),
                maxBlocks: ThemeEngine.Designer.StyleRegistry.SoftMaxStyles)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// V1 issue #434: the element type of one typography row and the Block List that holds them. A row's
    /// identity is the role it names rather than the entry's key: nothing else references a row, and two rows
    /// for one role could only contradict each other, so the recipe keeps the first.
    /// </summary>
    private async Task<IDataType> EnsureTypographyCollectionAsync(
        StarterKitDataTypeSet dts,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType fontRef,
        IDataType color,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        await EnsureElementAsync(
                SiteBuilderAliases.ThemeTypographyRoleKey,
                SiteBuilderAliases.ThemeTypographyRole,
                "Theme Typography",
                "One role set by hand. Every field is optional: an empty one follows the theme's own type "
                + "settings, so a row only changes what it fills in.",
                "icon-font",
                SchemaFolderCatalog.DocSharedItemsKey,
                [
                    Prop(
                        SiteBuilderAliases.TypeRoleName, "Role", choices["type-role"],
                        "role", "Role", 0,
                        "Which text this row sets: a heading level, body text, a caption, an eyebrow or a "
                        + "button label."),
                    Prop(
                        SiteBuilderAliases.TypeRoleFont, "Font", fontRef,
                        "role", "Role", 10,
                        "One of the fonts in this theme's library. Empty keeps the font the role already uses."),
                    Prop(
                        SiteBuilderAliases.TypeRoleLineHeight, "Line height (%)", dts.Integer,
                        "role", "Role", 20,
                        "Height of a line as a percentage of the font size, 80 to 250. 150 is comfortable for "
                        + "body text, 120 for headings. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleLetterSpacing, "Letter spacing (px)", dts.Decimal,
                        "role", "Role", 30,
                        "Space added between letters, -5 to 20, decimals allowed. Large headings usually want a "
                        + "small negative value. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleTransform, "Letter case", choices["type-transform"],
                        "role", "Role", 40, "Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleWeight, "Weight", choices["font-weight"],
                        "role", "Role", 50, "How heavy the text is. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleColor, "Colour", color,
                        "role", "Role", 60,
                        "Text colour on the page. In a band with colours of its own (a colour scheme, a dark or "
                        + "image background, a section style) the band's colour stays, so text there is readable. "
                        + "Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleSizeMobile, "Size on mobile (px)", dts.Integer,
                        "sizes", "Size by screen", 0,
                        "The size this role starts at, on the smallest screen. Empty follows the theme."),
                    Prop(
                        SiteBuilderAliases.TypeRoleSizeTablet, "Size on tablet (px)", dts.Integer,
                        "sizes", "Size by screen", 10,
                        "From the tablet breakpoint up. Empty keeps the size below it."),
                    Prop(
                        SiteBuilderAliases.TypeRoleSizeDesktop, "Size on desktop (px)", dts.Integer,
                        "sizes", "Size by screen", 20,
                        "From the desktop breakpoint up. Empty keeps the size below it."),
                    Prop(
                        SiteBuilderAliases.TypeRoleSizeWide, "Size on a wide screen (px)", dts.Integer,
                        "sizes", "Size by screen", 30,
                        "From the widest breakpoint up. Empty keeps the size below it."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        return await _dataTypes.EnsureBlockListAsync(
                SiteBuilderAliases.ThemeTypographyDataTypeKey,
                "UMBFY - Theme Typography",
                SiteBuilderAliases.ThemeTypographyRoleKey,
                SchemaFolderCatalog.DtThemeAppearanceKey,
                created,
                skipped,
                cancellationToken,
                blockLabel: BlockLabel(SiteBuilderAliases.TypeRoleName),
                maxBlocks: TypographyRoles.All.Count)
            .ConfigureAwait(false);
    }

    private static IDataType DataTypeFor(
        NativeThemeProperty property,
        StarterKitDataTypeSet dts,
        IDataType color,
        IDataType pageBackground,
        IReadOnlyDictionary<string, IDataType> choices,
        IDataType preset,
        IDataType sectionStyles,
        IDataType buttonStyles,
        IDataType buttonStylePicker,
        IDataType fontPicker,
        IDataType fontFiles,
        IDataType fontLibrary,
        IDataType typography,
        IDataType angle,
        IDataType palette,
        IDataType fontSet,
        IReadOnlyDictionary<string, IDataType> libraries) =>
        property.Kind switch
        {
            NativeThemeValueKind.StyleId => buttonStylePicker,
            NativeThemeValueKind.Font => fontPicker,
            NativeThemeValueKind.MediaFiles => fontFiles,
            NativeThemeValueKind.Preset => preset,
            NativeThemeValueKind.Collection => property.Alias switch
            {
                SiteBuilderAliases.ThemeButtonStyles => buttonStyles,
                SiteBuilderAliases.ThemeFonts => fontLibrary,
                SiteBuilderAliases.ThemeTypography => typography,
                _ => sectionStyles,
            },
            NativeThemeValueKind.Color =>
                string.Equals(property.Alias, "colorBackground", StringComparison.Ordinal)
                    ? pageBackground
                    : color,
            NativeThemeValueKind.Integer => dts.Integer,
            NativeThemeValueKind.Angle => angle,
            NativeThemeValueKind.Palette => palette,
            NativeThemeValueKind.FontSet => fontSet,
            NativeThemeValueKind.Library => libraries[property.Alias],
            NativeThemeValueKind.Boolean => dts.TrueFalse,
            NativeThemeValueKind.Choice => choices[
                property.ChoiceSetId
                ?? throw new InvalidOperationException($"'{property.Alias}' is a choice without a choice set.")],
            NativeThemeValueKind.Text => IsLongText(property) ? dts.TextArea : dts.TextBox,
            _ => throw new InvalidOperationException($"Unsupported value kind for '{property.Alias}'."),
        };

    /// <summary>
    /// Moves the derived recipe snapshot out of its own "Design" tab onto Advanced, after the native properties.
    /// The property, its alias, its data type and its stored JSON are untouched, so every reader and theme
    /// import/export keep working, and a package rollback still finds data the previous editor understands.
    /// Idempotent: once the snapshot sits on Advanced in its place, this does nothing.
    /// </summary>
    private async Task MoveRecipeSnapshotToAdvancedAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(SiteBuilderAliases.ThemeDocumentTypeKey) is not { } theme)
        {
            return;
        }

        if (theme.PropertyTypes.FirstOrDefault(p => p.Alias == SiteBuilderAliases.ThemeDesign) is not { } snapshot)
        {
            return;
        }

        string advancedTab = NativeThemeProperties.AdvancedTab;
        PropertyGroup? advanced = theme.PropertyGroups
            .FirstOrDefault(g => string.Equals(g.Alias, advancedTab, StringComparison.OrdinalIgnoreCase));
        if (advanced is null)
        {
            // The native tabs are not installed yet; nothing to move onto.
            return;
        }

        bool alreadyOnAdvanced = advanced.PropertyTypes?.Any(p => p.Alias == snapshot.Alias) == true;
        if (alreadyOnAdvanced && snapshot.SortOrder == SnapshotSortOrder && snapshot.Name == SnapshotName)
        {
            // 0.105: the move left the snapshot's old "Design" tab behind, empty, as the theme's first tab.
            if (RemoveEmptyTabs(theme))
            {
                await _contentTypes.UpdateAsync(theme, Constants.Security.SuperUserKey).ConfigureAwait(false);
            }

            return;
        }

        if (alreadyOnAdvanced)
        {
            snapshot.Name = SnapshotName;
            snapshot.Description = SnapshotDescription;
            snapshot.SortOrder = SnapshotSortOrder;
        }
        else
        {
            var moved = (PropertyType)snapshot.DeepClone();
            moved.Name = SnapshotName;
            moved.Description = SnapshotDescription;
            moved.SortOrder = SnapshotSortOrder;

            theme.RemovePropertyType(snapshot.Alias);
            theme.AddPropertyType(moved, advancedTab, advanced.Name ?? "Advanced");
        }

        RemoveEmptyTabs(theme);
        await _contentTypes.UpdateAsync(theme, Constants.Security.SuperUserKey).ConfigureAwait(false);
    }

    /// <summary>
    /// Removes the theme's tabs and groups that hold no field and no group (0.105). Only empty containers go, so
    /// no field and no value is touched.
    /// </summary>
    internal static bool RemoveEmptyTabs(IContentType theme)
    {
        PropertyGroup[] empty = theme.PropertyGroups
            .Where(g => (g.PropertyTypes?.Count ?? 0) == 0 &&
                !theme.PropertyGroups.Any(child => child.Alias.StartsWith(g.Alias + "/", StringComparison.OrdinalIgnoreCase)))
            .ToArray();
        foreach (PropertyGroup group in empty)
        {
            theme.RemovePropertyGroup(group.Alias);
        }

        return empty.Length > 0;
    }
    /// <summary>
    /// A block's label in the shape Umbraco 18's backoffice renders. UFM takes `{=alias}`; the AngularJS
    /// backoffice took `{{alias}}`, and that spelling is printed verbatim in the panel's title instead of
    /// the block's name, so every block list showed a raw token where an editor expected a name.
    /// </summary>
    private static string BlockLabel(string alias) => "{=" + alias + "}";

    /// <summary>
    /// The data type behind a gradient's direction: Umbraco.Integer drawn by the package's angle dial. Shared,
    /// because the upgrade that moves an existing site's angle fields onto the dial needs the same data type
    /// the fresh install provisions.
    /// </summary>
    private Task<IDataType> EnsureGradientAngleDataTypeAsync(
        List<string> created, List<string> skipped, CancellationToken cancellationToken) =>
        _siteDataTypes.EnsureConfiguredEditorAsync(
            SiteBuilderAliases.GradientAngleDataTypeKey,
            "UMBFY - Gradient Angle",
            Constants.PropertyEditors.Aliases.Integer,
            PropertyEditorCatalog.AngleDial,
            SchemaFolderCatalog.DtThemeAppearanceKey,
            ValueStorageType.Integer,
            new Dictionary<string, object> { ["min"] = 0, ["max"] = 360, ["step"] = 5, ["default"] = 135 },
            created,
            skipped,
            cancellationToken);

}
