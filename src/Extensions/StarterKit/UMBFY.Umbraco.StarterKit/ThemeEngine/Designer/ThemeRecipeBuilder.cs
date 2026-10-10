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
public sealed record ThemeBuildResult(
    EffectiveTheme Effective,
    string ExtraCss,
    string? GoogleFontsUrl,
    IReadOnlyList<ThemeFont> SelfHostedGoogleFonts,
    IReadOnlyList<ContrastCheck> Contrast)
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

    private const string NearBlack = "#0B0D12";

    public static string ThemeIdFor(Guid themeNodeKey) => "umbfy.design." + themeNodeKey.ToString("N");

    public static ThemeBuildResult Build(ThemeRecipe recipe, string themeId, string name)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ThemeRecipe r = recipe.Normalize();

        Palette palette = BuildPalette(r.Colors);
        ColorPalette light = palette.ToColorPalette();
        ColorPalette dark = r.DarkMode == "auto" ? BuildDarkPalette(palette) : light;

        ThemeFont heading = r.Fonts.Heading.Resolve();
        ThemeFont body = r.Fonts.Body.Resolve();

        BorderRadiusScale radii = Radii(r.Shape.Corners);
        DesignTokens tokens = DesignTokens.CreateNeutralDefaults() with
        {
            Colors = light,
            DarkColors = dark,
            Typography = Typography(r.Type, heading, body),
            Spacing = Spacing(r.Layout.Density),
            Containers = Containers(r.Layout.Width),
            Radii = radii,
            Shadows = Shadows(r.Shape.Shadows, palette.Text),
            FocusRingColor = palette.Link,
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [ButtonRadiusToken] = r.Shape.Buttons switch
                {
                    "square" => "0",
                    "pill" => "9999px",
                    _ => r.Shape.Corners == "sharp" ? "0.375rem" : radii.Medium,
                },
                [ButtonTextTransformToken] = r.Shape.ButtonCase == "uppercase" ? "uppercase" : "none",
                [HeadingTextTransformToken] = r.Type.UppercaseHeadings ? "uppercase" : "none",
            },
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
            configuration.ResolvedComponentPresets,
            configuration.ResolvedButtonPresets);

        List<ThemeFont> google = new[] { heading, body }.Where(f => f.Source == ThemeFont.SourceGoogle).DistinctBy(f => f.Id).ToList();
        bool selfHost = r.Fonts.Hosting == "self";
        string? googleUrl = selfHost ? null : ThemeFontCatalog.GoogleStylesheetUrl(google.Select(f => (f, r.Type.HeadingWeight)));

        return new ThemeBuildResult(
            effective,
            ExtraCss(r, themeId, heading, body),
            googleUrl,
            selfHost ? google : [],
            ThemeContrastChecker.Check(palette, r.Colors));
    }

    /// <summary>The Google Fonts stylesheet for a recipe's fonts (used when copying fonts to this site).</summary>
    public static string? GoogleStylesheetUrl(ThemeRecipe recipe)
    {
        ThemeRecipe r = recipe.Normalize();
        return ThemeFontCatalog.GoogleStylesheetUrl(new[] { r.Fonts.Heading.Resolve(), r.Fonts.Body.Resolve() }
            .Where(f => f.Source == ThemeFont.SourceGoogle)
            .DistinctBy(f => f.Id)
            .Select(f => (f, r.Type.HeadingWeight)));
    }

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
            Text: new TextColorTokens(Text, TextSecondary, TextMuted, OnDark, Link, LinkHover),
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
        string textMuted = ColorMath.EnsureContrast(ColorMath.Mix(text, page, 0.42), page, 4.5);

        string link = ColorMath.EnsureContrast(primary, page, 4.5);
        string secondary = c.Secondary ?? ColorMath.Mix(primary, text, 0.55);
        string accent = c.Accent ?? c.Secondary ?? ColorMath.Mix(primary, "#F59E0B", 0.35);

        string dark = c.Dark ?? ColorMath.EnsureContrast(ColorMath.Mix(primary, NearBlack, 0.72), "#FFFFFF", 12);
        string onDark = ColorMath.EnsureContrast("#F8FAFC", dark, 7);

        return new Palette(
            Primary: primary,
            PrimaryHover: ColorMath.Shade(primary, 0.14),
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
            Link: link,
            LinkHover: ColorMath.EnsureContrast(ColorMath.Shade(link, 0.18), page, 4.5),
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

        // Each level is one step of the modular scale, capped so the "dramatic" scale stays elegant on desktops.
        TypographyRole Heading(int step, double maxRem, double lh, string letterSpacing, double minFactor) =>
            new(Fluid(Math.Min(basePx * Math.Pow(ratio, step), maxRem * 16), minFactor), t.HeadingWeight, Num(lh), letterSpacing, null, "none");

        Dictionary<string, TypographyRole> roles = new(TypographyScale.NeutralDefaults.ResolvedRoles, StringComparer.Ordinal)
        {
            [DesignTokenIds.TypeDisplayXl] = Heading(6, 5.5, 1.08, "-0.02em", 0.55),
            [DesignTokenIds.TypeDisplayL] = Heading(5, 4, 1.12, "-0.015em", 0.62),
            [DesignTokenIds.TypeH1] = Heading(4, 3.25, 1.18, "-0.01em", 0.68),
            [DesignTokenIds.TypeH2] = Heading(3, 2.5, 1.22, "-0.01em", 0.76),
            [DesignTokenIds.TypeH3] = Heading(2, 1.875, 1.3, "0", 0.86),
            [DesignTokenIds.TypeH4] = Heading(1, 1.5, 1.35, "0", 0.94),
            [DesignTokenIds.TypeH5] = new(Rem(basePx * 1.125), t.HeadingWeight, "1.4", "0", null, "none"),
            [DesignTokenIds.TypeH6] = new(Rem(basePx), t.HeadingWeight, "1.4", "0.04em", "uppercase", "none"),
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

    private static SpacingScale Spacing(string density)
    {
        double f = density switch { "compact" => 0.8, "airy" => 1.25, _ => 1 };
        string S(int step) => step < 8 ? SpacingScale.CanonicalRemMap[step] : Num(step * 0.25 * f) + "rem";
        return new SpacingScale(S(1), S(2), S(3), S(4), S(6), S(8), S(0), S(10), S(12), S(16), S(20), S(24), S(32));
    }

    private static ContainerSettings Containers(string width) => width switch
    {
        "narrow" => new("36rem", "56rem", "68rem", "56rem", "76rem", "100%", "1rem"),
        "wide" => new("44rem", "72rem", "90rem", "72rem", "100rem", "100%", "1.25rem"),
        _ => ContainerSettings.NeutralDefaults,
    };

    // ------------------------------------------------------------------ extra CSS

    private static string ExtraCss(ThemeRecipe r, string themeId, ThemeFont heading, ThemeFont body)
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

        return css.ToString();
    }

    /// <summary>Advanced overrides: the value must match the kind of token (colour, length, shadow or font).</summary>
    public static bool IsValidOverride(string tokenId, string value)
    {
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

    private static string Rem(double px) => Num(px / 16) + "rem";

    private static string Num(double value) => Math.Round(value, 4).ToString("0.####", CultureInfo.InvariantCulture);
}
