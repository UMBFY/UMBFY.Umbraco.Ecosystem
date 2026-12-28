using System.Globalization;
using System.Text;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

/// <summary>The output of <see cref="ThemeRecipeBuilder"/>: a full theme plus what the page needs to load it.</summary>
/// <param name="Effective">The complete, validated theme (compile it with the theme CSS compiler).</param>
/// <param name="ExtraCss">CSS appended after the compiled tokens: <c>@font-face</c> rules and advanced overrides.</param>
/// <param name="GoogleFontsUrl">Stylesheet to link when the theme uses Google Fonts loaded from Google, else null.</param>
/// <param name="SelfHostedGoogleFonts">Google Fonts to copy to this site (font hosting "self").</param>
/// <param name="Contrast">Readability checks of the main colour pairs.</param>
/// <param name="Schemes">SK-08.12: the theme's colour schemes (built-in and custom) with their contrast checks.</param>
public sealed record ThemeBuildResult(
    EffectiveTheme Effective,
    string ExtraCss,
    string? GoogleFontsUrl,
    IReadOnlyList<ThemeFont> SelfHostedGoogleFonts,
    IReadOnlyList<ContrastCheck> Contrast,
    IReadOnlyList<ResolvedColorScheme>? Schemes = null)
{
    public bool HasBlockingContrastIssues => Contrast.Any(c => c.Blocking);
}

/// <summary>
/// Turns a <see cref="ThemeRecipe"/> into a complete token set. Everything an editor does not choose is
/// derived: hover and pressed shades, tinted surfaces, borders, readable text and button label colours,
/// a modular type scale, spacing and shadows. Derived text colours are always adjusted to pass WCAG AA.
/// </summary>
public static class ThemeRecipeBuilder
{
    /// <summary>Extension tokens read by the component stylesheet.</summary>
    public const string ButtonRadiusToken = "button.radius";
    public const string ButtonTextTransformToken = "button.text-transform";
    public const string HeadingTextTransformToken = "heading.text-transform";
    public const string LogoHeightToken = "logo.height";
    /// <summary>Value <c>1</c> when the theme shows the site name beside the logo image.</summary>
    public const string LogoShowNameToken = "logo.show-name";

    /// <summary>
    /// Theme Designer "Bar background: Transparent (over hero)" — the header must overlay the opening Hero,
    /// not only paint <c>--umbfy-header-bg: transparent</c> (which still shows the page surface in-flow).
    /// </summary>
    public const string HeaderTransparentOverHeroToken = "header.transparent-over-hero";

    private const string NearBlack = "#0B0D12";

    public static string ThemeIdFor(Guid themeNodeKey) => "umbfy.design." + themeNodeKey.ToString("N");

    public static ThemeBuildResult Build(ThemeRecipe recipe, string themeId, string name)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ThemeRecipe r = recipe.Normalize();

        Palette palette = BuildPalette(r.Colors);
        ColorPalette light = palette.ToColorPalette();
        ColorPalette dark = r.DarkMode == "auto" ? BuildDarkPalette(palette) : light;

        ThemeFont heading = RoleFont(r.Fonts, r.Fonts.Heading);
        ThemeFont body = RoleFont(r.Fonts, r.Fonts.Body);

        BorderRadiusScale radii = Radii(r.Shape.Corners);
        SpacingScale spacing = Spacing(r.Layout.Density, r.Spacing?.Unit, r.Spacing?.BaseStep);
        ShadowScale shadows = Shadows(r.Shape.Shadows, palette.Text);
        ContainerSettings containers = Containers(r.Layout.Width, r.Spacing?.Gutter);
        Dictionary<string, string> extensions = new(StringComparer.Ordinal)
        {
            [ButtonRadiusToken] = r.Shape.Buttons switch
            {
                "square" => "0",
                "pill" => "9999px",
                _ => r.Shape.Corners == "sharp" ? "0.375rem" : radii.Medium,
            },
            [ButtonTextTransformToken] = r.Shape.ButtonCase == "uppercase" ? "uppercase" : "none",
            [HeadingTextTransformToken] = r.Type.UppercaseHeadings ? "uppercase" : "none",
            [LogoHeightToken] = LogoHeight(r.Logo),
        };
        if (r.Logo?.ShowName == true)
        {
            extensions[LogoShowNameToken] = "1";
        }

        if (string.Equals(r.Header?.Background, "transparent", StringComparison.Ordinal))
        {
            extensions[HeaderTransparentOverHeroToken] = "1";
        }

