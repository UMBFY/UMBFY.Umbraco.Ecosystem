using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.71: every Theme › Header and Theme › Footer field changes the site, and only with safe values.</summary>
public sealed class Sk071ChromeAppearanceTests
{
    private static readonly IReadOnlyList<ResolvedColorScheme> Schemes =
    [
        ColorSchemes.Derive("soft", "Soft", builtIn: true, "#F1F5F9", null, null),
        ColorSchemes.Derive("dark", "Dark", builtIn: true, "#0F172A", null, null),
    ];

    private static string Header(RecipeHeaderAppearance header, RecipeButtons? buttons = null) =>
        ChromeAppearanceCss.Css(header.Normalize(), null, "t1", Schemes, buttons);

    private static string Footer(RecipeFooterAppearance footer, RecipeButtons? buttons = null) =>
        ChromeAppearanceCss.Css(null, footer.Normalize(), "t1", Schemes, buttons);

    [Fact]
    public void SurfaceFields_PaintTheSchemeBackground_AndItsReadableText()
    {
        string css = Header(new RecipeHeaderAppearance { Background = "dark", DropdownBackground = "dark", StickyBackground = "soft" });

        Assert.StartsWith("[data-umbfy-theme=\"t1\"]{", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-bg:var(--umbfy-scheme-dark-bg);--umbfy-header-fg:var(--umbfy-scheme-dark-fg);", css, StringComparison.Ordinal);
        // Before 0.71 the dropdown and sticky backgrounds were painted with the scheme's text colour.
        Assert.Contains("--umbfy-header-dropdown-bg:var(--umbfy-scheme-dark-bg);--umbfy-header-dropdown-text:var(--umbfy-scheme-dark-fg);", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-sticky-bg:var(--umbfy-scheme-soft-bg);--umbfy-header-sticky-nav:var(--umbfy-scheme-soft-fg);", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-nav__link:hover{background:var(--umbfy-scheme-dark-hover)}", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-header--sticky.umbfy-header--stuck:not(.umbfy-header--transparent)", css, StringComparison.Ordinal);
    }

    [Fact]
    public void TextFields_TakeThemeColours_AndAChosenTextBeatsTheSchemeText()
    {
        string css = Header(new RecipeHeaderAppearance { NavText = "color.text.inverse", DropdownBackground = "dark", DropdownText = "#FFCC00" });

        Assert.Contains("--umbfy-header-nav:var(--umbfy-color-text-inverse);", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-dropdown-text:#ffcc00;", css, StringComparison.Ordinal);
        Assert.DoesNotContain("--umbfy-header-dropdown-text:var(--umbfy-scheme-dark-fg)", css, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("color.x);}body{display:none")]
    [InlineData("#fff;}body{display:none")]
    [InlineData("#12")]
    [InlineData("url(https://example.com)")]
    public void UnsafeValues_AreDropped(string value)
    {
        RecipeHeaderAppearance header = new RecipeHeaderAppearance { NavText = value, DropdownBackground = value }.Normalize();

        Assert.Null(header.NavText);
        Assert.Null(header.DropdownBackground);
    }

    [Fact]
    public void LogoColour_AppliesToTheHeaderLogo()
    {
        Assert.Contains("--umbfy-header-logo-filter:brightness(0) invert(1);", Header(new RecipeHeaderAppearance { LogoVariant = "light" }), StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-logo-filter:brightness(0);", Header(new RecipeHeaderAppearance { LogoVariant = "dark" }), StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderButtonLook_RestylesPrimaryHeaderButtons_NotOnesWithTheirOwnLook()
    {
        RecipeButtons buttons = new() { Styles = [new RecipeButtonStyle { Id = "umbfy-btn-1", Name = "Pill", Base = "outline", Shape = "pill" }], NextId = 2 };
        string css = Header(new RecipeHeaderAppearance { CtaButtonStyleId = "umbfy-btn-1" }, buttons);

        Assert.Contains("[data-umbfy-theme=\"t1\"] .umbfy-component--header .umbfy-btn.umbfy-btn--primary:not([class*=\"umbfy-btn--umbfy-b\"]){background:transparent;", css, StringComparison.Ordinal);
        Assert.Contains("border-radius:9999px;", css, StringComparison.Ordinal);

        // A built-in look works too.
        Assert.Contains("background:transparent;", Header(new RecipeHeaderAppearance { CtaButtonStyleId = "ghost" }), StringComparison.Ordinal);
    }

    [Fact]
    public void Newsletter_BackgroundAndButton_Apply()
    {
        string css = Footer(new RecipeFooterAppearance { NewsletterBackground = "soft", NewsletterButtonStyleId = "outline" });

        Assert.Contains(":not(.umbfy-footer__newsletter .umbfy-newsletter--footer){background:var(--umbfy-scheme-soft-bg);color:var(--umbfy-scheme-soft-fg);", css, StringComparison.Ordinal);
        Assert.Contains(":not(.umbfy-footer__newsletter .umbfy-newsletter--footer) .umbfy-btn{background:transparent;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void LightFooter_KeepsTheLogoColours_AndDarkensTheLightLogo()
    {
        string light = Footer(new RecipeFooterAppearance { Background = "soft" });
        Assert.Contains("--umbfy-footer-fg:var(--umbfy-scheme-soft-fg);--umbfy-footer-logo-filter:none;--umbfy-footer-alt-logo-filter:brightness(0);", light, StringComparison.Ordinal);
        Assert.Contains("--umbfy-footer-divider:1px solid var(--umbfy-scheme-soft-border);", light, StringComparison.Ordinal);

        string dark = Footer(new RecipeFooterAppearance { Background = "dark" });
        Assert.Contains("--umbfy-footer-logo-filter:brightness(0) invert(1);--umbfy-footer-alt-logo-filter:none;", dark, StringComparison.Ordinal);

        string page = Footer(new RecipeFooterAppearance { Background = "inherit" });
        Assert.Contains("--umbfy-footer-fg:var(--umbfy-color-text-primary,#0f172a);--umbfy-footer-logo-filter:none;", page, StringComparison.Ordinal);
    }

    [Fact]
    public void BottomBar_SchemeSetsItsText()
    {
        Assert.Contains("--umbfy-footer-bottom-bg:var(--umbfy-scheme-dark-bg);--umbfy-footer-bottom-text:var(--umbfy-scheme-dark-fg);",
            Footer(new RecipeFooterAppearance { BottomBarBackground = "dark" }), StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeBuild_ScopesTheChromeCssToTheTheme()
    {
        ThemeRecipe recipe = new() { Header = new RecipeHeaderAppearance { DropdownBackground = "dark" } };
        ThemeBuildResult build = ThemeRecipeBuilder.Build(recipe, "umbfy.theme.abc", "Test");

        Assert.Contains("[data-umbfy-theme=\"umbfy.theme.abc\"]{--umbfy-header-dropdown-bg:var(--umbfy-scheme-dark-bg);", build.ExtraCss, StringComparison.Ordinal);
    }

    [Fact]
    public void ThemeColours_ResolveForThePicker()
    {
        IReadOnlyList<ThemeColorChoice> choices = ThemeColorChoices.Resolve(new Dictionary<string, string>
        {
            ["color.text.primary"] = "#0F172A",
            ["color.primary"] = "#2563EB",
            ["color.accent"] = "linear-gradient(red, blue)",
        });

        Assert.Equal(["color.text.primary", "color.primary"], choices.Select(c => c.Id));
    }
}
