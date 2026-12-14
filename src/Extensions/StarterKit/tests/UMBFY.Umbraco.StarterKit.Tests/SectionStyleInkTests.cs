using UMBFY.Umbraco.StarterKit.SiteBuilder.Design;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a section style owns the colours of the text roles inside its band — heading, body, muted,
/// eyebrow, link, link hover/focus, list marker and border. They are emitted as the role tokens the site
/// stylesheet already reads, on a class of their own so a block's own Background still replaces them.
/// </summary>
public sealed class SectionStyleInkTests
{
    private const string BaseId = StyleRegistry.SectionDefaultId;

    private static RecipeSectionStyle Ink(string id = "umbfy-s1") => new RecipeSectionStyle
    {
        Id = id,
        Name = "Inked",
        HeadingColor = "color.text.heading",
        TextColor = "#102030",
        MutedColor = "color.text.muted",
        EyebrowColor = "accent",
        LinkColor = "color.primary",
        LinkHoverColor = "color.primary-hover",
        MarkerColor = "#ff0000",
        BorderColor = "color.border.subtle",
    }.NormalizeFields();

    private static string Css(params RecipeSectionStyle[] styles) =>
        SectionStyleCatalog.Css(new RecipeSections { NextId = 2, Styles = [.. styles] }.Normalize());

    // ------------------------------------------------------------------ values are validated, never raw CSS

    [Theory]
    [InlineData("color.text.heading")]
    [InlineData("#abc")]
    [InlineData("#AABBCC")]
    [InlineData("accent")]
    public void AValidValue_IsKept(string value)
    {
        RecipeSectionStyle style = new RecipeSectionStyle { Id = "umbfy-s1", HeadingColor = value }.NormalizeFields();

        Assert.NotNull(style.HeadingColor);
    }

    [Theory]
    [InlineData("red; } body { display:none")]
    [InlineData("url(https://example.com/x.png)")]
    [InlineData("var(--anything)")]
    [InlineData("expression(alert(1))")]
    public void AnythingElse_IsDropped(string value)
    {
        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            HeadingColor = value,
            TextColor = value,
            MutedColor = value,
            EyebrowColor = value,
            LinkColor = value,
            LinkHoverColor = value,
            MarkerColor = value,
            BorderColor = value,
        }.NormalizeFields();

