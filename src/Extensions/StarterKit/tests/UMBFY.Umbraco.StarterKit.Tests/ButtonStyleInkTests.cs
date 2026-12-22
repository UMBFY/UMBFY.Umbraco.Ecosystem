using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a button style owns its own fill, label and border colours, the same three for hover, keyboard
/// focus and press, and its border width — overriding what its kind and colour scheme derive. A style that sets
/// none compiles exactly what it compiled before, which the schema-1 CSS hash tests hold us to.
/// </summary>
public sealed class ButtonStyleInkTests
{
    private static RecipeButtonStyle Ink(string id = "umbfy-btn-1") => new RecipeButtonStyle
    {
        Id = id,
        Name = "Quote CTA",
        Base = "solid",
        Scheme = "brand",
        BorderWidth = "medium",
        BackgroundColor = "#102030",
        TextColor = "color.text.inverse",
        BorderColor = "accent",
        HoverBackgroundColor = "color.primary-hover",
        HoverTextColor = "#ffffff",
        HoverBorderColor = "color.primary-hover",
    }.NormalizeFields();

    private static string Css(params RecipeButtonStyle[] styles) =>
        ButtonStyleCatalog.Css(new RecipeButtons { NextId = 2, Styles = [.. styles] }.Normalize());

    [Theory]
    [InlineData("red; } body { display:none")]
    [InlineData("url(https://example.com/x.png)")]
    [InlineData("var(--anything)")]
    public void AnUnsafeValue_IsDropped(string value)
    {
        RecipeButtonStyle style = new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            BackgroundColor = value,
            TextColor = value,
            BorderColor = value,
            HoverBackgroundColor = value,
            HoverTextColor = value,
            HoverBorderColor = value,
        }.NormalizeFields();

