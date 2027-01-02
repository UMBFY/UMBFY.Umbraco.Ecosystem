using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a section style lays out what sits inside the band — the vertical rhythm between a heading,
/// its text and its buttons, where the eyebrow sits, and whether the eyebrow carries a rule.
/// </summary>
public sealed class SectionStyleLayoutTests
{
    private const string BaseId = StyleRegistry.SectionDefaultId;

    private static string Css(RecipeSectionStyle style) =>
        SectionStyleCatalog.Css(new RecipeSections { NextId = 2, Styles = [style] }.Normalize());

    private static RecipeSectionStyle Style(
        string? gap = null, string? position = null, string? line = null) =>
        new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            Gap = gap,
            EyebrowPosition = position,
            EyebrowLine = line,
        }.NormalizeFields();

    // ------------------------------------------------------------------ inner spacing

    [Theory]
    [InlineData("none", "--umbfy-stack-gap:0;")]
    [InlineData("tight", "--umbfy-stack-gap:var(--umbfy-space-4, 1rem);")]
    [InlineData("normal", "--umbfy-stack-gap:var(--umbfy-space-8, 2rem);")]
    [InlineData("relaxed", "--umbfy-stack-gap:var(--umbfy-space-12, 3rem);")]
    public void InnerSpacing_SetsTheVariableTheStackAlreadyReads(string gap, string expected)
    {
        Assert.Contains(expected, Css(Style(gap: gap)), StringComparison.Ordinal);
    }

    /// <summary>None is a decision — no space at all — and empty is not a value (ADR-0022).</summary>
    [Fact]
    public void EmptyInnerSpacing_EmitsNothing_WhileNoneEmitsZero()
    {
        Assert.DoesNotContain("--umbfy-stack-gap", Css(Style()), StringComparison.Ordinal);
        Assert.Contains("--umbfy-stack-gap:0;", Css(Style(gap: "none")), StringComparison.Ordinal);
    }

    [Fact]
    public void AnUnknownInnerSpacing_IsDropped()
    {
        Assert.Null(Style(gap: "enormous").Gap);
    }

    // ------------------------------------------------------------------ the eyebrow

    [Fact]
    public void AnEyebrowBelow_ReordersItWithinTheHeading()
    {
        string css = Css(Style(position: "below"));

        Assert.Contains(
            ".umbfy-section-style--umbfy-s1 :is(.umbfy-eyebrow,.umbfy-hero__eyebrow){order:2;",
            css,
            StringComparison.Ordinal);
        Assert.Contains("margin-bottom:0;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void AnEyebrowAbove_IsTheDefault_AndEmitsNothing()
    {
        Assert.DoesNotContain("order:2", Css(Style(position: "above")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("above", "::before{", "margin-bottom:.35rem;")]
    [InlineData("below", "::after{", "margin-top:.35rem;")]
    public void AnEyebrowRule_IsDrawnWhereItWasAsked(string line, string pseudo, string margin)
    {
        string css = Css(Style(line: line));

        Assert.Contains(":is(.umbfy-eyebrow,.umbfy-hero__eyebrow)" + pseudo, css, StringComparison.Ordinal);
        Assert.Contains("background:currentColor;", css, StringComparison.Ordinal);
        Assert.Contains(margin, css, StringComparison.Ordinal);
    }

    [Fact]
    public void NoEyebrowRule_EmitsNothing()
    {
        Assert.DoesNotContain("::before", Css(Style(line: "none")), StringComparison.Ordinal);
        Assert.DoesNotContain("::after", Css(Style(line: "none")), StringComparison.Ordinal);
        Assert.DoesNotContain("::before", Css(Style()), StringComparison.Ordinal);
    }

    /// <summary>The rule takes the band's eyebrow colour, because it paints with currentColor.</summary>
    [Fact]
    public void TheEyebrowRule_FollowsTheEyebrowColour()
    {
        string css = Css(new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            EyebrowLine = "above",
            EyebrowColor = "#ff0000",
        }.NormalizeFields());

        Assert.Contains("background:currentColor;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-eyebrow-color:#ff0000;", css, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ inheritance and persistence

    [Fact]
    public void ANamedStyle_InheritsTheLayoutFromTheBase()
    {
        RecipeSectionStyle @base = new()
        {
            Id = BaseId,
            Name = SectionStyleCatalog.DefaultName,
            Gap = "relaxed",
            EyebrowPosition = "below",
            EyebrowLine = "above",
        };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, Style(gap: "tight"));

        // Its own spacing stands; the eyebrow settings come from the base.
        Assert.Equal("tight", resolved.Gap);
        Assert.Equal("below", resolved.EyebrowPosition);
        Assert.Equal("above", resolved.EyebrowLine);
    }

    [Fact]
    public void TheBasesLayout_RoundTripsThroughTheNativeFields()
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["sectionBaseGap"] = "relaxed",
            ["sectionBaseEyebrowPosition"] = "below",
            ["sectionBaseEyebrowLine"] = "above",
        };

        ThemeRecipe recipe = ThemeRecipeProjection.Project(values, null);
        RecipeSectionStyle @base = Assert.Single(recipe.Sections?.Styles ?? [], s => s.Id == BaseId);

        Assert.Equal("relaxed", @base.Gap);
        Assert.Equal("below", @base.EyebrowPosition);
        Assert.Equal("above", @base.EyebrowLine);

        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(recipe);
        Assert.Equal("relaxed", flat["sectionBaseGap"]);
        Assert.Equal("below", flat["sectionBaseEyebrowPosition"]);
        Assert.Equal("above", flat["sectionBaseEyebrowLine"]);
    }

    // ------------------------------------------------------------------ the band's own buttons

    private static string CssWithButtons(RecipeSectionStyle style, RecipeButtons? buttons) =>
        SectionStyleCatalog.Css(new RecipeSections { NextId = 2, Styles = [style] }.Normalize(), buttons);

    [Fact]
    public void ABandsButtonStyle_RestylesTheButtonsLeftOnThemeDefault_Only()
    {
        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            Buttons = "outline",
        }.NormalizeFields();

        string css = CssWithButtons(style, null);

        // ADR-0034: a button on "Theme default" carries the Base Button's class, and that is the one the band
        // restyles. A style picked on the button (Outline, Secondary, a theme style) is the editor's and stays.
        Assert.Contains(".umbfy-section-style--umbfy-s1 .umbfy-btn.umbfy-btn--umbfy-button-default{", css, StringComparison.Ordinal);
        Assert.DoesNotContain(":not([class*=\"umbfy-btn--umbfy-b\"])", css, StringComparison.Ordinal);
    }

    [Fact]
    public void ABandCanUseOneOfTheThemesOwnButtonStyles()
    {
        RecipeButtons buttons = new RecipeButtons
        {
            NextId = 2,
            Styles =
            [
                new RecipeButtonStyle
                {
                    Id = "umbfy-btn-1",
                    Name = "Quote CTA",
                    Base = "outline",
                    Scheme = "accent",
                    Shape = "pill",
                },
            ],
        }.Normalize();

        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            Buttons = "umbfy-btn-1",
        }.NormalizeFields();

        string css = CssWithButtons(style, buttons);
        int band = css.IndexOf(".umbfy-section-style--umbfy-s1 .umbfy-btn", StringComparison.Ordinal);

        Assert.True(band >= 0);
        Assert.Contains("border-radius:9999px;", css[band..], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("umbfy-s1")]
    [InlineData("not-a-style")]
    [InlineData("brand")]
    public void AValueThatIsNotAButtonStyle_IsDropped(string value)
    {
        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            Buttons = value,
        }.NormalizeFields();

        Assert.Null(style.Buttons);
        Assert.DoesNotContain(".umbfy-btn", CssWithButtons(style, null), StringComparison.Ordinal);
    }

    [Fact]
    public void ABandWithoutAButtonStyle_EmitsNoButtonRule()
    {
        Assert.DoesNotContain(".umbfy-btn", CssWithButtons(Style(gap: "tight"), null), StringComparison.Ordinal);
    }

    [Fact]
    public void ANamedStyle_InheritsTheBandButtonsFromTheBase()
    {
        RecipeSectionStyle @base = new() { Id = BaseId, Name = SectionStyleCatalog.DefaultName, Buttons = "ghost" };

        Assert.Equal("ghost", SectionStyleCatalog.Inherit(@base, Style()).Buttons);
    }

    [Fact]
    public void TheCss_IsDeterministic()
    {
        RecipeSectionStyle style = Style(gap: "tight", position: "below", line: "above");

        Assert.Equal(Css(style), Css(style));
    }
}
