using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #434: the repeatable colour sets a theme defines — a band's highlight colours, a button's gradient
/// fill resting and on hover — and the resolved colours the backoffice previews draw from.
/// </summary>
public sealed class ThemeColorSetTests
{
    private static readonly Guid SectionKey = Guid.Parse("31111111-2222-4333-8444-555555555551");
    private static readonly Guid ButtonKey = Guid.Parse("21111111-2222-4333-8444-555555555551");

    private static string Entry(Guid key, Guid contentType, params (string Alias, string Value)[] fields)
    {
        string values = string.Join(
            ',',
            fields.Select(f =>
                $$"""{"editorAlias":null,"culture":null,"segment":null,"alias":"{{f.Alias}}","value":{{System.Text.Json.JsonSerializer.Serialize(f.Value)}}}"""));

        return $$"""{"layout":{"Umbraco.BlockList":[{"contentKey":"{{key:D}}"}]},"contentData":[{"key":"{{key:D}}","contentTypeKey":"{{contentType:D}}","values":[{{values}}]}],"settingsData":[],"expose":[]}""";
    }

    private static ThemeRecipe ProjectSection(params (string Alias, string Value)[] fields) =>
        ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeSectionStyles] =
                    Entry(SectionKey, SiteBuilderAliases.ThemeSectionStyleKey, fields),
            },
            previous: null);

    private static RecipeButtonStyle ProjectButton(params (string Alias, string Value)[] fields)
    {
        RecipeButtons? buttons = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeButtonStyles] =
                    Entry(ButtonKey, SiteBuilderAliases.ThemeButtonStyleKey, fields),
            },
            previous: null).Buttons;

        return Assert.Single(buttons?.Styles ?? [], s => s.Id != StyleRegistry.ButtonDefaultId);
    }

    // ------------------------------------------------------------ band highlight

    [Fact]
    public void A_band_can_colour_highlighted_text()
    {
        RecipeSectionStyle style = Assert.Single(
            ProjectSection(
                (SiteBuilderAliases.SectionStyleHighlightColor, "color.primary"),
                (SiteBuilderAliases.SectionStyleHighlightTextColor, "#ffffff"))
            .Sections!.Styles!,
            s => s.Id != StyleRegistry.SectionDefaultId);

        Assert.Equal("color.primary", style.HighlightColor);
        Assert.Equal("#ffffff", style.HighlightTextColor);
    }

    [Fact]
    public void A_highlight_colour_that_is_not_a_colour_is_dropped()
    {
        RecipeSectionStyle style = Assert.Single(
            ProjectSection(
                (SiteBuilderAliases.SectionStyleHighlightColor, "red; position:fixed"),
                (SiteBuilderAliases.SectionStyleTextColor, "#101010"))
            .Sections!.Styles!,
            s => s.Id != StyleRegistry.SectionDefaultId);

        Assert.Null(style.HighlightColor);
    }

    [Fact]
    public void A_bands_highlight_reaches_the_stylesheet()
    {
        ThemeRecipe recipe = ProjectSection(
            (SiteBuilderAliases.SectionStyleHighlightColor, "#fff2a8"),
            (SiteBuilderAliases.SectionStyleHighlightTextColor, "#222222"));

        string css = ThemeRecipeBuilder.Build(recipe, "umbfy-theme-1", "Test").ExtraCss;

        Assert.Contains("--umbfy-highlight-bg:#fff2a8;", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-highlight-color:#222222;", css, StringComparison.Ordinal);
    }

    [Fact]
    public void A_band_that_sets_no_highlight_writes_none()
    {
        ThemeRecipe recipe = ProjectSection((SiteBuilderAliases.SectionStyleTextColor, "#101010"));

        Assert.DoesNotContain(
            "--umbfy-highlight-bg",
            ThemeRecipeBuilder.Build(recipe, "umbfy-theme-1", "Test").ExtraCss,
            StringComparison.Ordinal);
    }

    [Fact]
    public void A_bands_highlight_round_trips_through_the_native_collection()
    {
        ThemeRecipe recipe = ProjectSection(
            (SiteBuilderAliases.SectionStyleHighlightColor, "#fff2a8"),
            (SiteBuilderAliases.SectionStyleHighlightTextColor, "#222222"));

        string? written = NativeStyleCollections.Sections(recipe.Sections);
        Assert.NotNull(written);

        RecipeSectionStyle again = Assert.Single(
            ThemeRecipeProjection
                .Project(
                    new Dictionary<string, string?> { [SiteBuilderAliases.ThemeSectionStyles] = written },
                    previous: null)
                .Sections!.Styles!,
            s => s.Id != StyleRegistry.SectionDefaultId);

        Assert.Equal("#fff2a8", again.HighlightColor);
        Assert.Equal("#222222", again.HighlightTextColor);
    }

    // ------------------------------------------------------------ button gradients

    [Fact]
    public void A_button_can_be_filled_with_a_gradient()
    {
        RecipeButtonStyle style = ProjectButton(
            (SiteBuilderAliases.ButtonStyleGradientFrom, "#112233"),
            (SiteBuilderAliases.ButtonStyleGradientTo, "color.primary"),
            (SiteBuilderAliases.ButtonStyleGradientAngle, "90"));

        Assert.Equal("#112233", style.GradientFrom);
        Assert.Equal("color.primary", style.GradientTo);
        Assert.Equal(90, style.GradientAngle);
    }

    [Fact]
    public void Half_a_gradient_is_no_gradient()
    {
        RecipeButtonStyle style = ProjectButton(
            (SiteBuilderAliases.ButtonStyleGradientFrom, "#112233"),
            (SiteBuilderAliases.ButtonStyleGradientAngle, "90"));

        Assert.Null(style.GradientFrom);
        Assert.Null(style.GradientTo);
        Assert.Null(style.GradientAngle);
    }

    [Fact]
    public void A_gradient_angle_is_clamped_to_a_turn()
    {
        RecipeButtonStyle style = ProjectButton(
            (SiteBuilderAliases.ButtonStyleGradientFrom, "#112233"),
            (SiteBuilderAliases.ButtonStyleGradientTo, "#445566"),
            (SiteBuilderAliases.ButtonStyleGradientAngle, "4000"));

        Assert.Equal(360, style.GradientAngle);
    }

    [Fact]
    public void A_buttons_gradient_reaches_the_stylesheet_resting_and_on_hover()
    {
        RecipeButtons? buttons = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeButtonStyles] = Entry(
                    ButtonKey,
                    SiteBuilderAliases.ThemeButtonStyleKey,
                    (SiteBuilderAliases.ButtonStyleGradientFrom, "#112233"),
                    (SiteBuilderAliases.ButtonStyleGradientTo, "#445566"),
                    (SiteBuilderAliases.ButtonStyleHoverGradientFrom, "#778899"),
                    (SiteBuilderAliases.ButtonStyleHoverGradientTo, "#aabbcc")),
            },
            previous: null).Buttons;

        string css = ButtonStyleCatalog.Css(buttons);

        Assert.Contains("linear-gradient(135deg,#112233,#445566)", css, StringComparison.Ordinal);
        Assert.Contains("linear-gradient(135deg,#778899,#aabbcc)", css, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------ resolved previews

    [Fact]
    public void A_band_style_carries_no_resolved_colours_without_a_palette()
    {
        ThemeRecipe recipe = ProjectSection((SiteBuilderAliases.SectionStyleHeadingColor, "#101010"));

        Assert.All(SectionStyleCatalog.For(recipe), style => Assert.Null(style.Preview));
    }

    [Fact]
    public void A_band_styles_colours_are_resolved_for_a_preview()
    {
        ThemeRecipe recipe = ProjectSection(
            (SiteBuilderAliases.SectionStyleHeadingColor, "color.text.heading"),
            (SiteBuilderAliases.SectionStyleHighlightColor, "#fff2a8"));

        DesignSectionStyle style = Assert.Single(
            SectionStyleCatalog.For(
                recipe,
                new Dictionary<string, string> { ["color.text.heading"] = "#0b0b0b" },
                []),
            s => !s.IsDefault);

        Assert.Equal("#0b0b0b", style.Preview?.Heading);
        Assert.Equal("#fff2a8", style.Preview?.Highlight);
        Assert.Null(style.Preview?.Text);
    }

    [Fact]
    public void A_button_styles_gradient_is_resolved_for_a_preview()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeButtonStyles] = Entry(
                    ButtonKey,
                    SiteBuilderAliases.ThemeButtonStyleKey,
                    (SiteBuilderAliases.ButtonStyleGradientFrom, "#112233"),
                    (SiteBuilderAliases.ButtonStyleGradientTo, "#445566")),
            },
            previous: null);

        DesignButtonStyle style = Assert.Single(
            ButtonStyleCatalog.For(recipe, new Dictionary<string, string>(), []),
            s => s.Id == StyleRegistry.ButtonIdFor(ButtonKey));

        Assert.Equal("linear-gradient(135deg,#112233,#445566)", style.Preview?.Background);
    }
}
