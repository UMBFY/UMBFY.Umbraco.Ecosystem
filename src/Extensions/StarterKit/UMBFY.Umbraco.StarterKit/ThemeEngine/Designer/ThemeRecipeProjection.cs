using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>
/// Projects the Theme node's native properties onto a <see cref="ThemeRecipe"/>, and back (ADR-0020).
/// <para>
/// Native properties are the authoritative persisted values; the recipe is the canonical compiled contract that
/// <see cref="ThemeRecipeBuilder"/> and the CSS pipeline consume. This type is the only writer of the derived
/// <c>design</c> snapshot.
/// </para>
/// <para>
/// Pure: no I/O, no Umbraco dependency, no clock. Values come in as strings keyed by property alias, exactly as
/// Umbraco stores them, so the projection is unit-testable field by field and deterministic — the same native
/// values always give the same recipe, therefore the same JSON and the same CSS hash.
/// </para>
/// <para>
/// Value semantics, in full (one case per row — an empty native value is not the same as a missing one):
/// <list type="table">
/// <item><term>alias absent from the values</term><description>the property does not exist on
/// this node: not installed yet, or an older document type. Unmigrated, so the value falls back to
/// <c>previous</c>.</description></item>
/// <item><term>alias present, value empty or white space, on a theme whose native properties hold nothing at
/// all</term><description>also unmigrated — the properties exist but no value has ever been written to them (the
/// backfill has not run, or failed for this theme). Falls back to <c>previous</c> so an upgrade never resets a
/// theme to defaults.</description></item>
/// <item><term>alias present, value empty or white space, on a theme that holds at least one native
/// value</term><description>an explicit clear: the editor emptied the field. The recipe value becomes unset, so
/// the theme falls back to the package default — it does <b>not</b> keep what <c>previous</c> had. This is what
/// lets Custom CSS, Custom JavaScript, a colour or a font be removed again.</description></item>
/// <item><term>alias present with <c>"none"</c>, <c>"0"</c>, <c>"off"</c> or any other
/// text</term><description>a value, not emptiness: <c>none</c> and zero are real choices and are carried into
/// the recipe as written.</description></item>
/// <item><term>alias present with text a number or toggle cannot read</term><description>kept as
/// <c>previous</c>: a corrupt or hand-edited value never silently clears a setting or turns it off.</description>
/// </item>
/// </list>
/// </para>
/// <para>
/// Whatever the values say, every part of the recipe that has no native owner — the colour schemes, text styles,
/// button styles and section styles collections, header and footer appearance, token overrides and panel locks —
/// is carried forward from <c>previous</c> untouched, so nothing is lost before those parts get native owners.
/// </para>
/// </summary>
public static class ThemeRecipeProjection
{
    /// <summary>
    /// Builds the recipe a theme compiles from.
    /// </summary>
    /// <param name="values">Native property values by alias, as stored. Missing or empty means "not set".</param>
    /// <param name="previous">
    /// The recipe currently stored on the node, or null for a new theme. Supplies values for properties that are
    /// not set and carries forward every part of the recipe without a native owner.
    /// </param>
    /// <returns>A normalised recipe: every value clamped to its supported range, unsafe input dropped.</returns>
    public static ThemeRecipe Project(IReadOnlyDictionary<string, string?> values, ThemeRecipe? previous)
    {
        ArgumentNullException.ThrowIfNull(values);

        NativeValues native = new(UnwrapChoices(values));
        ThemeRecipe prior = previous ?? new ThemeRecipe();

        // A property the recipe declares non-nullable has a package default; clearing it returns to that
        // default rather than to what the stored recipe happened to hold.
        ThemeRecipe fresh = new();
        RecipeColors freshColors = new();
        RecipeFonts freshFonts = new();
        RecipeFont freshFont = new();
        RecipeType freshType = new();
        RecipeShape freshShape = new();
        RecipeLayout freshLayout = new();
        RecipeLogo freshLogo = new();
        RecipeColors priorColors = prior.Colors ?? new RecipeColors();
        RecipeFonts priorFonts = prior.Fonts ?? new RecipeFonts();
        RecipeFont priorHeadingFont = priorFonts.Heading ?? new RecipeFont();
        RecipeFont priorBodyFont = priorFonts.Body ?? new RecipeFont();
        RecipeType priorType = prior.Type ?? new RecipeType();
        RecipeShape priorShape = prior.Shape ?? new RecipeShape();
        RecipeLayout priorLayout = prior.Layout ?? new RecipeLayout();
        RecipeSpacing priorSpacing = prior.Spacing ?? new RecipeSpacing();
        RecipeMotion priorMotion = prior.Motion ?? new RecipeMotion();
        RecipeLogo priorLogo = prior.Logo ?? new RecipeLogo();
        RecipeBreakpoints priorBreakpoints = prior.Breakpoints ?? new RecipeBreakpoints();

        return new ThemeRecipe
        {
            // Not owned by a native property: carried forward untouched.
            SchemaVersion = ThemeRecipe.CurrentSchemaVersion,
            Palette = prior.Palette,
            Text = prior.Text,
            Sections = WithBase(Sections(native, prior.Sections), Base(native, prior.Sections)),
            Buttons = WithButtonBase(
                Buttons(native, prior.Buttons, ButtonBase(native, prior.Buttons)),
                ButtonBase(native, prior.Buttons)),
            Header = prior.Header,
            Footer = prior.Footer,
            Overrides = prior.Overrides,
            Locks = prior.Locks,

            BasedOn = native.Text("basedOn", prior.BasedOn),
            DarkMode = native.Text("darkMode", prior.DarkMode, fresh.DarkMode),

            Colors = new RecipeColors
            {
                Primary = native.Text("colorPrimary", priorColors.Primary, freshColors.Primary),
                PrimaryHover = native.Text("colorPrimaryHover", priorColors.PrimaryHover),
                Secondary = native.Text("colorSecondary", priorColors.Secondary),
                Accent = native.Text("colorAccent", priorColors.Accent),
                Background = native.Text("colorBackground", priorColors.Background, freshColors.Background),
                Text = native.Text("colorText", priorColors.Text),
                Heading = native.Text("colorHeading", priorColors.Heading),
                LinkHover = native.Text("colorLinkHover", priorColors.LinkHover),
                Dark = native.Text("colorDark", priorColors.Dark),
            },

            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont
                {
                    Id = native.Text("fontHeadingId", priorHeadingFont.Id, freshFont.Id),
                    Name = native.Text("fontHeadingName", priorHeadingFont.Name),
                    Category = native.Text("fontHeadingCategory", priorHeadingFont.Category),
                    Files = FontFiles(native, "fontHeadingFiles", priorHeadingFont.Files),
                },
                Body = new RecipeFont
                {
                    Id = native.Text("fontBodyId", priorBodyFont.Id, freshFont.Id),
                    Name = native.Text("fontBodyName", priorBodyFont.Name),
                    Category = native.Text("fontBodyCategory", priorBodyFont.Category),
                    Files = FontFiles(native, "fontBodyFiles", priorBodyFont.Files),
                },
                Hosting = native.Text("fontHosting", priorFonts.Hosting, freshFonts.Hosting),
                Library = FontLibrary(native, priorFonts.Library),
            },

            Type = new RecipeType
            {
                BaseSize = native.Integer("typeBaseSize", priorType.BaseSize, freshType.BaseSize),
                Scale = native.Text("typeScale", priorType.Scale, freshType.Scale),
                HeadingWeight = native.Integer("typeHeadingWeight", priorType.HeadingWeight, freshType.HeadingWeight),
                UppercaseHeadings = native.Boolean("typeUppercaseHeadings", priorType.UppercaseHeadings, freshType.UppercaseHeadings),
                LineHeight = native.Text("typeLineHeight", priorType.LineHeight, freshType.LineHeight),
                HeadingLineHeight = native.Text("typeHeadingLineHeight", priorType.HeadingLineHeight),
                HeadingTracking = native.Text("typeHeadingTracking", priorType.HeadingTracking),
                BodyTracking = native.Text("typeBodyTracking", priorType.BodyTracking),
                ParagraphSpacing = native.Text("typeParagraphSpacing", priorType.ParagraphSpacing),
                BodyWeight = native.Text("typeBodyWeight", priorType.BodyWeight),
                StrongWeight = native.Text("typeStrongWeight", priorType.StrongWeight),
                Roles = TypographyRows(native, priorType.Roles),
                ListIndent = native.Text("typeListIndent", priorType.ListIndent),
                ListItemSpace = native.Text("typeListItemSpace", priorType.ListItemSpace),
                TableHeadWeight = native.Text("typeTableHeadWeight", priorType.TableHeadWeight),
                LinkUnderline = native.Text("typeLinkUnderline", priorType.LinkUnderline),
            },

            Shape = new RecipeShape
            {
                Corners = native.Text("shapeCorners", priorShape.Corners, freshShape.Corners),
                Buttons = native.Text("shapeButtons", priorShape.Buttons, freshShape.Buttons),
                ButtonCase = native.Text("shapeButtonCase", priorShape.ButtonCase, freshShape.ButtonCase),
                Shadows = native.Text("shapeShadows", priorShape.Shadows, freshShape.Shadows),
                Cards = native.Text("shapeCards", priorShape.Cards),
                Images = native.Text("shapeImages", priorShape.Images),
                Inputs = native.Text("shapeInputs", priorShape.Inputs),
                Dropdowns = native.Text("shapeDropdowns", priorShape.Dropdowns),
                BorderWidth = native.Text("shapeBorderWidth", priorShape.BorderWidth),
                CardShadow = native.Text("shapeCardShadow", priorShape.CardShadow),
                DropdownShadow = native.Text("shapeDropdownShadow", priorShape.DropdownShadow),
                HeaderShadow = native.Text("shapeHeaderShadow", priorShape.HeaderShadow),
            },

            Layout = new RecipeLayout
            {
                Width = native.Text("layoutWidth", priorLayout.Width, freshLayout.Width),
                Density = native.Text("layoutDensity", priorLayout.Density, freshLayout.Density),
                SectionWidth = native.Text("layoutSectionWidth", priorLayout.SectionWidth),
                HeadingAlign = native.Text("layoutHeadingAlign", priorLayout.HeadingAlign),
            },

            Spacing = new RecipeSpacing
            {
                BaseStep = native.Integer("spacingBase", priorSpacing.BaseStep),
                Unit = native.Text("spacingUnit", priorSpacing.Unit),
                Section = native.Text("spacingSection", priorSpacing.Section),
                Mobile = native.Text("spacingMobile", priorSpacing.Mobile),
                Gutter = native.Text("spacingGutter", priorSpacing.Gutter),
                CardPadding = native.Text("spacingCardPadding", priorSpacing.CardPadding),
                Gap = native.Text("spacingGap", priorSpacing.Gap),
                Rhythm = native.Text("spacingRhythm", priorSpacing.Rhythm),
            },

            Motion = new RecipeMotion
            {
                Speed = native.Text("motionSpeed", priorMotion.Speed),
                Easing = native.Text("motionEasing", priorMotion.Easing),
                HoverLift = native.Text("motionHoverLift", priorMotion.HoverLift),
            },

            Logo = new RecipeLogo
            {
                Size = native.Text("logoSize", priorLogo.Size),
                Height = native.Integer("logoHeight", priorLogo.Height),
                ShowName = native.Boolean("logoShowName", priorLogo.ShowName, freshLogo.ShowName),
            },

            Breakpoints = new RecipeBreakpoints
            {
                Preset = native.Text("breakpointPreset", priorBreakpoints.Preset),
            },

            CustomCss = native.Text("customCss", prior.CustomCss),
            CustomJs = native.Text("customJs", prior.CustomJs),
        }.Normalize();
    }

    /// <summary>
    /// The reverse direction, used once per theme by the upgrade to backfill native properties from the recipe
    /// already stored in <c>design</c>. Returns a value for every alias in
    /// <see cref="NativeThemeProperties.All"/>; an alias whose recipe value is unset maps to null, which the
    /// backfill leaves alone rather than writing as empty.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Flatten(ThemeRecipe recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);

        ThemeRecipe r = recipe.Normalize();
        RecipeColors colors = r.Colors ?? new RecipeColors();
        RecipeFonts fonts = r.Fonts ?? new RecipeFonts();
        RecipeFont headingFont = fonts.Heading ?? new RecipeFont();
        RecipeFont bodyFont = fonts.Body ?? new RecipeFont();
        RecipeType type = r.Type ?? new RecipeType();
        RecipeShape shape = r.Shape ?? new RecipeShape();
        RecipeLayout layout = r.Layout ?? new RecipeLayout();
        RecipeSpacing spacing = r.Spacing ?? new RecipeSpacing();
        RecipeMotion motion = r.Motion ?? new RecipeMotion();
        RecipeLogo logo = r.Logo ?? new RecipeLogo();
        RecipeBreakpoints breakpoints = r.Breakpoints ?? new RecipeBreakpoints();

        // The permanent Base Content Section is stored as the registry's first entry, so the upgrade has to carry
        // it into the native scalars that now own it; the named styles travel as a collection (NativeThemeBackfill).
        RecipeSectionStyle sectionBase = r.Sections?.Styles?.FirstOrDefault(s => s.Id == StyleRegistry.SectionDefaultId)
            ?? new RecipeSectionStyle();
        RecipeButtonStyle buttonBase = r.Buttons?.Styles?.FirstOrDefault(s => s.Id == StyleRegistry.ButtonDefaultId)
            ?? new RecipeButtonStyle { Base = string.Empty, Scheme = string.Empty };

        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["basedOn"] = r.BasedOn,
            ["darkMode"] = r.DarkMode,

            ["colorPrimary"] = colors.Primary,
            ["colorPrimaryHover"] = colors.PrimaryHover,
            ["colorSecondary"] = colors.Secondary,
            ["colorAccent"] = colors.Accent,
            ["colorBackground"] = colors.Background,
            ["colorText"] = colors.Text,
            ["colorHeading"] = colors.Heading,
            ["colorLinkHover"] = colors.LinkHover,
            ["colorDark"] = colors.Dark,

            ["fontHeadingId"] = headingFont.Id,
            ["fontHeadingName"] = headingFont.Name,
            ["fontHeadingCategory"] = headingFont.Category,
            ["fontBodyId"] = bodyFont.Id,
            ["fontBodyName"] = bodyFont.Name,
            ["fontBodyCategory"] = bodyFont.Category,
            ["fontHosting"] = fonts.Hosting,

            ["typeBaseSize"] = Number(type.BaseSize),
            ["typeScale"] = type.Scale,
            ["typeHeadingWeight"] = Number(type.HeadingWeight),
            ["typeUppercaseHeadings"] = Flag(type.UppercaseHeadings),
            ["typeLineHeight"] = type.LineHeight,
            ["typeHeadingLineHeight"] = type.HeadingLineHeight,
            ["typeHeadingTracking"] = type.HeadingTracking,
            ["typeBodyTracking"] = type.BodyTracking,
            ["typeParagraphSpacing"] = type.ParagraphSpacing,
            ["typeBodyWeight"] = type.BodyWeight,
            ["typeStrongWeight"] = type.StrongWeight,
            ["typeListIndent"] = type.ListIndent,
            ["typeListItemSpace"] = type.ListItemSpace,
            ["typeTableHeadWeight"] = type.TableHeadWeight,
            ["typeLinkUnderline"] = type.LinkUnderline,

            ["spacingBase"] = spacing.BaseStep?.ToString(CultureInfo.InvariantCulture),
            ["spacingUnit"] = spacing.Unit,
            ["spacingSection"] = spacing.Section,
            ["spacingMobile"] = spacing.Mobile,
            ["spacingGutter"] = spacing.Gutter,
            ["spacingCardPadding"] = spacing.CardPadding,
            ["spacingGap"] = spacing.Gap,
            ["spacingRhythm"] = spacing.Rhythm,
            ["layoutWidth"] = layout.Width,
            ["layoutDensity"] = layout.Density,
            ["layoutSectionWidth"] = layout.SectionWidth,
            ["layoutHeadingAlign"] = layout.HeadingAlign,

            ["shapeButtons"] = shape.Buttons,
            ["shapeButtonCase"] = shape.ButtonCase,

            ["shapeCorners"] = shape.Corners,
            ["shapeCards"] = shape.Cards,
            ["shapeImages"] = shape.Images,
            ["shapeInputs"] = shape.Inputs,
            ["shapeDropdowns"] = shape.Dropdowns,
            ["shapeBorderWidth"] = shape.BorderWidth,
            ["shapeShadows"] = shape.Shadows,
            ["shapeCardShadow"] = shape.CardShadow,
            ["shapeDropdownShadow"] = shape.DropdownShadow,
            ["shapeHeaderShadow"] = shape.HeaderShadow,
            ["motionSpeed"] = motion.Speed,
            ["motionEasing"] = motion.Easing,
            ["motionHoverLift"] = motion.HoverLift,

            ["breakpointPreset"] = breakpoints.Preset,
            ["logoSize"] = logo.Size,
            ["logoHeight"] = logo.Height is { } px ? Number(px) : null,
            ["logoShowName"] = Flag(logo.ShowName),
            ["buttonBaseBase"] = Set(buttonBase.Base),
            ["buttonBaseScheme"] = Set(buttonBase.Scheme),
            ["buttonBaseShape"] = buttonBase.Shape,
            ["buttonBaseSize"] = buttonBase.Size,
            ["buttonBaseCase"] = buttonBase.Case,
            ["buttonBaseWeight"] = buttonBase.Weight,
            ["buttonBaseBorderWidth"] = buttonBase.BorderWidth,
            ["buttonBaseFont"] = buttonBase.Font,
            ["buttonBaseLetterSpacing"] = buttonBase.LetterSpacing,
            ["buttonBaseIconSize"] = buttonBase.IconSize,
            ["buttonBaseIconGap"] = buttonBase.IconGap,
            ["buttonBaseMobileSize"] = buttonBase.MobileSize,
            ["buttonBaseMobileWidth"] = buttonBase.MobileWidth,
            ["buttonBaseTextColor"] = buttonBase.TextColor,
            ["buttonBaseBackgroundColor"] = buttonBase.BackgroundColor,
            ["buttonBaseBorderColor"] = buttonBase.BorderColor,
            ["buttonBaseHoverTextColor"] = buttonBase.HoverTextColor,
            ["buttonBaseHoverBackgroundColor"] = buttonBase.HoverBackgroundColor,
            ["buttonBaseHoverBorderColor"] = buttonBase.HoverBorderColor,

            ["sectionBaseScheme"] = sectionBase.Scheme,
            ["sectionBaseGradientFrom"] = sectionBase.GradientFrom,
            ["sectionBaseGradientTo"] = sectionBase.GradientTo,
            ["sectionBaseGradientAngle"] = sectionBase.GradientAngle?.ToString(CultureInfo.InvariantCulture),
            ["sectionBaseGradientType"] = sectionBase.GradientType,
            ["sectionBasePadding"] = sectionBase.Padding,
            ["sectionBaseBorder"] = sectionBase.Border,
            ["sectionBaseRadius"] = sectionBase.Radius,
            ["sectionBaseShadow"] = sectionBase.Shadow,
            ["sectionBaseAlign"] = sectionBase.Align,
            ["sectionBaseHeadingColor"] = sectionBase.HeadingColor,
            ["sectionBaseTextColor"] = sectionBase.TextColor,
            ["sectionBaseMutedColor"] = sectionBase.MutedColor,
            ["sectionBaseEyebrowColor"] = sectionBase.EyebrowColor,
            ["sectionBaseLinkColor"] = sectionBase.LinkColor,
            ["sectionBaseLinkHoverColor"] = sectionBase.LinkHoverColor,
            ["sectionBaseMarkerColor"] = sectionBase.MarkerColor,
            ["sectionBaseBorderColor"] = sectionBase.BorderColor,
            ["sectionBaseGap"] = sectionBase.Gap,
            ["sectionBaseEyebrowPosition"] = sectionBase.EyebrowPosition,
            ["sectionBaseEyebrowLine"] = sectionBase.EyebrowLine,
            ["sectionBaseButtons"] = sectionBase.Buttons,
            ["sectionBaseMobilePadding"] = sectionBase.MobilePadding,
            ["sectionBaseMobileAlign"] = sectionBase.MobileAlign,

            ["customCss"] = r.CustomCss,
            ["customJs"] = r.CustomJs,
        };
    }

    /// <summary>
    /// THEME-R05: the Section Style registry, read from the native Block List on the Sections tab. Each entry's
    /// own key is its style id (<see cref="StyleRegistry.SectionIdFor"/>), so a style keeps its identity when it
    /// is renamed or reordered and nothing has to be written back into the editor's content.
    ///
    /// It follows the value semantics of every other native property: an absent or unmigrated value keeps the
    /// stored registry, an emptied collection on a migrated theme clears it, and JSON that will not parse keeps
    /// the stored registry rather than throwing a theme's styles away.
    /// </summary>
    private static RecipeSections? Sections(NativeValues native, RecipeSections? previous)
    {
        if (!native.TryRead(SiteBuilder.SiteBuilderAliases.ThemeSectionStyles, out string? stored))
        {
            return stored is null ? previous : Empty(previous);
        }

        string raw = stored!;

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(raw);
        }
        catch (JsonException)
        {
            return previous;
        }

        // A value that is valid JSON but not a block value (a bare string, a number) is not indexable: match the
        // object first rather than let indexing throw.
        if (parsed is not JsonObject value || value["contentData"] is not JsonArray entries)
        {
            return previous;
        }

        List<RecipeSectionStyle> styles = [];
        foreach (JsonObject entry in entries.OfType<JsonObject>())
        {
            if (!Guid.TryParse(entry["key"]?.GetValue<string>(), out Guid key))
            {
                continue;
            }

            styles.Add(new RecipeSectionStyle
            {
                Id = StyleRegistry.SectionIdFor(key),
                Name = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleName) ?? string.Empty,
                Scheme = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleScheme),
                GradientFrom = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleGradientFrom),
                GradientTo = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleGradientTo),
                GradientAngle = Degrees(Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleGradientAngle)),
                GradientType = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleGradientType),
                Padding = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStylePadding),
                Border = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleBorder),
                Radius = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleRadius),
                Shadow = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleShadow),
                Align = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleAlign),
                HeadingColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleHeadingColor),
                TextColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleTextColor),
                MutedColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleMutedColor),
                EyebrowColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleEyebrowColor),
                LinkColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleLinkColor),
                LinkHoverColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleLinkHoverColor),
                MarkerColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleMarkerColor),
                BorderColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleBorderColor),
                HighlightColor = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleHighlightColor),
                HighlightTextColor =
                    Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleHighlightTextColor),
                Gap = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleGap),
                EyebrowPosition = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleEyebrowPosition),
                EyebrowLine = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleEyebrowLine),
                Buttons = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleButtons),
                MobilePadding = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleMobilePadding),
                MobileAlign = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleMobileAlign),
            });
        }

        // An empty collection is a value: the editor removed every style, so the registry goes away. The styles
        // the previous registry held under the sequential ids are not merged back in.
        return new RecipeSections { Styles = styles, NextId = previous?.NextId ?? 1 }.Normalize();
    }

    /// <summary>
    /// THEME-R05: the permanent Base Content Section, read from its own native fields on the Sections tab. It is
    /// not an entry in the collection, so it cannot be deleted, renamed or reordered, and every named style
    /// inherits from it (V1 issue #433). Each field follows the usual value semantics: unset keeps what the
    /// theme had, an explicit clear falls back to the package's own base, and <c>none</c> is a value.
    /// </summary>
    /// <summary>
    /// Puts the Base Content Section into the registry the collection produced. The base lives in its own native
    /// fields, so it survives an emptied collection: clearing the collection removes the named styles and leaves
    /// the base, which is the one style a theme always has.
    /// <para>
    /// A base that declares nothing is not stored at all. A theme that never touched the Sections tab therefore
    /// keeps exactly the registry it had — the same stored snapshot and the same compiled CSS as before the base
    /// became editable — and a named style inherits from the package's own defaults, not from an empty record.
    /// </para>
    /// </summary>
    private static RecipeSections? WithBase(RecipeSections? sections, RecipeSectionStyle @base)
    {
        IEnumerable<RecipeSectionStyle> named = (sections?.Styles ?? [])
            .Where(s => s.Id != StyleRegistry.SectionDefaultId);

        return new RecipeSections
        {
            Styles = SectionStyleCatalog.DeclaresAnything(@base) ? [@base, .. named] : [.. named],
            NextId = sections?.NextId ?? 1,
        }.Normalize();
    }

    private static RecipeSectionStyle Base(NativeValues native, RecipeSections? previous)
    {
        RecipeSectionStyle prior =
            (previous?.Styles ?? []).FirstOrDefault(s => s.Id == StyleRegistry.SectionDefaultId)
            ?? new RecipeSectionStyle();

        return prior with
        {
            Id = StyleRegistry.SectionDefaultId,
            Name = SectionStyleCatalog.DefaultName,
            Scheme = native.SectionSurface(SiteBuilder.SiteBuilderAliases.SectionBaseScheme, prior.Scheme),
            GradientFrom = native.SectionSurface(SiteBuilder.SiteBuilderAliases.SectionBaseGradientFrom, prior.GradientFrom),
            GradientTo = native.SectionSurface(SiteBuilder.SiteBuilderAliases.SectionBaseGradientTo, prior.GradientTo),
            GradientAngle = native.Integer(
                SiteBuilder.SiteBuilderAliases.SectionBaseGradientAngle, prior.GradientAngle),
            GradientType = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseGradientType, prior.GradientType),
            Padding = native.Text(SiteBuilder.SiteBuilderAliases.SectionBasePadding, prior.Padding),
            Border = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseBorder, prior.Border),
            Radius = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseRadius, prior.Radius),
            Shadow = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseShadow, prior.Shadow),
            Align = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseAlign, prior.Align),
            HeadingColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseHeadingColor, prior.HeadingColor),
            TextColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseTextColor, prior.TextColor),
            MutedColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseMutedColor, prior.MutedColor),
            EyebrowColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowColor, prior.EyebrowColor),
            LinkColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseLinkColor, prior.LinkColor),
            LinkHoverColor = native.Text(
                SiteBuilder.SiteBuilderAliases.SectionBaseLinkHoverColor, prior.LinkHoverColor),
            MarkerColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseMarkerColor, prior.MarkerColor),
            BorderColor = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseBorderColor, prior.BorderColor),
            Gap = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseGap, prior.Gap),
            EyebrowPosition = native.Text(
                SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowPosition, prior.EyebrowPosition),
            EyebrowLine = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseEyebrowLine, prior.EyebrowLine),
            Buttons = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseButtons, prior.Buttons),
            MobilePadding = native.Text(
                SiteBuilder.SiteBuilderAliases.SectionBaseMobilePadding,
                prior.MobilePadding),
            MobileAlign = native.Text(SiteBuilder.SiteBuilderAliases.SectionBaseMobileAlign, prior.MobileAlign),
        };
    }

    /// <summary>
    /// THEME-R04: the Button Style registry, read from the native Block List on the Buttons tab. Each entry's
    /// own key is its style id (<see cref="StyleRegistry.ButtonIdFor"/>), so a style keeps its identity when it
    /// is renamed or reordered.
    ///
    /// Value semantics are the Section Style collection's: an absent or unmigrated value keeps the stored
    /// registry, an emptied collection on a migrated theme clears it, and JSON that will not parse keeps the
    /// registry rather than throwing a theme's buttons away.
    /// </summary>
    private static RecipeButtons? Buttons(NativeValues native, RecipeButtons? previous, RecipeButtonStyle @base)
    {
        if (!native.TryRead(SiteBuilder.SiteBuilderAliases.ThemeButtonStyles, out string? stored))
        {
            return stored is null ? previous : EmptyButtons(previous);
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(stored!);
        }
        catch (JsonException)
        {
            return previous;
        }

        if (parsed is not JsonObject value || value["contentData"] is not JsonArray entries)
        {
            return previous;
        }

        List<RecipeButtonStyle> styles = [];
        foreach (JsonObject entry in entries.OfType<JsonObject>())
        {
            if (!Guid.TryParse(entry["key"]?.GetValue<string>(), out Guid key))
            {
                continue;
            }

            styles.Add(new RecipeButtonStyle
            {
                Id = StyleRegistry.ButtonIdFor(key),
                Name = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleName) ?? string.Empty,
                // V1 issue #433: an empty field inherits the Base Button, which is what the editor is told. Base
                // and Scheme are not nullable on the recipe, so emptiness is only visible here, while the entry
                // is still JSON — hence buttons inherit as they are read, where sections inherit in the
                // catalogue. The base's own values fall back to the model's defaults (a solid brand button).
                Base = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleBase) ?? @base.Base,
                Scheme = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleScheme) ?? @base.Scheme,
                Shape = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleShape) ?? @base.Shape,
                Size = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleSize) ?? @base.Size,
                Case = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleCase) ?? @base.Case,
                Weight = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleWeight) ?? @base.Weight,
                Font = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleFont) ?? @base.Font,
                LetterSpacing = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleLetterSpacing)
                    ?? @base.LetterSpacing,
                IconSize = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleIconSize) ?? @base.IconSize,
                IconGap = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleIconGap) ?? @base.IconGap,
                MobileSize = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleMobileSize)
                    ?? @base.MobileSize,
                MobileWidth = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleMobileWidth)
                    ?? @base.MobileWidth,
                BorderWidth = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleBorderWidth)
                    ?? @base.BorderWidth,
                TextColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleTextColor) ?? @base.TextColor,
                BackgroundColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleBackgroundColor)
                    ?? @base.BackgroundColor,
                BorderColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleBorderColor)
                    ?? @base.BorderColor,
                HoverTextColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverTextColor)
                    ?? @base.HoverTextColor,
                HoverBackgroundColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverBackgroundColor)
                    ?? @base.HoverBackgroundColor,
                HoverBorderColor = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverBorderColor)
                    ?? @base.HoverBorderColor,
                HoverEffect = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverEffect)
                    ?? @base.HoverEffect,
                GradientFrom = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleGradientFrom)
                    ?? @base.GradientFrom,
                GradientTo = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleGradientTo)
                    ?? @base.GradientTo,
                GradientAngle = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleGradientAngle))
                    ?? @base.GradientAngle,
                HoverGradientFrom = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverGradientFrom)
                    ?? @base.HoverGradientFrom,
                HoverGradientTo = Field(entry, SiteBuilder.SiteBuilderAliases.ButtonStyleHoverGradientTo)
                    ?? @base.HoverGradientTo,
            });
        }

        return new RecipeButtons { Styles = styles, NextId = previous?.NextId ?? 1 }.Normalize();
    }

    /// <summary>
    /// The permanent Base Button, read from its own native fields on the Buttons tab (V1 issue #433). Like the
    /// Base Content Section it is not an entry in the collection, so it cannot be deleted, renamed or reordered.
    /// </summary>
    private static RecipeButtonStyle ButtonBase(NativeValues native, RecipeButtons? previous)
    {
        RecipeButtonStyle prior =
            (previous?.Styles ?? []).FirstOrDefault(s => s.Id == StyleRegistry.ButtonDefaultId)
            ?? new RecipeButtonStyle { Base = string.Empty, Scheme = string.Empty };

        return prior with
        {
            Id = StyleRegistry.ButtonDefaultId,
            Name = ButtonStyleCatalog.DefaultName,
            Base = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseBase, prior.Base) ?? string.Empty,
            Scheme = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseScheme, prior.Scheme) ?? string.Empty,
            Shape = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseShape, prior.Shape),
            Size = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseSize, prior.Size),
            Case = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseCase, prior.Case),
            Weight = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseWeight, prior.Weight),
            BorderWidth = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseBorderWidth, prior.BorderWidth),
            Font = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseFont, prior.Font),
            LetterSpacing = native.Text(
                SiteBuilder.SiteBuilderAliases.ButtonBaseLetterSpacing,
                prior.LetterSpacing),
            IconSize = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseIconSize, prior.IconSize),
            IconGap = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseIconGap, prior.IconGap),
            MobileSize = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseMobileSize, prior.MobileSize),
            MobileWidth = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseMobileWidth, prior.MobileWidth),
            TextColor = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseTextColor, prior.TextColor),
            BackgroundColor = native.Text(
                SiteBuilder.SiteBuilderAliases.ButtonBaseBackgroundColor, prior.BackgroundColor),
            BorderColor = native.Text(SiteBuilder.SiteBuilderAliases.ButtonBaseBorderColor, prior.BorderColor),
            HoverTextColor = native.Text(
                SiteBuilder.SiteBuilderAliases.ButtonBaseHoverTextColor, prior.HoverTextColor),
            HoverBackgroundColor = native.Text(
                SiteBuilder.SiteBuilderAliases.ButtonBaseHoverBackgroundColor, prior.HoverBackgroundColor),
            HoverBorderColor = native.Text(
                SiteBuilder.SiteBuilderAliases.ButtonBaseHoverBorderColor, prior.HoverBorderColor),
        };
    }

    /// <summary>
    /// Puts the Base Button into the registry the collection produced. A base that declares nothing is not
    /// stored, so a theme that never touched it keeps the registry — and the CSS — it already had.
    /// </summary>
    private static RecipeButtons? WithButtonBase(RecipeButtons? buttons, RecipeButtonStyle @base)
    {
        IEnumerable<RecipeButtonStyle> named = (buttons?.Styles ?? [])
            .Where(s => s.Id != StyleRegistry.ButtonDefaultId);

        return new RecipeButtons
        {
            Styles = ButtonStyleCatalog.DeclaresAnything(@base) ? [@base, .. named] : [.. named],
            NextId = buttons?.NextId ?? 1,
        }.Normalize();
    }

    /// <summary>A non-nullable recipe string as a native value: empty means the field was never set.</summary>
    private static string? Set(string? value) => string.IsNullOrEmpty(value) ? null : value;

    /// <summary>The button registry an explicit clear leaves behind: no styles, the counter carried on.</summary>
    private static RecipeButtons EmptyButtons(RecipeButtons? previous) =>
        new RecipeButtons { Styles = [], NextId = previous?.NextId ?? 1 }.Normalize();

    /// <summary>
    /// The registry an explicit clear leaves behind: no styles, and the next id carried on so an id that was
    /// handed out once is never reused (THEME-R05).
    /// </summary>
    private static RecipeSections Empty(RecipeSections? previous) =>
        new RecipeSections { Styles = [], NextId = previous?.NextId ?? 1 }.Normalize();

    /// <summary>One field of a Block List entry, as Umbraco stores it: a value in the entry's values array.</summary>
    /// <summary>A gradient angle as stored in the collection: absent, or out of range, is no angle at all.</summary>
    private static int? Degrees(string? stored) =>
        int.TryParse(stored, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;

    /// <summary>
    /// V1 issue #434: the Font Library, read from the native Block List on the Fonts tab. Each entry's own key
    /// is its font id (<see cref="StyleRegistry.FontIdFor"/>), so a typography role keeps its font when the
    /// library is renamed or reordered.
    ///
    /// Value semantics are the Button Style collection's: an absent or unmigrated value keeps the stored
    /// library, an emptied collection on a migrated theme clears it, and JSON that will not parse keeps the
    /// library rather than throwing a theme's fonts away.
    ///
    /// The file field holds URLs rather than Media keys: <c>ThemeNotificationHandler</c> resolves the editor's
    /// Media selection when the theme is saved, so no render path ever looks a Media item up (ADR-0015).
    /// </summary>
    private static List<RecipeLibraryFont>? FontLibrary(NativeValues native, List<RecipeLibraryFont>? previous)
    {
        if (!native.TryRead(SiteBuilder.SiteBuilderAliases.ThemeFonts, out string? stored))
        {
            return stored is null ? previous : null;
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(stored!);
        }
        catch (JsonException)
        {
            return previous;
        }

        if (parsed is not JsonObject value || value["contentData"] is not JsonArray entries)
        {
            return previous;
        }

        List<RecipeLibraryFont> fonts = [];
        foreach (JsonObject entry in entries.OfType<JsonObject>())
        {
            if (!Guid.TryParse(entry["key"]?.GetValue<string>(), out Guid key))
            {
                continue;
            }

            fonts.Add(new RecipeLibraryFont
            {
                Id = StyleRegistry.FontIdFor(key),
                Name = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryName) ?? string.Empty,
                Source = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntrySource) ?? RecipeLibraryFont.SourceSystem,
                Family = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryFamily) ?? ThemeFontCatalog.DefaultId,
                Style = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryStyle) ?? "normal",
                Weight = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryWeight)) ?? 400,
                CustomName = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryCustomName),
                CustomStack = Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryCustomStack),
                Files = FontFileList(Field(entry, SiteBuilder.SiteBuilderAliases.FontEntryCustomFiles)),
            });
        }

        return fonts.Count > 0 ? fonts : null;
    }

    /// <summary>
    /// V1 issue #434: the typography rows, read from the native Block List on the Fonts tab. A row is keyed by
    /// the role it names rather than by the entry's key: a role is the identity here, and two rows for one role
    /// could only contradict each other, so <see cref="RecipeType.Normalize"/> keeps the first.
    ///
    /// Value semantics are the other collections': absent keeps, emptied on a migrated theme clears, and JSON
    /// that will not parse keeps what is stored.
    /// </summary>
    private static List<RecipeTypeRole>? TypographyRows(NativeValues native, List<RecipeTypeRole>? previous)
    {
        if (!native.TryRead(SiteBuilder.SiteBuilderAliases.ThemeTypography, out string? stored))
        {
            return stored is null ? previous : null;
        }

        JsonNode? parsed;
        try
        {
            parsed = JsonNode.Parse(stored!);
        }
        catch (JsonException)
        {
            return previous;
        }

        if (parsed is not JsonObject value || value["contentData"] is not JsonArray entries)
        {
            return previous;
        }

        List<RecipeTypeRole> rows = [];
        foreach (JsonObject entry in entries.OfType<JsonObject>())
        {
            rows.Add(new RecipeTypeRole
            {
                Role = Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleName) ?? "body",
                FontId = Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleFont),
                LineHeight = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleLineHeight)),
                LetterSpacing = Fraction(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleLetterSpacing)),
                Transform = Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleTransform),
                Weight = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleWeight)),
                Color = Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleColor),
                SizeMobile = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleSizeMobile)),
                SizeTablet = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleSizeTablet)),
                SizeDesktop = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleSizeDesktop)),
                SizeWide = Whole(Field(entry, SiteBuilder.SiteBuilderAliases.TypeRoleSizeWide)),
            });
        }

        return rows.Count > 0 ? rows : null;
    }

    /// <summary>A decimal as a collection field stores it; anything else is no value.</summary>
    private static decimal? Fraction(string? stored) =>
        decimal.TryParse(stored, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed)
            ? parsed
            : null;

    /// <summary>A whole number as a collection field stores it; anything else is no value.</summary>
    private static int? Whole(string? stored) =>
        int.TryParse(stored, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) ? parsed : null;

    /// <summary>The resolved font files of one library entry; anything unreadable is no files at all.</summary>
    private static List<RecipeFontFile>? FontFileList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<List<RecipeFontFile>>(raw, ThemeRecipe.Json) is { Count: > 0 } parsed
                ? parsed
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Field(JsonObject entry, string alias)
    {
        JsonNode? value = (entry["values"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .FirstOrDefault(v => string.Equals(v["alias"]?.GetValue<string>(), alias, StringComparison.Ordinal))?["value"];

        string? text = value switch
        {
            null => null,
            JsonValue v when v.TryGetValue(out string? s) => s,
            JsonValue n when n.GetValueKind() == System.Text.Json.JsonValueKind.Number => n.ToJsonString(),
            // A choice picker stores its pick as a one-item array (["700"]).
            JsonArray { Count: 1 } a when a[0] is JsonValue item && item.TryGetValue(out string? only) => only,
            JsonArray { Count: 0 } => null,
            _ => value.ToJsonString(),
        };

        // Inside a block, Umbraco stores a dropdown's pick as the JSON text of its array ("[\"h2\"]").
        if (text is not null && value is JsonValue && text.TrimStart().StartsWith('['))
        {
            try
            {
                text = JsonNode.Parse(text) switch
                {
                    JsonArray { Count: 1 } a when a[0] is JsonValue item && item.TryGetValue(out string? only) => only,
                    JsonArray { Count: 0 } => null,
                    _ => text,
                };
            }
            catch (JsonException)
            {
                // Not JSON: keep the text as written.
            }
        }

        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    /// <summary>
    /// A dropdown (the Visual Choice editor on <c>Umbraco.DropDown.Flexible</c>) stores its pick as a one-item JSON
    /// array (<c>["square"]</c>), while an install, a backfill or an import writes the bare value. Every scalar
    /// field is read as the bare value, so a pick made in the backoffice reaches the theme; an empty array is an
    /// explicit clear. Collections, media files and free text are left exactly as stored.
    /// </summary>
    internal static IReadOnlyDictionary<string, string?> UnwrapChoices(IReadOnlyDictionary<string, string?> values)
    {
        Dictionary<string, string?>? unwrapped = null;
        foreach ((string alias, string? stored) in values)
        {
            if (stored is null || !stored.TrimStart().StartsWith('[') || !IsScalar(alias))
            {
                continue;
            }

            string? scalar;
            try
            {
                scalar = JsonNode.Parse(stored) switch
                {
                    JsonArray { Count: 0 } => string.Empty,
                    JsonArray { Count: 1 } a when a[0] is JsonValue item && item.TryGetValue(out string? only) => only,
                    _ => stored,
                };
            }
            catch (JsonException)
            {
                continue;
            }

            unwrapped ??= new Dictionary<string, string?>(values, StringComparer.Ordinal);
            unwrapped[alias] = scalar;
        }

        return unwrapped ?? values;
    }

    private static bool IsScalar(string alias) =>
        NativeThemeProperties.All.FirstOrDefault(p => p.Alias == alias)?.Kind is not (null
            or NativeThemeValueKind.Text
            or NativeThemeValueKind.Collection
            or NativeThemeValueKind.MediaFiles);

    /// <summary>
    /// Resolves one native property against the recipe already stored, with the value semantics documented on
    /// <see cref="ThemeRecipeProjection"/>: a property the node does not declare is unmigrated, an empty one is
    /// an explicit clear once the node holds any native value at all, and anything else is a value.
    /// </summary>
    private readonly struct NativeValues
    {
        private readonly IReadOnlyDictionary<string, string?> _values;

        /// <summary>
        /// True once any native property on this node holds something: the node has been migrated (or was
        /// written natively from the start), so an empty field is a choice rather than an absence.
        /// </summary>
        private readonly bool _adopted;

        public NativeValues(IReadOnlyDictionary<string, string?> values)
        {
            _values = values;
            _adopted = values.Any(v => !string.IsNullOrWhiteSpace(v.Value));
        }

        /// <summary>The stored text, <see langword="null"/> for an explicit clear, or <paramref name="prior"/>.</summary>
        public string? Text(string alias, string? prior) =>
            Read(alias, prior, out string? raw) ? raw!.Trim() : raw is null ? prior : null;

        /// <summary>Section surface fields use the existing single-choice editor: accept both the scalar and
        /// its one-item JSON array representation, including an empty array meaning inherit.</summary>
        public string? SectionSurface(string alias, string? prior)
        {
            string? text = Text(alias, prior);
            if (text is null || !text.StartsWith('['))
            {
                return text;
            }

            try
            {
                return JsonNode.Parse(text) is JsonArray { Count: 1 } array &&
                    array[0] is JsonValue item && item.TryGetValue(out string? value) ? value : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// The same, for a value the recipe declares non-nullable: an explicit clear returns
        /// <paramref name="cleared"/>, the package default, rather than null.
        /// </summary>
        public string Text(string alias, string prior, string cleared) =>
            Read(alias, prior, out string? raw) ? raw!.Trim() : raw is null ? prior : cleared;

        /// <inheritdoc cref="Text(string, string, string)" />
        /// <inheritdoc cref="Text(string, string, string)" />
        public int Integer(string alias, int prior, int cleared) =>
            Read(alias, prior, out string? raw)
                ? int.TryParse(raw!.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                    ? parsed
                    : prior
                : raw is null
                    ? prior
                    : cleared;

        /// <inheritdoc cref="Text(string, string, string)" />
        public bool Boolean(string alias, bool prior, bool cleared) =>
            Read(alias, prior, out string? raw)
                ? raw!.Trim().ToLowerInvariant() switch
                {
                    "1" or "true" => true,
                    "0" or "false" => false,
                    _ => prior,
                }
                : raw is null
                    ? prior
                    : cleared;

        public int? Integer(string alias, int? prior) =>
            Read(alias, prior, out string? raw)
                ? int.TryParse(raw!.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
                    ? parsed
                    : prior
                : raw is null
                    ? prior
                    : null;

        /// <summary>
        /// Umbraco stores a toggle as "1"/"0"; a blueprint or an import may carry "true"/"false". Anything else
        /// keeps the stored value, so an unreadable toggle never silently turns a setting off.
        /// </summary>
        public bool? Boolean(string alias, bool? prior) =>
            Read(alias, prior, out string? raw)
                ? raw!.Trim().ToLowerInvariant() switch
                {
                    "1" or "true" => true,
                    "0" or "false" => false,
                    _ => prior,
                }
                : raw is null
                    ? prior
                    : null;

        /// <summary>
        /// The three states a stored value can be in, for a reader that is not a scalar: <see langword="true"/>
        /// with the text when it holds a value; <see langword="false"/> with <paramref name="raw"/>
        /// <see langword="null"/> when the property is absent or the theme is unmigrated (keep what is stored);
        /// <see langword="false"/> with an empty <paramref name="raw"/> for an explicit clear.
        /// </summary>
        public bool TryRead(string alias, out string? raw) => Read(alias, 0, out raw);

        private bool Read<T>(string alias, T prior, out string? raw)
        {
            _ = prior;
            if (!_values.TryGetValue(alias, out string? stored))
            {
                raw = null;
                return false;
            }

            if (!string.IsNullOrWhiteSpace(stored))
            {
                raw = stored;
                return true;
            }

            raw = _adopted ? string.Empty : null;
            return false;
        }
    }

    /// <summary>
    /// The font files of a custom font (V1 issue #434). The native property holds a media picker's selection,
    /// which names Media items rather than URLs, so the save handler resolves it to the same shape the recipe
    /// stores before projecting. Absent or unmigrated keeps what is stored; empty is an explicit clear;
    /// unreadable JSON keeps what is stored, so a hand-edited value never silently drops a font.
    /// </summary>
    private static List<RecipeFontFile>? FontFiles(NativeValues native, string alias, List<RecipeFontFile>? prior)
    {
        if (!native.TryRead(alias, out string? raw))
        {
            return raw is null ? prior : null;
        }

        try
        {
            List<RecipeFontFile>? parsed = JsonSerializer.Deserialize<List<RecipeFontFile>>(raw!, ThemeRecipe.Json);
            return parsed is { Count: > 0 } ? parsed : null;
        }
        catch (JsonException)
        {
            return prior;
        }
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";
}
