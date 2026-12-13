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
/// An empty native value means "not set": the value falls back to <c>previous</c>, the recipe already stored on
/// the node. That is what makes partial adoption and the one-time backfill safe, and it carries forward every
/// part of the recipe that does not yet have a native owner — the colour schemes, text styles and button styles
/// collections, header and footer appearance, token overrides and panel locks — so nothing is lost before #433
/// brings them onto native properties. An explicit <c>"none"</c>, <c>"0"</c> or <c>"off"</c> is a value, not
/// emptiness.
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

        ThemeRecipe prior = previous ?? new ThemeRecipe();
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
            Sections = Sections(values, prior.Sections),
            Header = prior.Header,
            Footer = prior.Footer,
            Overrides = prior.Overrides,
            Locks = prior.Locks,

            BasedOn = Text(values, "basedOn") ?? prior.BasedOn,
            DarkMode = Text(values, "darkMode") ?? prior.DarkMode,

            Colors = new RecipeColors
            {
                Primary = Text(values, "colorPrimary") ?? priorColors.Primary,
                PrimaryHover = Text(values, "colorPrimaryHover") ?? priorColors.PrimaryHover,
                Secondary = Text(values, "colorSecondary") ?? priorColors.Secondary,
                Accent = Text(values, "colorAccent") ?? priorColors.Accent,
                Background = Text(values, "colorBackground") ?? priorColors.Background,
                Text = Text(values, "colorText") ?? priorColors.Text,
                Heading = Text(values, "colorHeading") ?? priorColors.Heading,
                LinkHover = Text(values, "colorLinkHover") ?? priorColors.LinkHover,
                Dark = Text(values, "colorDark") ?? priorColors.Dark,
            },

            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont
                {
                    Id = Text(values, "fontHeadingId") ?? priorHeadingFont.Id,
                    Name = Text(values, "fontHeadingName") ?? priorHeadingFont.Name,
                    Category = Text(values, "fontHeadingCategory") ?? priorHeadingFont.Category,
                    Files = priorHeadingFont.Files,
                },
                Body = new RecipeFont
                {
                    Id = Text(values, "fontBodyId") ?? priorBodyFont.Id,
                    Name = Text(values, "fontBodyName") ?? priorBodyFont.Name,
                    Category = Text(values, "fontBodyCategory") ?? priorBodyFont.Category,
                    Files = priorBodyFont.Files,
                },
                Hosting = Text(values, "fontHosting") ?? priorFonts.Hosting,
            },

            Type = new RecipeType
            {
                BaseSize = Integer(values, "typeBaseSize") ?? priorType.BaseSize,
                Scale = Text(values, "typeScale") ?? priorType.Scale,
                HeadingWeight = Integer(values, "typeHeadingWeight") ?? priorType.HeadingWeight,
                UppercaseHeadings = Boolean(values, "typeUppercaseHeadings") ?? priorType.UppercaseHeadings,
                LineHeight = Text(values, "typeLineHeight") ?? priorType.LineHeight,
                HeadingLineHeight = Text(values, "typeHeadingLineHeight") ?? priorType.HeadingLineHeight,
                HeadingTracking = Text(values, "typeHeadingTracking") ?? priorType.HeadingTracking,
                BodyTracking = Text(values, "typeBodyTracking") ?? priorType.BodyTracking,
                ParagraphSpacing = Text(values, "typeParagraphSpacing") ?? priorType.ParagraphSpacing,
                BodyWeight = Text(values, "typeBodyWeight") ?? priorType.BodyWeight,
                StrongWeight = Text(values, "typeStrongWeight") ?? priorType.StrongWeight,
                ListIndent = Text(values, "typeListIndent") ?? priorType.ListIndent,
                ListItemSpace = Text(values, "typeListItemSpace") ?? priorType.ListItemSpace,
                TableHeadWeight = Text(values, "typeTableHeadWeight") ?? priorType.TableHeadWeight,
                LinkUnderline = Text(values, "typeLinkUnderline") ?? priorType.LinkUnderline,
            },

            Shape = new RecipeShape
            {
                Corners = Text(values, "shapeCorners") ?? priorShape.Corners,
                Buttons = Text(values, "shapeButtons") ?? priorShape.Buttons,
                ButtonCase = Text(values, "shapeButtonCase") ?? priorShape.ButtonCase,
                Shadows = Text(values, "shapeShadows") ?? priorShape.Shadows,
                Cards = Text(values, "shapeCards") ?? priorShape.Cards,
                Images = Text(values, "shapeImages") ?? priorShape.Images,
                Inputs = Text(values, "shapeInputs") ?? priorShape.Inputs,
                Dropdowns = Text(values, "shapeDropdowns") ?? priorShape.Dropdowns,
                BorderWidth = Text(values, "shapeBorderWidth") ?? priorShape.BorderWidth,
                CardShadow = Text(values, "shapeCardShadow") ?? priorShape.CardShadow,
                DropdownShadow = Text(values, "shapeDropdownShadow") ?? priorShape.DropdownShadow,
                HeaderShadow = Text(values, "shapeHeaderShadow") ?? priorShape.HeaderShadow,
            },

            Layout = new RecipeLayout
            {
                Width = Text(values, "layoutWidth") ?? priorLayout.Width,
                Density = Text(values, "layoutDensity") ?? priorLayout.Density,
                SectionWidth = Text(values, "layoutSectionWidth") ?? priorLayout.SectionWidth,
                HeadingAlign = Text(values, "layoutHeadingAlign") ?? priorLayout.HeadingAlign,
            },

            Spacing = new RecipeSpacing
            {
                Unit = Text(values, "spacingUnit") ?? priorSpacing.Unit,
                Section = Text(values, "spacingSection") ?? priorSpacing.Section,
                Mobile = Text(values, "spacingMobile") ?? priorSpacing.Mobile,
                Gutter = Text(values, "spacingGutter") ?? priorSpacing.Gutter,
                CardPadding = Text(values, "spacingCardPadding") ?? priorSpacing.CardPadding,
                Gap = Text(values, "spacingGap") ?? priorSpacing.Gap,
                Rhythm = Text(values, "spacingRhythm") ?? priorSpacing.Rhythm,
            },

            Motion = new RecipeMotion
            {
                Speed = Text(values, "motionSpeed") ?? priorMotion.Speed,
                Easing = Text(values, "motionEasing") ?? priorMotion.Easing,
                HoverLift = Text(values, "motionHoverLift") ?? priorMotion.HoverLift,
            },

            Logo = new RecipeLogo
            {
                Size = Text(values, "logoSize") ?? priorLogo.Size,
                Height = Integer(values, "logoHeight") ?? priorLogo.Height,
                ShowName = Boolean(values, "logoShowName") ?? priorLogo.ShowName,
            },

            Breakpoints = new RecipeBreakpoints
            {
                Preset = Text(values, "breakpointPreset") ?? priorBreakpoints.Preset,
            },

            CustomCss = Text(values, "customCss") ?? prior.CustomCss,
            CustomJs = Text(values, "customJs") ?? prior.CustomJs,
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

    /// <summary>A trimmed value, or null when the property is not set.</summary>
    /// <summary>
    /// THEME-R05: the Section Style registry, read from the native Block List on the Sections tab. Each entry's
    /// own key is its style id (<see cref="StyleRegistry.SectionIdFor"/>), so a style keeps its identity when it
    /// is renamed or reordered and nothing has to be written back into the editor's content. An unreadable or
    /// absent value falls back to the stored registry, like every other native value.
    /// </summary>
    private static RecipeSections? Sections(IReadOnlyDictionary<string, string?> values, RecipeSections? previous)
    {
        if (Text(values, SiteBuilder.SiteBuilderAliases.ThemeSectionStyles) is not { } raw)
        {
            return previous;
        }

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
                Padding = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStylePadding),
                Border = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleBorder),
                Radius = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleRadius),
                Shadow = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleShadow),
                Align = Field(entry, SiteBuilder.SiteBuilderAliases.SectionStyleAlign),
            });
        }

        // An empty collection is a value: the editor removed every style, so the registry goes away. The styles
        // the previous registry held under the sequential ids are not merged back in.
        return new RecipeSections { Styles = styles, NextId = previous?.NextId ?? 1 }.Normalize();
    }

    /// <summary>One field of a Block List entry, as Umbraco stores it: a value in the entry's values array.</summary>
    private static string? Field(JsonObject entry, string alias)
    {
        JsonNode? value = (entry["values"] as JsonArray ?? [])
            .OfType<JsonObject>()
            .FirstOrDefault(v => string.Equals(v["alias"]?.GetValue<string>(), alias, StringComparison.Ordinal))?["value"];

        string? text = value switch
        {
            null => null,
            JsonValue v when v.TryGetValue(out string? s) => s,
            _ => value.ToJsonString(),
        };

        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static string? Text(IReadOnlyDictionary<string, string?> values, string alias) =>
        values.TryGetValue(alias, out string? raw) && !string.IsNullOrWhiteSpace(raw) ? raw.Trim() : null;

    private static int? Integer(IReadOnlyDictionary<string, string?> values, string alias) =>
        Text(values, alias) is { } raw
        && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed)
            ? parsed
            : null;

    /// <summary>
    /// Umbraco stores a toggle as "1"/"0"; a blueprint or an import may carry "true"/"false". Anything else is
    /// treated as not set rather than as false, so an unreadable value never silently turns a setting off.
    /// </summary>
    private static bool? Boolean(IReadOnlyDictionary<string, string?> values, string alias) =>
        Text(values, alias)?.ToLowerInvariant() switch
        {
            "1" or "true" => true,
            "0" or "false" => false,
            _ => null,
        };

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Flag(bool value) => value ? "1" : "0";
}
