using System.Globalization;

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

        NativeValues native = new(values);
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
            Buttons = prior.Buttons,
            Text = prior.Text,
            // ADR-0020 puts the repeating collections on a native Sections tab; until that lands the registry is
            // carried forward unchanged, like the other registries above.
            Sections = prior.Sections,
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
                    Files = priorHeadingFont.Files,
                },
                Body = new RecipeFont
                {
                    Id = native.Text("fontBodyId", priorBodyFont.Id, freshFont.Id),
                    Name = native.Text("fontBodyName", priorBodyFont.Name),
                    Category = native.Text("fontBodyCategory", priorBodyFont.Category),
                    Files = priorBodyFont.Files,
                },
                Hosting = native.Text("fontHosting", priorFonts.Hosting, freshFonts.Hosting),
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
            ["customCss"] = r.CustomCss,
            ["customJs"] = r.CustomJs,
        };
    }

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

        /// <summary>
        /// The same, for a value the recipe declares non-nullable: an explicit clear returns
        /// <paramref name="cleared"/>, the package default, rather than null.
        /// </summary>
        public string Text(string alias, string prior, string cleared) =>
            Read(alias, prior, out string? raw) ? raw!.Trim() : raw is null ? prior : cleared;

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
        /// True when the alias carries text to read. Otherwise <paramref name="raw"/> is set to null for
        /// "unmigrated, use <paramref name="prior"/>" and to the empty string for "explicitly cleared".
        /// </summary>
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

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";
}