        // Semantic tokens (SK-08.4.1) are only emitted for choices the editor made, so a schema 1 recipe
        // compiles to exactly the same CSS as before.
        foreach ((string id, string value) in SemanticValues(r, spacing, shadows, palette.Text, containers))
        {
            extensions[id] = value;
        }

        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = light,
            DarkColors = dark,
            Typography = Typography(r.Type, heading, body),
            Spacing = spacing,
            Containers = containers,
            Radii = radii,
            Shadows = shadows,
            Motion = Motion(r.Motion),
            Breakpoints = Breakpoints(r.Breakpoints),
            FocusRingColor = palette.Link,
            Extensions = extensions,
            ResponsiveOverrides = ResponsiveOverrides(r.Spacing?.Gutter),
        };

        ThemeConfiguration neutral = ThemeConfiguration.CreateNeutral();
        ThemeConfiguration configuration = neutral with
        {
            ThemeId = themeId,
            Tokens = tokens,
            PreferredColorScheme = r.DarkMode == "auto" ? ThemeConfiguration.ColorSchemeSystem : ThemeConfiguration.ColorSchemeLight,
        };
        ThemeMetadata metadata = ThemeMetadata.Neutral with
        {
            Id = themeId,
            Name = string.IsNullOrWhiteSpace(name) ? themeId : name,
            Description = "Created with the Theme Designer.",
            IsBuiltIn = false,
            SupportedCapabilities = ["section", "content", "button", "site"],
        };
        ThemeDefinition definition = new(metadata, configuration);
        EffectiveTheme effective = new(
            themeId,
            definition,
            tokens,
            configuration.PreferredColorScheme,
            [themeId],
            new Dictionary<string, TokenProvenance>(StringComparer.Ordinal),
            configuration.ResolvedComponentPresets);

        List<ThemeFont> google = new[] { heading, body }.Concat(LibraryFonts(r))
            .Where(f => f.Source == ThemeFont.SourceGoogle).DistinctBy(f => f.Id).ToList();
        bool selfHost = r.Fonts.Hosting == "self";
        string? googleUrl = selfHost ? null : ThemeFontCatalog.GoogleStylesheetUrl(FontWeights(r, google));

        IReadOnlyList<ResolvedColorScheme> schemes = ColorSchemes.Resolve(
            TokenReferenceResolver.Resolve(tokens.ToFlatTokenMap(), out _),
            r.Palette?.Schemes);

        return new ThemeBuildResult(
            effective,
            ExtraCss(r, themeId, heading, body, schemes),
            googleUrl,
            selfHost ? google : [],
            ThemeContrastChecker.Check(palette, r.Colors),
            schemes);
    }

    /// <summary>The Google Fonts stylesheet for a recipe's fonts (used when copying fonts to this site).</summary>
    public static string? GoogleStylesheetUrl(ThemeRecipe recipe)
    {
        ThemeRecipe r = recipe.Normalize();
        return ThemeFontCatalog.GoogleStylesheetUrl(FontWeights(
            r,
            new[] { RoleFont(r.Fonts, r.Fonts.Heading), RoleFont(r.Fonts, r.Fonts.Body) }
                .Concat(LibraryFonts(r))
                .Where(f => f.Source == ThemeFont.SourceGoogle)
                .DistinctBy(f => f.Id)));
    }

    /// <summary>
    /// The face a role actually uses: a Font Library entry when the role names one, otherwise the catalogue
    /// font it names. This is what makes a library entry pickable for headings and body text, so a face added
    /// once is reused rather than described again field by field (V1 issue #434).
    /// </summary>
    internal static ThemeFont RoleFont(RecipeFonts fonts, RecipeFont role) =>
        (fonts.Library ?? []).FirstOrDefault(f => string.Equals(f.Id, role.Id, StringComparison.Ordinal)) is { } entry
            ? entry.Resolve()
            : role.Resolve();

    /// <summary>The families named by the theme's Font Library (V1 issue #434); empty when it has none.</summary>
    private static IEnumerable<ThemeFont> LibraryFonts(ThemeRecipe r) =>
        (r.Fonts.Library ?? []).Select(f => f.Resolve());

    /// <summary>
    /// The weights to load per font: the heading weight, plus a light body weight when chosen, plus every
    /// weight the Font Library asks for — a library entry names its own cut, so that weight has to be fetched
    /// or the browser synthesises it.
    /// </summary>
    private static IEnumerable<(ThemeFont Font, int Weight)> FontWeights(ThemeRecipe r, IEnumerable<ThemeFont> fonts)
    {
        ThemeFont body = RoleFont(r.Fonts, r.Fonts.Body);
        foreach (ThemeFont font in fonts)
        {
            yield return (font, r.Type.HeadingWeight);
            if (r.Type.BodyWeight is { } bodyWeight && font.Id == body.Id)
            {
                yield return (font, BodyWeightValue(bodyWeight));
            }

            foreach (RecipeLibraryFont entry in r.Fonts.Library ?? [])
            {
                if (!entry.IsCustom && string.Equals(entry.Family, font.Id, StringComparison.OrdinalIgnoreCase))
                {
                    yield return (font, entry.Weight);
                }
            }
        }
    }

    private static int BodyWeightValue(string bodyWeight) => bodyWeight switch { "light" => 300, "medium" => 500, _ => 400 };

    /// <summary>Weight of a text role an editor picks by name (bold text, table headers).</summary>
    private static int TextWeightValue(string weight) => weight switch { "semibold" => 600, "bold" => 700, _ => 400 };

    // ------------------------------------------------------------------ colours

    /// <summary>Every colour the theme uses, derived from the editor's few choices.</summary>
    internal sealed record Palette(
        string Primary,
        string PrimaryHover,
        string PrimaryActive,
        string OnPrimary,
        string Secondary,
        string SecondaryHover,
        string Accent,
        string AccentHover,
        string Page,
        string Surface,
        string SurfaceSecondary,
        string SurfaceMuted,
        string Dark,
        string OnDark,
        string Text,
        string TextSecondary,
        string TextMuted,
        string Heading,
        string Link,
        string LinkHover,
        string Border,
        string BorderStrong,
        string BorderSubtle)
    {
        public ColorPalette ToColorPalette() => new(
            Background: Page,
            Surface: Surface,
            Foreground: Text,
            Muted: TextMuted,
            Border: Border,
            Accent: Accent,
            AccentForeground: ColorMath.BestOn(Accent),
            Brand: new BrandColorTokens(Primary, PrimaryHover, PrimaryActive, Secondary, SecondaryHover, Accent, AccentHover),
            Surfaces: new SurfaceColorTokens(Page, Surface, SurfaceSecondary, Surface, SurfaceMuted, Dark),
            Text: new TextColorTokens(Text, TextSecondary, TextMuted, OnDark, Link, LinkHover, Heading),
            Borders: new BorderColorTokens(Border, BorderStrong, BorderSubtle, Link),
            Status: StatusColorTokens.NeutralDefaults,
            Buttons: new ButtonColorTokens(
                PrimaryBackground: Primary,
                PrimaryForeground: OnPrimary,
                PrimaryHover: PrimaryHover,
                SecondaryBackground: SurfaceSecondary,
                SecondaryForeground: Text,
                OutlineBorder: Primary,
                DisabledBackground: SurfaceMuted,
                DisabledForeground: TextMuted));
    }

    internal static Palette BuildPalette(RecipeColors c)
    {
        string primary = c.Primary;
        string page = c.Background switch
        {
            "white" => "#FFFFFF",
            "warm" => "#FFFBF5",
            "cool" => "#F8FAFC",
            "tinted" => ColorMath.Mix("#FFFFFF", primary, 0.035),
            _ => c.Background,
        };
        bool darkPage = ColorMath.IsDark(page);
        string surface = darkPage ? ColorMath.Lighten(page, 0.06) : (c.Background == "white" ? "#FFFFFF" : ColorMath.Lighten(page, 0.6));
        string surfaceSecondary = c.Background == "warm"
            ? ColorMath.Mix(page, "#E8D9C3", 0.35)
            : ColorMath.Mix(page, primary, darkPage ? 0.14 : 0.06);
        string surfaceMuted = ColorMath.Mix(page, primary, darkPage ? 0.22 : 0.12);

        // Text: near-black with a hint of the brand hue, always very readable on the page.
        string text = c.Text ?? ColorMath.EnsureContrast(darkPage ? "#F5F5F7" : ColorMath.Mix(NearBlack, primary, 0.08), page, 12);
        string textSecondary = ColorMath.EnsureContrast(ColorMath.Mix(text, page, 0.22), page, 7);
        // Muted text is used on the subtle section surfaces as well as on the page, so it is held to 4.5:1 against
        // each of them (WCAG 1.4.3). Each step only moves the colour further from the surfaces, so the last one
        // keeps the guarantees of the ones before it.
        string textMuted = ColorMath.EnsureContrast(
            ColorMath.EnsureContrast(
                ColorMath.EnsureContrast(ColorMath.Mix(text, page, 0.42), page, 4.5),
                surfaceSecondary,
                4.5),
            surfaceMuted,
            4.5);
        string heading = c.Heading ?? text;

        // The primary colour as text (links, eyebrows, outline buttons), also on the subtle section surface and on a
        // band tinted with the primary itself.
        string OnSurfaces(string colour)
        {
            foreach (string behind in new[] { page, surface, surfaceSecondary, ColorMath.Mix(page, primary, 0.08) })
            {
                colour = ColorMath.EnsureContrast(colour, behind, 4.5);
            }

            return colour;
        }

        string link = OnSurfaces(primary);
        string secondary = c.Secondary ?? ColorMath.Mix(primary, text, 0.55);
        string accent = c.Accent ?? c.Secondary ?? ColorMath.Mix(primary, "#F59E0B", 0.35);
        string primaryHover = c.PrimaryHover ?? ColorMath.Shade(primary, 0.14);
        string linkHover = c.LinkHover ?? OnSurfaces(ColorMath.Shade(link, 0.18));

        string dark = c.Dark ?? ColorMath.EnsureContrast(ColorMath.Mix(primary, NearBlack, 0.72), "#FFFFFF", 12);
        string onDark = ColorMath.EnsureContrast("#F8FAFC", dark, 7);

        return new Palette(
            Primary: primary,
            PrimaryHover: primaryHover,
            PrimaryActive: ColorMath.Shade(primary, 0.24),
            OnPrimary: ColorMath.BestOn(primary),
            Secondary: secondary,
            SecondaryHover: ColorMath.Shade(secondary, 0.14),
            Accent: accent,
            AccentHover: ColorMath.Shade(accent, 0.14),
            Page: page,
            Surface: surface,
            SurfaceSecondary: surfaceSecondary,
            SurfaceMuted: surfaceMuted,
            Dark: dark,
            OnDark: onDark,
            Text: text,
            TextSecondary: textSecondary,
            TextMuted: textMuted,
            Heading: heading,
            Link: link,
            LinkHover: linkHover,
            Border: ColorMath.Mix(page, text, 0.16),
            BorderStrong: ColorMath.Mix(page, text, 0.38),
            BorderSubtle: ColorMath.Mix(page, text, 0.09));
    }

    private static ColorPalette BuildDarkPalette(Palette light)
    {
        string page = ColorMath.Mix(NearBlack, light.Primary, 0.06);
        Palette dark = BuildPalette(new RecipeColors
        {
            Primary = ColorMath.EnsureContrast(light.Primary, page, 4.5),
            Secondary = light.Secondary,
            Accent = light.Accent,
            Background = page,
            Dark = ColorMath.Lighten(page, 0.1),
        });
        return dark.ToColorPalette() with { Status = StatusColorTokens.NeutralDarkDefaults };
    }

    // ------------------------------------------------------------------ type

    private static TypographyScale Typography(RecipeType t, ThemeFont heading, ThemeFont body)
    {
        double ratio = t.Scale switch { "compact" => 1.2, "dramatic" => 1.333, _ => 1.25 };
        double basePx = t.BaseSize;
        string lineHeight = t.LineHeight switch { "tight" => "1.45", "relaxed" => "1.75", _ => "1.6" };
        int bold = Math.Max(t.HeadingWeight, 600);

        // Heading line height (Advanced): every level keeps its graded value, tighter or looser as a whole. The levels
        // set their own line height, which the heading tags read before the theme-wide one, so the choice has to be
        // applied here or it never shows.
        double HeadingLh(double lh) => Math.Round(t.HeadingLineHeight switch { "tight" => lh * 0.92, "relaxed" => lh * 1.12, _ => lh }, 2);

        // Each level is one step of the modular scale, capped so the "dramatic" scale stays elegant on desktops.
        TypographyRole Heading(int step, double maxRem, double lh, string letterSpacing, double minFactor) =>
            new(Fluid(Math.Min(basePx * Math.Pow(ratio, step), maxRem * 16), minFactor), t.HeadingWeight, Num(HeadingLh(lh)), letterSpacing, null, "none");

        Dictionary<string, TypographyRole> roles = new(TypographyScale.NeutralDefaults.ResolvedRoles, StringComparer.Ordinal)
        {
            [DesignTokenIds.TypeDisplayXl] = Heading(6, 5.5, 1.08, "-0.02em", 0.55),
            [DesignTokenIds.TypeDisplayL] = Heading(5, 4, 1.12, "-0.015em", 0.62),
            [DesignTokenIds.TypeH1] = Heading(4, 3.25, 1.18, "-0.01em", 0.68),
            [DesignTokenIds.TypeH2] = Heading(3, 2.5, 1.22, "-0.01em", 0.76),
            [DesignTokenIds.TypeH3] = Heading(2, 1.875, 1.3, "0", 0.86),
            [DesignTokenIds.TypeH4] = Heading(1, 1.5, 1.35, "0", 0.94),
            [DesignTokenIds.TypeH5] = new(Rem(basePx * 1.125), t.HeadingWeight, Num(HeadingLh(1.4)), "0", null, "none"),
            [DesignTokenIds.TypeH6] = new(Rem(basePx), t.HeadingWeight, Num(HeadingLh(1.4)), "0.04em", "uppercase", "none"),
            [DesignTokenIds.TypeBodyLarge] = new(Rem(basePx * 1.125), 400, lineHeight, "0", null, "none"),
            [DesignTokenIds.TypeBody] = new(Rem(basePx), 400, lineHeight, "0", null, "none"),
            [DesignTokenIds.TypeBodySmall] = new(Rem(basePx * 0.875), 400, "1.5", "0", null, "none"),
            [DesignTokenIds.TypeCaption] = new(Rem(basePx * 0.75), 400, "1.4", "0.01em", null, "none"),
            [DesignTokenIds.TypeLabel] = new(Rem(basePx * 0.8125), 600, "1.3", "0.06em", "uppercase", "none"),
            [DesignTokenIds.TypeButton] = new(Rem(basePx * 0.9375), 600, "1.2", "0.01em", null, "none"),
        };

        return TypographyScale.NeutralDefaults with
        {
            SansFamily = body.Stack,
            DisplayFamily = heading.Stack,
            BodyFamily = body.Stack,
            HeadingFamily = heading.Stack,
            BaseSize = Rem(basePx),
            LargeSize = Rem(basePx * 1.125),
            ExtraLargeSize = Rem(basePx * 1.5),
            RegularWeight = 400,
            BoldWeight = bold,
            BaseLineHeight = lineHeight,
            Roles = roles,
        };
    }

    /// <summary>Fluid size: <paramref name="minFactor"/> × size on small phones, growing to the full size at 80rem.</summary>
    private static string Fluid(double px, double minFactor)
    {
        double max = px / 16;
        double min = Math.Max(max * minFactor, 1);
        if (max - min < 0.05)
        {
            return Rem(px);
        }

        double slope = (max - min) / (80 - 22.5); // rem per rem of viewport
        double intercept = min - (slope * 22.5);
        return $"clamp({Num(min)}rem, {Num(intercept)}rem + {Num(slope * 100)}vw, {Num(max)}rem)";
    }

    // ------------------------------------------------------------------ shape and space

    internal static BorderRadiusScale Radii(string corners) => corners switch
    {
        "sharp" => new("0", "0", "0", "2px", "4px", "9999px"),
        "subtle" => new("0", "0.125rem", "0.25rem", "0.375rem", "0.5rem", "9999px"),
        "pill" => new("0", "0.75rem", "1.25rem", "2rem", "2.5rem", "9999px"),
        "rounded" => new("0", "0.5rem", "0.75rem", "1rem", "1.5rem", "9999px"),
        "extra" => new("0", "0.75rem", "1.25rem", "1.75rem", "2.5rem", "9999px"),
        _ => new("0", "0.25rem", "0.5rem", "0.75rem", "1rem", "9999px"),
    };

    private static ShadowScale Shadows(string style, string text) => style switch
    {
        "none" => new("none", "none", "none", "none", "none"),
        "strong" => new(
            "none",
            "0px 2px 4px " + ColorMath.WithAlpha(text, 0.14),
            "0px 8px 18px " + ColorMath.WithAlpha(text, 0.18),
            "0px 18px 40px " + ColorMath.WithAlpha(text, 0.24),
            "0px 28px 60px " + ColorMath.WithAlpha(text, 0.3)),
        _ => new(
            "none",
            "0px 1px 2px " + ColorMath.WithAlpha(text, 0.08),
            "0px 4px 12px " + ColorMath.WithAlpha(text, 0.1),
            "0px 12px 28px " + ColorMath.WithAlpha(text, 0.14),
            "0px 20px 44px " + ColorMath.WithAlpha(text, 0.18)),
    };

    /// <summary>
    /// Density scales the large steps (8 and up: sections); the spacing unit scales the small ones
    /// (inside components). Both at their defaults give the canonical scale.
    /// </summary>
    internal static SpacingScale Spacing(string density, string? unit = null, int? baseStep = null)
    {
        double f = density switch { "compact" => 0.8, "airy" => 1.25, _ => 1 };
        double u = unit switch { "compact" => 0.875, "roomy" => 1.125, _ => 1 };
        // The theme's own step, in rem: the one value the whole scale is built from (0.25rem = 4px by default).
        int px = Math.Clamp(baseStep ?? RecipeSpacing.CanonicalBaseStep, RecipeSpacing.MinBaseStep, RecipeSpacing.MaxBaseStep);
        double b = px / 16d;
        bool canonical = px == RecipeSpacing.CanonicalBaseStep;
        string S(int step) => step switch
        {
            0 => "0",
            < 8 => canonical && u == 1 ? SpacingScale.CanonicalRemMap[step] : Num(step * b * u) + "rem",
            _ => canonical && f == 1 ? SpacingScale.CanonicalRemMap[step] : Num(step * b * f) + "rem",
        };
        return new SpacingScale(S(1), S(2), S(3), S(4), S(6), S(8), S(0), S(10), S(12), S(16), S(20), S(24), S(32));
    }

    /// <summary>Page gutters by breakpoint: (phones, desktop, wide desktop).</summary>
    private static (string Base, string Desktop, string Wide) Gutters(string? gutter) => gutter switch
    {
        // An explicit none is a value: the content runs to the edge of the screen.
        "none" => ("0", "0", "0"),
        "tight" => ("0.75rem", "1rem", "1.25rem"),
        "roomy" => ("1.5rem", "2.5rem", "3.5rem"),
        _ => ("1rem", "1.5rem", "2rem"),
    };

    private static ContainerSettings Containers(string width, string? gutter)
    {
        ContainerSettings containers = width switch
        {
            "narrow" => new("36rem", "56rem", "68rem", "56rem", "76rem", "100%", "1rem"),
            "wide" => new("44rem", "72rem", "90rem", "72rem", "100rem", "100%", "1.25rem"),
            // Fluid: content spans the window, kept off the edges by the page gutter.
            "fluid" => new("48rem", "100%", "100%", "100%", "100%", "100%", "1rem"),
            _ => ContainerSettings.NeutralDefaults,
        };

        return gutter is null ? containers : containers with { HorizontalPadding = Gutters(gutter).Base };
    }

    /// <summary>The default responsive overrides, with the gutter scaled when the recipe chooses one.</summary>
    private static IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? ResponsiveOverrides(string? gutter)
    {
        if (gutter is null)
        {
            return null; // DesignTokens supplies its defaults.
        }

        (_, string desktop, string wide) = Gutters(gutter);
        return new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal)
        {
            [DesignTokenIds.BreakpointDesktop] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ContainerGutter] = desktop,
                [DesignTokenIds.LayoutGridGap] = "2rem",
            },
            [DesignTokenIds.BreakpointWideDesktop] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DesignTokenIds.ContainerGutter] = wide,
            },
        };
    }

    // ------------------------------------------------------------------ motion

    private static readonly IReadOnlyDictionary<string, string> Easings = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["standard"] = "ease",
        ["smooth"] = "cubic-bezier(0.4, 0, 0.2, 1)",
        ["snappy"] = "cubic-bezier(0.2, 0.8, 0.2, 1)",
        ["gentle"] = "cubic-bezier(0.25, 0.1, 0.25, 1)",
    };

    private static (string Fast, string Normal, string Slow) Durations(string speed) => speed switch
    {
        "instant" => ("0ms", "0ms", "0ms"),
        "fast" => ("100ms", "180ms", "280ms"),
        "slow" => ("220ms", "380ms", "600ms"),
        _ => ("150ms", "250ms", "400ms"),
    };

    private static MotionSettings? Motion(RecipeMotion? motion)
    {
        if (motion?.Speed is null && motion?.Easing is null)
        {
            return null; // DesignTokens supplies its defaults.
        }

        MotionSettings motionSettings = MotionSettings.NeutralDefaults;
        if (motion.Speed is { } speed)
        {
            (string fast, string normal, string slow) = Durations(speed);
            motionSettings = motionSettings with { DurationFast = fast, DurationNormal = normal, DurationSlow = slow };
        }

        if (motion.Easing is { } easing)
        {
            motionSettings = motionSettings with { EasingStandard = Easings[easing] };
        }

        return motionSettings;
    }

    /// <summary>
    /// Named breakpoint scales for Theme Designer 2.0. Null / unset keeps
    /// <see cref="BreakpointSettings.NeutralDefaults"/> so existing recipes are unchanged.
    /// </summary>
    internal static BreakpointSettings Breakpoints(RecipeBreakpoints? breakpoints) => breakpoints?.Preset switch
    {
        "compact" => new(
            Small: "36rem",
            Medium: "44rem",
            Large: "56rem",
            ExtraLarge: "72rem",
            Mobile: "0",
            Tablet: "36rem",
            Desktop: "56rem",
            WideDesktop: "72rem"),
        "wide" => new(
            Small: "48rem",
            Medium: "56rem",
            Large: "72rem",
            ExtraLarge: "90rem",
            Mobile: "0",
            Tablet: "48rem",
            Desktop: "72rem",
            WideDesktop: "90rem"),
        _ => BreakpointSettings.NeutralDefaults,
    };

    // ------------------------------------------------------------------ semantic tokens

    private static string ElementRadius(string choice, bool fullPill = false) => choice switch
    {
        "sharp" => "0",
        "subtle" => "0.25rem",
        "soft" => "0.5rem",
        "rounded" => "1rem",
        "extra" => "1.75rem",
        "pill" => fullPill ? "9999px" : "2rem",
        "leaf" => "1.5rem 0",
        _ => "0.5rem",
    };

    private static string ShadowPreset(string preset, ShadowScale scale, string text) => preset switch
    {
        "none" => "none",
        "subtle" => scale.Small,
        "soft" => scale.Medium,
        "elevated" => scale.Large,
        "floating" => scale.Elevated,
        _ => "0px 24px 48px " + ColorMath.WithAlpha(text, 0.3), // strong
    };

    private static string NextShadow(string preset) => preset switch
    {
        "none" => "none",
        "subtle" => "soft",
        "soft" => "elevated",
        "elevated" => "floating",
        _ => "strong",
    };

    /// <summary>
    /// The semantic token values for the choices a recipe makes (none for a schema 1 recipe). Every value
    /// is checked against <see cref="SemanticTokens"/>, so an invalid mapping fails tests, not websites.
    /// </summary>
    internal static IEnumerable<(string Id, string Value)> SemanticValues(ThemeRecipe r, SpacingScale space, ShadowScale shadows, string text, ContainerSettings? containers = null)
    {
        List<(string, string)> values = [];
        void Add(string id, string value)
        {
            if (!SemanticTokens.IsValid(id, value))
            {
                throw new InvalidOperationException($"Theme Designer produced an invalid value '{value}' for {id}.");
            }

            values.Add((id, value));
        }

        if (r.Spacing is { } sp)
        {
            if (sp.Section is { } section)
            {
                Add(SemanticTokens.SectionSpace, space.ResolveStep(section switch { "none" => 0, "compact" => 12, "spacious" => 20, "extra" => 24, _ => 16 }));
            }

            if (sp.Mobile is { } mobile)
            {
                Add(SemanticTokens.SectionMobileFactor, mobile switch { "same" => "1", "compact" => "0.55", _ => "0.7" });
            }

            if (sp.CardPadding is { } padding)
            {
                (int normal, int large) = padding switch { "none" => (0, 0), "compact" => (4, 6), "spacious" => (8, 10), _ => (6, 8) };
                Add(SemanticTokens.CardPadding, space.ResolveStep(normal));
                Add(SemanticTokens.CardPaddingLarge, space.ResolveStep(large));
            }

            if (sp.Gap is { } gap)
            {
                (int cardGap, int columns) = gap switch { "none" => (0, 0), "tight" => (4, 6), "loose" => (8, 12), _ => (6, 8) };
                Add(SemanticTokens.CardGap, space.ResolveStep(cardGap));
                Add(SemanticTokens.ColumnsGap, space.ResolveStep(columns));
            }

            if (sp.Rhythm is { } rhythm)
            {
                Add(SemanticTokens.StackGap, space.ResolveStep(rhythm switch { "none" => 0, "tight" => 6, "relaxed" => 12, _ => 8 }));
            }
        }

        containers ??= ContainerSettings.NeutralDefaults;
        if (r.Layout.SectionWidth is { } sectionWidth)
        {
            Add(SemanticTokens.SectionWidth, sectionWidth switch
            {
                "standard" => containers.ResolvedStandard,
                "extra-wide" => containers.ResolvedExtraWide,
                "full" => "100%",
                _ => containers.Wide,
            });
        }

        if (r.Layout.HeadingAlign is { } headingAlign)
        {
            Add(SemanticTokens.SectionHeaderAlign, headingAlign);
            Add(SemanticTokens.SectionHeaderMargin, headingAlign == "center" ? "auto" : "0");
            // start / end keep margin 0; centre uses auto so the header block itself centres.
        }

        RecipeShape shape = r.Shape;
        if (shape.Cards is { } cards)
        {
            Add(SemanticTokens.CardRadius, ElementRadius(cards));
        }

        if (shape.Images is { } images)
        {
            Add(SemanticTokens.ImageRadius, ElementRadius(images));
        }

        if (shape.Inputs is { } inputs)
        {
            Add(SemanticTokens.InputRadius, ElementRadius(inputs, fullPill: true));
        }

        if (shape.Dropdowns is { } dropdowns)
        {
            Add(SemanticTokens.DropdownRadius, ElementRadius(dropdowns));
        }

        if (shape.BorderWidth is { } border)
        {
            Add(SemanticTokens.BorderWidth, border switch { "none" => "0", "medium" => "2px", "thick" => "3px", _ => "1px" });
        }

        if (shape.CardShadow is { } cardShadow)
        {
            Add(SemanticTokens.CardShadow, ShadowPreset(cardShadow, shadows, text));
            Add(SemanticTokens.CardShadowHover, ShadowPreset(NextShadow(cardShadow), shadows, text));
        }

        if (shape.DropdownShadow is { } dropdownShadow)
        {
            Add(SemanticTokens.DropdownShadow, ShadowPreset(dropdownShadow, shadows, text));
        }

        if (shape.HeaderShadow is { } headerShadow)
        {
            Add(SemanticTokens.HeaderShadow, ShadowPreset(headerShadow, shadows, text));
        }

        RecipeType type = r.Type;
        if (type.HeadingLineHeight is { } headingLineHeight)
        {
            Add(SemanticTokens.HeadingLineHeight, headingLineHeight switch { "tight" => "1.1", "relaxed" => "1.35", _ => "1.2" });
        }

        if (type.HeadingTracking is { } headingTracking)
        {
            Add(SemanticTokens.HeadingLetterSpacing, headingTracking switch { "tight" => "-0.02em", "wide" => "0.02em", _ => "normal" });
        }

        if (type.BodyTracking is { } bodyTracking)
        {
            Add(SemanticTokens.BodyLetterSpacing, bodyTracking == "wide" ? "0.01em" : "normal");
        }

        if (type.BodyWeight is { } bodyWeight)
        {
            Add(SemanticTokens.BodyWeight, BodyWeightValue(bodyWeight).ToString(CultureInfo.InvariantCulture));
        }

        if (type.StrongWeight is { } strongWeight)
        {
            Add(SemanticTokens.StrongWeight, TextWeightValue(strongWeight).ToString(CultureInfo.InvariantCulture));
        }

        if (type.TableHeadWeight is { } tableHeadWeight)
        {
            Add(SemanticTokens.TableHeadWeight, TextWeightValue(tableHeadWeight).ToString(CultureInfo.InvariantCulture));
        }

        if (type.ListIndent is { } listIndent)
        {
            Add(SemanticTokens.ListIndent, listIndent switch { "compact" => "1em", "wide" => "1.75em", _ => "1.25em" });
        }

        if (type.ListItemSpace is { } listItemSpace)
        {
            Add(SemanticTokens.ListItemSpace, listItemSpace switch { "tight" => "0.2em", "relaxed" => "0.6em", _ => "0.35em" });
        }

        if (type.LinkUnderline is { } linkUnderline)
        {
            Add(SemanticTokens.LinkDecoration, linkUnderline);
        }

        if (type.ParagraphSpacing is { } paragraphs)
        {
            int step = paragraphs switch { "compact" => 3, "relaxed" => 6, _ => 4 };
            Add(SemanticTokens.ParagraphSpace, space.ResolveStep(step));
            Add(SemanticTokens.HeadingSpace, space.ResolveStep(step));
        }

        if (r.Motion is { } motion)
        {
            if (motion.Speed is { } speed)
            {
                (string fast, string normal, string slow) = Durations(speed);
                Add(SemanticTokens.MotionHover, normal);
                Add(SemanticTokens.MotionMenu, fast);
                Add(SemanticTokens.MotionReveal, slow);
            }

            if (motion.Easing is { } easing)
            {
                Add(SemanticTokens.MotionEasing, Easings[easing]);
            }

            if (motion.HoverLift is { } lift)
            {
                Add(SemanticTokens.HoverLift, lift switch { "none" => "0", "subtle" => "-1px", "strong" => "-4px", _ => "-2px" });
            }
        }

        return values;
    }

    // ------------------------------------------------------------------ extra CSS

    private static string ExtraCss(ThemeRecipe r, string themeId, ThemeFont heading, ThemeFont body, IReadOnlyList<ResolvedColorScheme>? schemes = null)
    {
        StringBuilder css = new();
        foreach ((RecipeFont font, ThemeFont resolved) in new[] { (r.Fonts.Heading, heading), (r.Fonts.Body, body) }.DistinctBy(f => f.Item2.Id))
        {
            if (resolved.Source != ThemeFont.SourceCustom || font.Files is not { Count: > 0 } files)
            {
                continue;
            }

            foreach (RecipeFontFile file in files)
            {
                string format = file.Url.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase) ? "woff2" : "woff";
                css.Append("@font-face{font-family:\"").Append(resolved.Name).Append("\";src:url(\"").Append(file.Url)
                    .Append("\") format(\"").Append(format).Append("\");font-weight:").Append(file.Weight.ToString(CultureInfo.InvariantCulture))
                    .Append(";font-style:").Append(file.Style).Append(";font-display:swap}\n");
            }
        }

        // V1 issue #434: the Font Library. Every custom entry brings its own @font-face rules, and every entry
        // gets a variable so a typography role can name it without repeating the family and its fallback.
        if (r.Fonts.Library is { Count: > 0 } library)
        {
            StringBuilder vars = new();
            foreach (RecipeLibraryFont entry in library)
            {
                ThemeFont resolved = entry.Resolve();
                // The id is already lowercase and hyphen-safe (umbfy-f-<key>), so it is the variable's own name.
                vars.Append("--").Append(entry.Id).Append(':').Append(resolved.Stack).Append(';');

                if (!entry.IsCustom || entry.Files is not { Count: > 0 } entryFiles)
                {
                    continue;
                }

                foreach (RecipeFontFile file in entryFiles)
                {
                    string entryFormat = file.Url.EndsWith(".woff2", StringComparison.OrdinalIgnoreCase) ? "woff2" : "woff";
                    css.Append("@font-face{font-family:\"").Append(resolved.Name).Append("\";src:url(\"").Append(file.Url)
                        .Append("\") format(\"").Append(entryFormat).Append("\");font-weight:")
                        .Append(file.Weight.ToString(CultureInfo.InvariantCulture))
                        .Append(";font-style:").Append(file.Style).Append(";font-display:swap}\n");
                }
            }

            css.Append("[data-umbfy-theme=\"").Append(themeId).Append("\"]{").Append(vars).Append("}\n");
        }

        // SK-08.12: custom colour schemes (values + the class that applies them; built-ins come with every theme).
        IReadOnlyList<ResolvedColorScheme> resolvedSchemes = schemes ?? [];
        List<ResolvedColorScheme> custom =
        [
            .. resolvedSchemes.Where(s => !s.BuiltIn),
            .. SectionSurfaceColours.For(r.Sections, resolvedSchemes),
        ];
        if (custom.Count > 0)
        {
            css.Append("[data-umbfy-theme=\"").Append(themeId).Append("\"]{").Append(ColorSchemes.Declarations(custom)).Append("}\n");
            foreach (ResolvedColorScheme scheme in custom)
            {
                css.Append(ColorSchemes.ClassRule(scheme.Id)).Append('\n');
            }
        }

        // V1 issue #434: typography set role by role, after the library's variables so a role can name one.
        css.Append(TypographyRoleCss.Css(r.Type.Roles, themeId, Breakpoints(r.Breakpoints)));

        css.Append(ButtonStyleCatalog.Css(r.Buttons));
        css.Append(TextStyleCatalog.Css(r.Text));
        css.Append(SectionStyleCatalog.Css(r.Sections, r.Buttons));
        css.Append(ChromeAppearanceCss.Css(r.Header, r.Footer, themeId, schemes, r.Buttons));

        if (r.Overrides is { Count: > 0 } overrides)
        {
            css.Append("[data-umbfy-theme=\"").Append(themeId).Append("\"]{");
            foreach ((string id, string value) in overrides.OrderBy(o => o.Key, StringComparer.Ordinal))
            {
                if (IsValidOverride(id, value))
                {
                    css.Append("--").Append(CssVariableGenerator.ToCssName(id)).Append(':').Append(value).Append(';');
                }
            }

            css.Append("}\n");
        }

        ThemeCustomCss.Append(css, themeId, r.CustomCss);

        return css.ToString();
    }

    /// <summary>Advanced overrides: the value must match the kind of token (colour, length, shadow or font).</summary>
    public static bool IsValidOverride(string tokenId, string value)
    {
        if (SemanticTokens.IsSemantic(tokenId))
        {
            return SemanticTokens.IsValid(tokenId, value);
        }

        if (!DesignTokenIds.All.Contains(tokenId, StringComparer.Ordinal) || CssValueValidation.ContainsUnsafeCss(value))
        {
            return false;
        }

        return tokenId switch
        {
            _ when tokenId.StartsWith("color.", StringComparison.Ordinal) || tokenId == DesignTokenIds.FocusRingColor => CssValueValidation.IsColor(value),
            _ when tokenId.StartsWith("shadow.", StringComparison.Ordinal) => value == "none" || CssValueValidation.IsBoxShadow(value),
            _ when tokenId.StartsWith("font.family", StringComparison.Ordinal) => CssValueValidation.IsFontStack(value),
            _ when tokenId.StartsWith("type.", StringComparison.Ordinal) => CssValueValidation.IsFontSize(value),
            _ => value == "0" || CssValueValidation.IsCssLength(value),
        };
    }

    /// <summary>CSS length for the header/footer logo (theme default 2.5rem / medium).</summary>
    internal static string LogoHeight(RecipeLogo? logo) => logo?.Height is int px
        ? Rem(px)
        : logo?.Size switch
        {
            "small" => "2rem",
            "large" => "3.25rem",
            "xlarge" => "4.5rem",
            _ => "2.5rem",
        };

    private static string Rem(double px) => Num(px / 16) + "rem";

    private static string Num(double value) => Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);
}
