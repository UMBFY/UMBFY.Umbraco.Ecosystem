using System.Text;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a button style owns its label font, its tracking and the size of and space around an icon
/// beside the label. A style that sets none of them compiles exactly what it compiled before, which the
/// schema-1 CSS hash tests hold us to.
/// </summary>
public sealed class ButtonStyleTypographyTests
{
    private static string Css(params RecipeButtonStyle[] styles) =>
        ButtonStyleCatalog.Css(new RecipeButtons { NextId = 2, Styles = [.. styles] }.Normalize());

    private static RecipeButtonStyle Style(
        string? font = null,
        string? tracking = null,
        string? iconSize = null,
        string? iconGap = null) =>
        new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            Name = "Quote CTA",
            Base = "solid",
            Scheme = "brand",
            Font = font,
            LetterSpacing = tracking,
            IconSize = iconSize,
            IconGap = iconGap,
        }.NormalizeFields();

    // ------------------------------------------------------------------ what each value compiles to

    [Theory]
    [InlineData("heading", "font-family:var(--umbfy-font-family-heading, inherit);")]
    [InlineData("body", "font-family:var(--umbfy-font-family-body, inherit);")]
    public void TheLabelFont_UsesTheThemesOwnFamily(string font, string expected)
    {
        Assert.Contains(expected, Css(Style(font: font)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tight", "letter-spacing:-.01em;")]
    [InlineData("normal", "letter-spacing:normal;")]
    [InlineData("wide", "letter-spacing:.04em;")]
    [InlineData("wider", "letter-spacing:.1em;")]
    public void TheTracking_Compiles(string value, string expected)
    {
        Assert.Contains(expected, Css(Style(tracking: value)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("tight", "gap:var(--umbfy-space-1, .25rem);")]
    [InlineData("normal", "gap:var(--umbfy-space-2, .5rem);")]
    [InlineData("wide", "gap:var(--umbfy-space-3, .75rem);")]
    public void TheIconSpacing_Compiles(string value, string expected)
    {
        Assert.Contains(expected, Css(Style(iconGap: value)), StringComparison.Ordinal);
    }

    /// <summary>
    /// The shipped stylesheet sets <c>--umbfy-icon-size</c> on the icon element itself, so a value set on the
    /// button would never reach it. The style's own size is therefore written against the icon.
    /// </summary>
    [Theory]
    [InlineData("small", ".9em")]
    [InlineData("normal", "1.1em")]
    [InlineData("large", "1.4em")]
    public void TheIconSize_ReachesTheIconItself(string value, string expected)
    {
        Assert.Contains(
            ".umbfy-btn.umbfy-btn--umbfy-btn-1 .umbfy-btn__icon{--umbfy-icon-size:" + expected + "}",
            Css(Style(iconSize: value)),
            StringComparison.Ordinal);
    }

    /// <summary>An uppercase label gets tracking of its own; an explicit value has to win over it.</summary>
    [Fact]
    public void AnExplicitTracking_WinsOverTheUppercaseDefault()
    {
        string css = Css(new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            Name = "Quote CTA",
            Base = "solid",
            Scheme = "brand",
            Case = "uppercase",
            LetterSpacing = "wider",
        }.NormalizeFields());

        int uppercase = css.IndexOf("letter-spacing:.04em;", StringComparison.Ordinal);
        int explicitValue = css.IndexOf("letter-spacing:.1em;", StringComparison.Ordinal);
        Assert.True(uppercase >= 0 && explicitValue > uppercase);
    }

    // ------------------------------------------------------------------ nothing new for a style that sets none

    [Fact]
    public void AStyleThatSetsNone_CompilesNoTypographyAtAll()
    {
        string css = Css(Style());

        Assert.DoesNotContain("font-family", css, StringComparison.Ordinal);
        Assert.DoesNotContain("letter-spacing", css, StringComparison.Ordinal);
        Assert.DoesNotContain("gap:", css, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-icon-size", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("serif")]
    [InlineData("mono; } body { display:none")]
    [InlineData("var(--anything)")]
    public void AValueThatIsNotOffered_IsDropped(string value)
    {
        RecipeButtonStyle style = Style(font: value, tracking: value, iconSize: value, iconGap: value);

        Assert.Null(style.Font);
        Assert.Null(style.LetterSpacing);
        Assert.Null(style.IconSize);
        Assert.Null(style.IconGap);
    }

    // ------------------------------------------------------------------ the base, and inheritance from it

    [Fact]
    public void TheBase_IsReadFromItsOwnNativeFields_AndNamedStylesInheritIt()
    {
        Guid key = Guid.NewGuid();
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            [SiteBuilderAliases.ButtonBaseFont] = "heading",
            [SiteBuilderAliases.ButtonBaseLetterSpacing] = "wide",
            [SiteBuilderAliases.ButtonBaseIconSize] = "large",
            [SiteBuilderAliases.ButtonBaseIconGap] = "wide",
            [SiteBuilderAliases.ThemeButtonStyles] = BaseButtonStyleTests.Collection(
                key,
                "Quote CTA",
                (SiteBuilderAliases.ButtonStyleLetterSpacing, "tight")),
        };

        ThemeRecipe recipe = ThemeRecipeProjection.Project(values, null);
        RecipeButtonStyle @base = Assert.Single(
            recipe.Buttons?.Styles ?? [],
            s => s.Id == StyleRegistry.ButtonDefaultId);
        RecipeButtonStyle named = Assert.Single(
            recipe.Buttons?.Styles ?? [],
            s => s.Id == StyleRegistry.ButtonIdFor(key));

        Assert.Equal("heading", @base.Font);
        Assert.Equal("wide", @base.LetterSpacing);
        Assert.Equal("large", @base.IconSize);
        Assert.Equal("wide", @base.IconGap);

        // Unset on the named style, so it follows the base; its own tracking does not.
        Assert.Equal("heading", named.Font);
        Assert.Equal("large", named.IconSize);
        Assert.Equal("wide", named.IconGap);
        Assert.Equal("tight", named.LetterSpacing);
    }

    [Fact]
    public void TheBase_SurvivesTheRoundTripThroughFlatten()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [SiteBuilderAliases.ButtonBaseFont] = "body",
            [SiteBuilderAliases.ButtonBaseIconGap] = "tight",
        }, null);

        Dictionary<string, string?> flat = new(ThemeRecipeProjection.Flatten(recipe), StringComparer.Ordinal);

        Assert.Equal("body", flat[SiteBuilderAliases.ButtonBaseFont]);
        Assert.Equal("tight", flat[SiteBuilderAliases.ButtonBaseIconGap]);
    }
    /// <summary>
    /// A hover motion reaches the stylesheet, answers the keyboard as well as the pointer, and sits inside
    /// prefers-reduced-motion so a person who asked their system for less movement keeps only the colour change.
    /// </summary>
    [Theory]
    [InlineData("lift", "translateY(-2px)")]
    [InlineData("grow", "scale(1.04)")]
    [InlineData("press", "translateY(1px)")]
    public void AHoverMotion_IsCompiled_ForPointerAndKeyboard_AndOnlyWithoutReducedMotion(string effect, string expected)
    {
        StringBuilder css = new();
        ButtonStyleCatalog.AppendHoverEffect(css, ".umbfy-btn.umbfy-btn--b1", new RecipeButtonStyle
        {
            Id = "b1",
            Name = "Primary",
            Base = "solid",
            Scheme = "brand",
            HoverEffect = effect,
        });

        string text = css.ToString();
        Assert.Contains("@media (prefers-reduced-motion: no-preference)", text, StringComparison.Ordinal);
        Assert.Contains(expected, text, StringComparison.Ordinal);
        Assert.Contains(":focus-visible", text, StringComparison.Ordinal);
    }

    [Fact]
    public void NoHoverMotion_CompilesNothing_SoAThemeThatSetsNoneKeepsTheCssItHad()
    {
        StringBuilder none = new();
        ButtonStyleCatalog.AppendHoverEffect(none, ".x", new RecipeButtonStyle { Id = "b1", Name = "P", Base = "solid", Scheme = "brand", HoverEffect = "none" });
        StringBuilder unset = new();
        ButtonStyleCatalog.AppendHoverEffect(unset, ".x", new RecipeButtonStyle { Id = "b1", Name = "P", Base = "solid", Scheme = "brand" });

        Assert.Equal(string.Empty, none.ToString());
        Assert.Equal(string.Empty, unset.ToString());
    }

    [Fact]
    public void AHoverMotion_SurvivesTheRoundTripThroughTheNativeCollection()
    {
        RecipeButtons buttons = new()
        {
            Styles =
            [
                new RecipeButtonStyle { Id = "umbfy-btn-1", Name = "Primary", Base = "solid", Scheme = "brand", HoverEffect = "sheen" },
            ],
            NextId = 2,
        };

        string? collection = NativeStyleCollections.Buttons(buttons);
        Assert.NotNull(collection);
        Assert.Contains(SiteBuilderAliases.ButtonStyleHoverEffect, collection, StringComparison.Ordinal);
        Assert.Contains("sheen", collection, StringComparison.Ordinal);
    }
}