using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// Text contrast (WCAG 1.4.3) of the site stylesheet. Each rule here was a measured failure: the colours come
/// from the theme, so the guard is on how a component combines them, not on the colours themselves.
/// </summary>
public sealed class ReadableTextTests
{
    private static readonly string Css = File.ReadAllText(Path.Combine(
            Root(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit", "Client", "public", "umbfy-site.css"))
        .Replace("\r\n", "\n", StringComparison.Ordinal);

    [Fact]
    public void CardsInADarkSection_DoNotStayWhiteUnderLightText()
    {
        Assert.Matches(
            new Regex(@":is\(\.umbfy-on-dark, \.umbfy-has-bg-image\) :is\(\.umbfy-card, \.umbfy-component--variant-cards \.umbfy-stat\)[^\n]*\{\n  background: rgb\(255 255 255 / var\(--umbfy-tint, \.06\)\);"),
            Css);
    }

    [Fact]
    public void TheLeadInALightPanelOfADarkBand_IsDarkToo()
    {
        // The lead is forced to the band's light colour (!important); in a Card, Elevated or Tinted panel, or a
        // floating one, that left it white on white (CTA Banner, 1.02:1).
        Assert.Matches(
            new Regex(@":is\(\.umbfy-on-dark, \.umbfy-has-bg-image\):not\(\.umbfy-component--hero\):is\(\.umbfy-cd--panel:is\(\.umbfy-cd--preset-card, \.umbfy-cd--preset-elevated, \.umbfy-cd--preset-tinted\), \.umbfy-cd--overlap-float\) > \.umbfy-container :is\(\.umbfy-lead[^{]*\{\n  color: var\(--umbfy-scheme-surface-fg, #0f172a\) !important;"),
            Css);
    }

    [Fact]
    public void ATransparentBackground_DropsTheBandsOwnColourAndItsLightText()
    {
        // CTA Banner and the Newsletter banner paint a band of their own when the block has no background. With a
        // transparent background chosen, the band went but its white text stayed (1.05:1 on the page).
        Assert.DoesNotMatch(new Regex(@"\.umbfy-component--cta-banner:not\(\.umbfy-has-bg\)"), Css);
        Assert.Contains(".umbfy-component--cta-banner:not(.umbfy-has-bg, .umbfy-bg-transparent, .umbfy-section-colours):not(.umbfy-cta-banner--backdrop) {", Css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-newsletter--banner:not(.umbfy-has-bg, .umbfy-bg-transparent, .umbfy-section-colours) {", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void ASectionStyleWithColours_ReplacesTheBuiltInBrandBand_AndItsInvertedButtons()
    {
        // ADR-0034: a Section style the editor picked for its colours paints the band; the CTA Banner's and the
        // Newsletter banner's own brand colour, and the buttons inverted on it, step aside.
        foreach (Match rule in Regex.Matches(Css, @"(?<sel>\.umbfy-(component--cta-banner|newsletter--banner):not\([^)]*\))"))
        {
            Assert.Contains("umbfy-section-colours", rule.Groups["sel"].Value, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void OnABrandBand_AButtonOnThemeDefault_IsInvertedLikePrimary()
    {
        // A button left on Theme default carries the Base Button class; on a brand band it was brand on brand.
        const string guard = ".umbfy-btn.umbfy-btn--primary:not([class*=\"umbfy-btn--umbfy-b\"]:not(.umbfy-btn--umbfy-button-default))";
        Assert.Contains(".umbfy-scheme--brand " + guard + " {", Css, StringComparison.Ordinal);
        Assert.Contains(":not(.umbfy-cta-banner--backdrop) " + guard + " {", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void OnADarkBand_TheLinkColourRoleFollowsTheBand()
    {
        // Text set to the Link colour role read the theme's link colour, 1:1 on a Brand band.
        Match onDark = Regex.Match(Css, @"\n\.umbfy-on-dark,\n\.umbfy-has-bg-image,[^{]*\{(?<body>[^}]*)\}");
        Assert.Contains("--umbfy-color-text-link: var(--umbfy-band-fg, var(--umbfy-color-text-inverse, #f8fafc));", onDark.Groups["body"].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void ALightPanelInADarkSection_TakesDarkTextBack()
    {
        Match rule = Regex.Match(Css, @":not\(\.umbfy-cd--preset-inverted\)\):not\([^{]*\.umbfy-cd--panel[^{]*\{(?<body>[^}]*)\}");
        Assert.True(rule.Success);
        foreach (string token in new[] { "primary", "secondary", "muted", "heading" })
        {
            Assert.Contains("--umbfy-color-text-" + token + ": var(--umbfy-scheme-surface-", rule.Groups["body"].Value, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData("umbfy-testimonial__role")]
    [InlineData("umbfy-pricing__period")]
    public void SmallText_IsNotFaded(string cssClass)
    {
        // Fading text on a brand colour takes it below 4.5:1, because the colour itself is only just dark enough.
        Assert.DoesNotMatch(new Regex(Regex.Escape(cssClass) + @"[^{}]*\{[^}]*opacity:"), Css);
    }

    [Theory]
    [InlineData("umbfy-case-study__category")]
    [InlineData("umbfy-process__label")]
    [InlineData("umbfy-faq__number")]
    [InlineData("umbfy-hero__eyebrow")]
    public void SmallAccentText_UsesTheReadablePrimary(string cssClass) =>
        Assert.Matches(new Regex(@"(?m)^\." + Regex.Escape(cssClass) + @" \{[^}]*color: [^;}]*var\(--umbfy-color-text-link, #2563eb\)"), Css);

    [Theory]
    [InlineData(".umbfy-team__list--cards .umbfy-team__member")]
    [InlineData(".umbfy-process__list--cards > .umbfy-process__step")]
    [InlineData(".umbfy-schedule__list--cards .umbfy-schedule__session")]
    [InlineData(":is(.umbfy-countdown--cards, .umbfy-countdown--split) .umbfy-countdown__unit")]
    [InlineData(".umbfy-icon-list--inline > li")]
    [InlineData(".umbfy-embed-frame")]
    public void AFrameInADarkSection_TakesItsTextColour(string selector) =>
        Assert.Matches(new Regex(@"(?m)^:is\(\.umbfy-on-dark, \.umbfy-has-bg-image\) :is\([^{]*" + Regex.Escape(selector) + @"[^{]*\{\n  background: rgb\(255 255 255 / var\(--umbfy-tint, \.06\)\);[^}]*color: inherit;"), Css);

    [Fact]
    public void AFormFieldInADarkSection_KeepsDarkTextOnItsWhiteBackground() =>
        Assert.Matches(new Regex(@"\.umbfy-field :is\(input:not\(\[type=""checkbox""\], \[type=""radio""\]\), textarea, select\)[^{]*\{\n  --umbfy-color-text-primary: var\(--umbfy-scheme-surface-fg"), Css);

    [Fact]
    public void NoTextRuleForDarkSections_FadesTheText()
    {
        // A coloured band is only just dark enough for its text; any opacity below 1 takes it under 4.5:1.
        foreach (Match rule in Regex.Matches(Css, @"(?m)^[^\n{]*umbfy-(on-dark|has-bg-image)[^\n{]*\{[^}\n]*color: inherit;[^}\n]*\}"))
        {
            // The cross for "not included" is a decorative mark with its own text alternative.
            Assert.False(rule.Value.Contains("opacity: .", StringComparison.Ordinal) && !rule.Value.Contains("mark--no", StringComparison.Ordinal), rule.Value);
        }
    }

    [Fact]
    public void ABadgeOnAColouredItem_OutranksTheItemsTextRule()
    {
        // A plan's "every p takes the item's colour" is more specific than one class; the badge then showed its text
        // in its own background colour.
        Assert.Contains(".umbfy-pricing__plan).umbfy-scheme .umbfy-badge.umbfy-badge.umbfy-badge,", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void AHeadingThatFollowsTheSection_CanTakeTheThemesAlignment()
    {
        HeadingValue follows = new("Selected work", Align: "auto");
        Assert.Contains("umbfy-heading--follow", follows.AlignClass, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-heading--follow", (follows with { Align = "start" }).AlignClass, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-heading--follow", (follows with { EyebrowAlign = "center" }).AlignClass, StringComparison.Ordinal);
        Assert.Contains(".umbfy-section-header > .umbfy-heading--follow { text-align: inherit; justify-items: var(--umbfy-section-header-align, start); }", Css, StringComparison.Ordinal);
    }

    [Fact]
    public void AnOutlineButton_DoesNotUseTheLinkColour()
    {
        // It keeps its light surface in a dark section, where the link colour turns light.
        Assert.Equal(DesignTokenIds.ColorButtonOutlineFg, ButtonStylePreset.Outline.ForegroundTokenId);
        Assert.Equal(DesignTokenIds.ColorButtonOutlineHover, ButtonStylePreset.Outline.HoverForegroundTokenId);
    }

    public static TheoryData<string> Presets()
    {
        TheoryData<string> ids = new();
        foreach (ThemeRecipePreset preset in ThemeRecipePresets.All)
        {
            ids.Add(preset.Id);
        }

        return ids;
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void ThePrimaryColourAsText_IsReadableOnEverySubtleSurface(string presetId)
    {
        RecipeColors colours = ThemeRecipePresets.Find(presetId)!.Recipe.Normalize().Colors;
        ThemeRecipeBuilder.Palette p = ThemeRecipeBuilder.BuildPalette(colours);
        foreach (string behind in new[] { p.Page, p.Surface, p.SurfaceSecondary, ColorMath.Mix(p.Page, p.Primary, 0.08) })
        {
            Assert.True(ColorMath.Contrast(p.Link, behind) >= 4.5, $"{p.Link} on {behind}");
            Assert.True(ColorMath.Contrast(p.LinkHover, behind) >= 4.5, $"{p.LinkHover} on {behind}");
        }

        // White or black text on the primary colour is the theme's choice, and a block follows it.
        Assert.True(ColorMath.Contrast(p.OnPrimary, p.Primary) >= 4.5);
    }

    [Fact]
    public void InvertedPanel_TakesTheDarkSurfaceTextColoursBack_FromABlocksLightBackground()
    {
        int at = Css.IndexOf(".umbfy-on-dark.umbfy-cd--panel.umbfy-cd--preset-inverted:not(.umbfy-scheme) > .umbfy-container {", StringComparison.Ordinal);
        Assert.True(at > 0);
        string rule = Css[at..Css.IndexOf('}', at)];
        foreach (string token in new[] { "--umbfy-band-fg", "--umbfy-color-text-primary", "--umbfy-color-text-muted", "--umbfy-color-text-heading", "--umbfy-color-text-link" })
        {
            Assert.Contains(token + ": var(--umbfy-color-text-inverse", rule, StringComparison.Ordinal);
        }
    }

    private static string Root()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