        Assert.Null(style.BackgroundColor);
        Assert.Null(style.TextColor);
        Assert.Null(style.BorderColor);
        Assert.Null(style.HoverBackgroundColor);
        Assert.Null(style.HoverTextColor);
        Assert.Null(style.HoverBorderColor);
    }

    [Fact]
    public void TheStylesOwnColours_OverrideTheDerivedOnes()
    {
        string css = Css(Ink());
        string sel = ".umbfy-btn.umbfy-btn--umbfy-btn-1";
        int resting = css.IndexOf(sel + "{", StringComparison.Ordinal);
        int hover = css.IndexOf(sel + ":hover{", StringComparison.Ordinal);

        Assert.True(resting >= 0 && hover > resting);

        string restingBlock = css[resting..hover];
        // The overrides come last in the block, so they win over the derived declarations above them.
        Assert.Contains("background:#102030;", restingBlock, StringComparison.Ordinal);
        Assert.Contains("color:var(--umbfy-color-text-inverse);", restingBlock, StringComparison.Ordinal);
        Assert.Contains("border-color:var(--umbfy-scheme-accent-bg);", restingBlock, StringComparison.Ordinal);
        Assert.Contains("border-width:2px;", restingBlock, StringComparison.Ordinal);
        Assert.True(
            restingBlock.LastIndexOf("background:#102030", StringComparison.Ordinal)
            > restingBlock.IndexOf("background:var(", StringComparison.Ordinal));
    }

    [Fact]
    public void HoverFocusAndPress_ShareOneSetOfColours()
    {
        string css = Css(Ink());
        string sel = ".umbfy-btn.umbfy-btn--umbfy-btn-1";

        Assert.Contains(sel + ":hover{", css, StringComparison.Ordinal);
        Assert.Contains(sel + ":focus-visible," + sel + ":active{", css, StringComparison.Ordinal);

        int states = css.IndexOf(sel + ":focus-visible", StringComparison.Ordinal);
        Assert.Contains("background:var(--umbfy-color-primary-hover);", css[states..], StringComparison.Ordinal);
        Assert.Contains("color:#ffffff;", css[states..], StringComparison.Ordinal);
    }

    /// <summary>
    /// Only the style's own colours go in the focus and press rule, so a theme that sets none compiles the CSS it
    /// already compiled — the guarantee the schema-1 CSS hash fixtures exist for.
    /// </summary>
    [Fact]
    public void AStyleWithoutItsOwnColours_EmitsNoStateRule()
    {
        string css = Css(new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            Name = "Plain",
            Base = "solid",
            Scheme = "brand",
        }.NormalizeFields());

        Assert.DoesNotContain(":focus-visible", css, StringComparison.Ordinal);
        Assert.DoesNotContain(":active", css, StringComparison.Ordinal);
        Assert.Contains(":hover{", css, StringComparison.Ordinal);
    }

    /// <summary>
    /// 0.105: a solid style with its own fill and no hover colour darkens that fill on hover, instead of jumping
    /// to its colour scheme's hover colour. With a hover colour of its own, that colour still wins.
    /// </summary>
    [Fact]
    public void AStyleWithItsOwnFill_AndNoHoverColour_DarkensItsFillOnHover()
    {
        string css = Css(new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            Name = "Coral",
            Base = "solid",
            Scheme = "brand",
            BackgroundColor = "#dc7979",
        }.NormalizeFields());

        int hover = css.IndexOf(":hover{", css.IndexOf("#dc7979", StringComparison.Ordinal), StringComparison.Ordinal);
        string hoverBlock = css[hover..css.IndexOf('}', hover)];
        Assert.Contains("background:color-mix(in srgb,#dc7979 86%,#000)", hoverBlock, StringComparison.Ordinal);

        Assert.DoesNotContain("86%,#000", Css(Ink()), StringComparison.Ordinal);
    }

    [Fact]
    public void ANamedStyle_InheritsTheBasesColours()
    {
        Guid key = Guid.NewGuid();
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["buttonBaseBackgroundColor"] = "#102030",
            ["buttonBaseHoverBackgroundColor"] = "color.primary-hover",
            ["buttonBaseBorderWidth"] = "thick",
            [SiteBuilderAliases.ThemeButtonStyles] = BaseButtonStyleTests.Collection(key, "Quote CTA"),
        };

        ThemeRecipe recipe = ThemeRecipeProjection.Project(values, null);
        RecipeButtonStyle named = Assert.Single(
            recipe.Buttons?.Styles ?? [],
            s => s.Id == StyleRegistry.ButtonIdFor(key));

        Assert.Equal("#102030", named.BackgroundColor);
        Assert.Equal("color.primary-hover", named.HoverBackgroundColor);
        Assert.Equal("thick", named.BorderWidth);
    }

    [Fact]
    public void TheBasesColours_RoundTripThroughTheNativeFields()
    {
        Dictionary<string, string?> values = new(StringComparer.Ordinal)
        {
            ["buttonBaseBackgroundColor"] = "#102030",
            ["buttonBaseTextColor"] = "color.text.inverse",
            ["buttonBaseBorderColor"] = "accent",
            ["buttonBaseHoverBackgroundColor"] = "color.primary-hover",
            ["buttonBaseHoverTextColor"] = "#ffffff",
            ["buttonBaseHoverBorderColor"] = "color.primary-hover",
            ["buttonBaseBorderWidth"] = "medium",
        };

        ThemeRecipe recipe = ThemeRecipeProjection.Project(values, null);
        IReadOnlyDictionary<string, string?> flat = ThemeRecipeProjection.Flatten(recipe);

        Assert.Equal("#102030", flat["buttonBaseBackgroundColor"]);
        Assert.Equal("color.text.inverse", flat["buttonBaseTextColor"]);
        Assert.Equal("accent", flat["buttonBaseBorderColor"]);
        Assert.Equal("#ffffff", flat["buttonBaseHoverTextColor"]);
        Assert.Equal("medium", flat["buttonBaseBorderWidth"]);
    }

    [Fact]
    public void TheCss_IsDeterministic()
    {
        Assert.Equal(Css(Ink()), Css(Ink()));
    }
}