        Assert.Null(style.HeadingColor);
        Assert.Null(style.TextColor);
        Assert.Null(style.MutedColor);
        Assert.Null(style.EyebrowColor);
        Assert.Null(style.LinkColor);
        Assert.Null(style.LinkHoverColor);
        Assert.Null(style.MarkerColor);
        Assert.Null(style.BorderColor);
        Assert.Equal(string.Empty, Css(style));
    }

    /// <summary>
    /// A bare word is a colour scheme id, as it is everywhere else a colour is accepted (the id pattern is a
    /// slug), so it compiles to that scheme's text colour. A scheme the theme does not define leaves an
    /// undefined variable, which CSS drops — it cannot become arbitrary CSS, which is the guarantee that matters.
    /// </summary>
    [Fact]
    public void ABareWord_IsASchemeId()
    {
        RecipeSectionStyle style = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Inked",
            HeadingColor = "rebeccapurple",
        }.NormalizeFields();

        Assert.Equal("rebeccapurple", style.HeadingColor);
        Assert.Contains(
            "--umbfy-color-text-heading:var(--umbfy-scheme-rebeccapurple-fg)",
            Css(style),
            StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ what it compiles to

    [Fact]
    public void EachRole_BecomesTheTokenTheStylesheetReads()
    {
        string css = Css(Ink());

        Assert.Contains("--umbfy-color-text-heading:var(--umbfy-color-text-heading)", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-text-muted:var(--umbfy-color-text-muted)", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-eyebrow-color:var(--umbfy-scheme-accent-fg)", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-text-link:var(--umbfy-color-primary)", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-text-link-hover:var(--umbfy-color-primary-hover)", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-list-marker-color:#ff0000", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-color-border-default:var(--umbfy-color-border-subtle)", css, StringComparison.Ordinal);
        Assert.Contains("color:#102030", css, StringComparison.Ordinal);
    }

    /// <summary>
    /// Two classes, so a band's own ink beats `.umbfy-scheme`'s mapping of the same tokens (one class) whatever
    /// order the stylesheets load in.
    /// </summary>
    [Fact]
    public void TheInkRule_OutweighsTheSchemeMapping()
    {
        string css = Css(Ink());
        string ink = SectionStyleCatalog.InkClassFor("umbfy-s1");

        Assert.Contains("." + ink + "." + ink + "{", css, StringComparison.Ordinal);
    }

    [Fact]
    public void AStyleWithoutInk_EmitsNoInkRule()
    {
        string css = Css(new RecipeSectionStyle { Id = "umbfy-s1", Name = "Plain", Padding = "compact" });

        Assert.DoesNotContain("umbfy-section-ink--", css, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCss_IsDeterministic()
    {
        Assert.Equal(Css(Ink()), Css(Ink()));
    }

    // ------------------------------------------------------------------ inheritance and the renderer

    [Fact]
    public void ANamedStyle_InheritsEachInkFieldFromTheBase()
    {
        RecipeSectionStyle @base = Ink(BaseId) with { Name = SectionStyleCatalog.DefaultName };
        RecipeSectionStyle named = new() { Id = "umbfy-s1", Name = "Quote", HeadingColor = "#000000" };

        RecipeSectionStyle resolved = SectionStyleCatalog.Inherit(@base, named);

        // Its own heading colour stands; everything else comes from the base.
        Assert.Equal("#000000", resolved.HeadingColor);
        Assert.Equal(@base.TextColor, resolved.TextColor);
        Assert.Equal(@base.MutedColor, resolved.MutedColor);
        Assert.Equal(@base.EyebrowColor, resolved.EyebrowColor);
        Assert.Equal(@base.LinkColor, resolved.LinkColor);
        Assert.Equal(@base.LinkHoverColor, resolved.LinkHoverColor);
        Assert.Equal(@base.MarkerColor, resolved.MarkerColor);
        Assert.Equal(@base.BorderColor, resolved.BorderColor);
    }

    [Fact]
    public void TheRenderer_PutsTheInkClassAfterTheStructuralOne()
    {
        ActiveSectionStyles active = new();
        active.Set(new RecipeSections { NextId = 2, Styles = [Ink() with { Scheme = "neutral-dark" }] }.Normalize());

        IReadOnlyList<string> classes = active.ClassesFor("umbfy-s1");

        // The renderer keeps the first class alone when the block paints its own Background (ADR-0022), so the
        // ink must not be first: a block background replaces the band's colours and keeps its structure.
        Assert.Equal(SectionStyleCatalog.ClassFor("umbfy-s1"), classes[0]);
        Assert.Contains(SectionStyleCatalog.InkClassFor("umbfy-s1"), classes);
        Assert.NotEqual(SectionStyleCatalog.InkClassFor("umbfy-s1"), classes[0]);
    }

    [Fact]
    public void AStyleWithInkButNoScheme_StillCarriesTheInkClass()
    {
        ActiveSectionStyles active = new();
        active.Set(new RecipeSections { NextId = 2, Styles = [Ink()] }.Normalize());

        IReadOnlyList<string> classes = active.ClassesFor("umbfy-s1");

        Assert.Equal(
            [SectionStyleCatalog.ClassFor("umbfy-s1"), SectionStyleCatalog.InkClassFor("umbfy-s1")],
            classes);
    }

    // ------------------------------------------------------------------ nesting

    [Fact]
    public void NestedBands_EachEmitTheirOwnRule()
    {
        string css = Css(
            Ink() with { Id = "umbfy-s1", HeadingColor = "#111111" },
            Ink() with { Id = "umbfy-s2", HeadingColor = "#222222" });

        int outer = css.IndexOf("." + SectionStyleCatalog.InkClassFor("umbfy-s1"), StringComparison.Ordinal);
        int inner = css.IndexOf("." + SectionStyleCatalog.InkClassFor("umbfy-s2"), StringComparison.Ordinal);

        Assert.True(outer >= 0 && inner >= 0);
        // Tokens, not element selectors: a nested band sets them again for its own subtree, so nothing from the
        // outer band leaks past the inner one, and neither rule reaches into the other.
        Assert.DoesNotContain(" .umbfy-", css[outer..inner], StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ persistence

    [Fact]
    public void TheBasesInk_RoundTripsThroughTheNativeFields()
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["sectionBaseHeadingColor"] = "color.text.heading",
            ["sectionBaseTextColor"] = "#102030",
            ["sectionBaseMutedColor"] = "color.text.muted",
            ["sectionBaseEyebrowColor"] = "accent",
            ["sectionBaseLinkColor"] = "color.primary",
            ["sectionBaseLinkHoverColor"] = "color.primary-hover",
            ["sectionBaseMarkerColor"] = "#ff0000",
            ["sectionBaseBorderColor"] = "color.border.subtle",
        };

        ThemeRecipe recipe = ThemeRecipeProjection.Project(values, null);
        RecipeSectionStyle @base = Assert.Single(recipe.Sections?.Styles ?? [], s => s.Id == BaseId);

        Assert.Equal("color.text.heading", @base.HeadingColor);
        Assert.Equal("#102030", @base.TextColor);
        Assert.Equal("accent", @base.EyebrowColor);
        Assert.Equal("#ff0000", @base.MarkerColor);

        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(recipe);
        Assert.Equal("color.text.heading", flat["sectionBaseHeadingColor"]);
        Assert.Equal("#ff0000", flat["sectionBaseMarkerColor"]);
    }
}
