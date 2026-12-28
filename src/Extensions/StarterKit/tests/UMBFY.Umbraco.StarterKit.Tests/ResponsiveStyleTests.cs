using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #433: a section style and a button style each say what they change on a small screen, at the width
/// the site stylesheet already switches at. A style that sets nothing for mobile compiles exactly what it
/// compiled before, which the schema-1 CSS hash tests hold us to.
/// </summary>
public sealed class ResponsiveStyleTests
{
    private const string Query = "@media (max-width:39.99rem){";

    private static string SectionCss(RecipeSectionStyle style) =>
        SectionStyleCatalog.Css(new RecipeSections { NextId = 2, Styles = [style] }.Normalize());

    private static string ButtonCss(RecipeButtonStyle style) =>
        ButtonStyleCatalog.Css(new RecipeButtons { NextId = 2, Styles = [style] }.Normalize());

    private static RecipeSectionStyle Section(string? padding = null, string? align = null) =>
        new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            MobilePadding = padding,
            MobileAlign = align,
        }.NormalizeFields();

    private static RecipeButtonStyle Button(string? size = null, string? width = null, string @base = "solid") =>
        new RecipeButtonStyle
        {
            Id = "umbfy-btn-1",
            Name = "Quote CTA",
            Base = @base,
            Scheme = "brand",
            MobileSize = size,
            MobileWidth = width,
        }.NormalizeFields();

    // ------------------------------------------------------------------ section

    /// <summary>
    /// The theme reduces section padding on mobile by a factor the stylesheet applies. An explicit mobile
    /// padding is a value the editor picked, not a fraction of one, so the factor is neutralised with it.
    /// </summary>
    [Theory]
    [InlineData("none", "--umbfy-section-space:0;")]
    [InlineData("compact", "--umbfy-section-space:var(--umbfy-space-8, 2rem);")]
    [InlineData("comfortable", "--umbfy-section-space:var(--umbfy-space-16, 4rem);")]
    [InlineData("spacious", "--umbfy-section-space:var(--umbfy-space-24, 6rem);")]
    [InlineData("extra", "--umbfy-section-space:var(--umbfy-space-32, 8rem);")]
    public void MobilePadding_CompilesInsideTheMobileQuery(string value, string expected)
    {
        string css = SectionCss(Section(padding: value));

        Assert.Contains(
            Query + ".umbfy-section-style--umbfy-s1{" + expected + "--umbfy-section-mobile-factor:1;}}",
            css,
            StringComparison.Ordinal);
    }

    /// <summary>Behind :where(), so a block's own alignment class still wins (ADR-0022).</summary>
    [Theory]
    [InlineData("start", "start")]
    [InlineData("center", "center")]
    [InlineData("end", "end")]
    public void MobileAlignment_StaysBehindWhere(string value, string expected)
    {
        Assert.Contains(
            Query + ":where(.umbfy-section-style--umbfy-s1){text-align:" + expected + ";}}",
            SectionCss(Section(align: value)),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ASectionStyleWithNoMobileValues_CompilesNoMediaQuery()
    {
        Assert.DoesNotContain("@media", SectionCss(Section()), StringComparison.Ordinal);
    }

    [Fact]
    public void ANamedStyle_InheritsTheBasesMobileValues()
    {
        RecipeSectionStyle @base = new RecipeSectionStyle
        {
            Id = StyleRegistry.SectionDefaultId,
            Name = SectionStyleCatalog.DefaultName,
            MobilePadding = "compact",
            MobileAlign = "center",
        }.NormalizeFields();
        RecipeSectionStyle named = new RecipeSectionStyle
        {
            Id = "umbfy-s1",
            Name = "Quote",
            MobileAlign = "start",
        }.NormalizeFields();

        RecipeSectionStyle resolved = Assert.Single(
            SectionStyleCatalog.Resolved(new RecipeSections { NextId = 2, Styles = [@base, named] }.Normalize()),
            s => s.Id == "umbfy-s1");

        Assert.Equal("compact", resolved.MobilePadding);
        Assert.Equal("start", resolved.MobileAlign);
    }

    [Fact]
    public void TheSectionBase_IsReadFromItsOwnNativeFields()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [SiteBuilderAliases.SectionBaseMobilePadding] = "spacious",
                [SiteBuilderAliases.SectionBaseMobileAlign] = "center",
            },
            null);

        RecipeSectionStyle @base = Assert.Single(
            recipe.Sections?.Styles ?? [],
            s => s.Id == StyleRegistry.SectionDefaultId);

        Assert.Equal("spacious", @base.MobilePadding);
        Assert.Equal("center", @base.MobileAlign);

        Dictionary<string, string?> flat = new(ThemeRecipeProjection.Flatten(recipe), StringComparer.Ordinal);
        Assert.Equal("spacious", flat[SiteBuilderAliases.SectionBaseMobilePadding]);
        Assert.Equal("center", flat[SiteBuilderAliases.SectionBaseMobileAlign]);
    }

    // ------------------------------------------------------------------ button

    [Theory]
    [InlineData("compact", "padding:.5em 1em;")]
    [InlineData("normal", "padding:.7em 1.4em;")]
    [InlineData("roomy", "padding:.9em 1.8em;")]
    public void MobilePadding_OnAButton_CompilesInsideTheMobileQuery(string value, string expected)
    {
        Assert.Contains(
            Query + ".umbfy-btn.umbfy-btn--umbfy-btn-1{" + expected + "}}",
            ButtonCss(Button(size: value)),
            StringComparison.Ordinal);
    }

    /// <summary>A link button has no padding to change, the same exception the desktop padding makes.</summary>
    [Fact]
    public void ALinkButton_TakesNoMobilePadding()
    {
        Assert.DoesNotContain("@media", ButtonCss(Button(size: "roomy", @base: "link")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("full", "width:100%;")]
    [InlineData("auto", "width:auto;")]
    public void MobileWidth_Compiles(string value, string expected)
    {
        Assert.Contains(
            Query + ".umbfy-btn.umbfy-btn--umbfy-btn-1{" + expected + "}}",
            ButtonCss(Button(width: value)),
            StringComparison.Ordinal);
    }

    [Fact]
    public void AButtonStyleWithNoMobileValues_CompilesNoMediaQuery()
    {
        Assert.DoesNotContain("@media", ButtonCss(Button()), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("huge")]
    [InlineData("100%; } body { display:none")]
    public void AMobileValueThatIsNotOffered_IsDropped(string value)
    {
        RecipeSectionStyle section = Section(padding: value, align: value);
        RecipeButtonStyle button = Button(size: value, width: value);

        Assert.Null(section.MobilePadding);
        Assert.Null(section.MobileAlign);
        Assert.Null(button.MobileSize);
        Assert.Null(button.MobileWidth);
    }

    [Fact]
    public void TheButtonBase_IsReadFromItsOwnNativeFields_AndNamedStylesInheritIt()
    {
        Guid key = Guid.NewGuid();
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>(StringComparer.Ordinal)
            {
                [SiteBuilderAliases.ButtonBaseMobileSize] = "compact",
                [SiteBuilderAliases.ButtonBaseMobileWidth] = "full",
                [SiteBuilderAliases.ThemeButtonStyles] = BaseButtonStyleTests.Collection(
                    key,
                    "Quote CTA",
                    (SiteBuilderAliases.ButtonStyleMobileWidth, "auto")),
            },
            null);

        RecipeButtonStyle @base = Assert.Single(
            recipe.Buttons?.Styles ?? [],
            s => s.Id == StyleRegistry.ButtonDefaultId);
        RecipeButtonStyle named = Assert.Single(
            recipe.Buttons?.Styles ?? [],
            s => s.Id == StyleRegistry.ButtonIdFor(key));

        Assert.Equal("compact", @base.MobileSize);
        Assert.Equal("full", @base.MobileWidth);
        Assert.Equal("compact", named.MobileSize);
        Assert.Equal("auto", named.MobileWidth);
    }
}
