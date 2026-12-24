using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// THEME-R04 / ADR-0020: the Button Style registry is edited as a native Block List on the Buttons tab, and each
/// entry's own key is its style id, so a style keeps its identity through renames and reordering.
/// </summary>
public sealed class ButtonStyleCollectionTests
{
    private static readonly Guid FirstKey = Guid.Parse("21111111-2222-4333-8444-555555555551");
    private static readonly Guid SecondKey = Guid.Parse("21111111-2222-4333-8444-555555555552");

    private static string Blocks(params string[] entries) =>
        $$"""{"layout":{"Umbraco.BlockList":[]},"contentData":[{{string.Join(',', entries)}}],"settingsData":[]}""";

    private static string Entry(Guid key, params (string Alias, string Value)[] fields)
    {
        string values = string.Join(
            ',',
            fields.Select(f => $$"""{"editorAlias":"Umbraco.TextBox","culture":null,"segment":null,"alias":"{{f.Alias}}","value":"{{f.Value}}"}"""));

        return $$"""{"key":"{{key}}","contentTypeKey":"a1000001-0008-4000-8000-0000000000c1","values":[{{values}}]}""";
    }

    private static RecipeButtons? Project(string? blockValue, ThemeRecipe? previous = null) =>
        ThemeRecipeProjection.Project(
            blockValue is null
                ? new Dictionary<string, string?>()
                : new Dictionary<string, string?> { [SiteBuilderAliases.ThemeButtonStyles] = blockValue },
            previous).Buttons;

    /// <summary>The styles a theme defined, without the permanent Base Button the registry always carries.</summary>
    private static IReadOnlyList<RecipeButtonStyle> Custom(RecipeButtons? buttons) =>
        [.. (buttons?.Styles ?? []).Where(s => s.Id != StyleRegistry.ButtonDefaultId)];

    // ------------------------------------------------------------------ ids

    [Fact]
    public void A_style_id_is_derived_from_the_entry_key()
    {
        string id = StyleRegistry.ButtonIdFor(FirstKey);

        Assert.Equal("umbfy-btn-" + FirstKey.ToString("N"), id);
        Assert.True(StyleRegistry.IsButtonId(id));
        Assert.NotEqual(StyleRegistry.ButtonIdFor(SecondKey), id);
    }

    [Theory]
    [InlineData("umbfy-btn-21111111222243338444555555555551", true)]
    [InlineData("umbfy-btn-1", true)]
    [InlineData("umbfy-button-default", true)]
    [InlineData("umbfy-btn-21111111222243338444555555555551x", false)]
    [InlineData("umbfy-btn-2111111122224333844455555555555", false)]
    public void IsButtonId_accepts_the_base_the_key_form_and_the_sequential_form(string id, bool expected) =>
        Assert.Equal(expected, StyleRegistry.IsButtonId(id));

    // ------------------------------------------------------------------ projection

    [Fact]
    public void Entries_project_in_order_with_their_fields()
    {
        RecipeButtons? buttons = Project(Blocks(
            Entry(
                FirstKey,
                (SiteBuilderAliases.ButtonStyleName, "Call to action"),
                (SiteBuilderAliases.ButtonStyleBase, "solid"),
                (SiteBuilderAliases.ButtonStyleScheme, "accent"),
                (SiteBuilderAliases.ButtonStyleShape, "pill"),
                (SiteBuilderAliases.ButtonStyleSize, "roomy"),
                (SiteBuilderAliases.ButtonStyleCase, "uppercase"),
                (SiteBuilderAliases.ButtonStyleWeight, "bold")),
            Entry(SecondKey, (SiteBuilderAliases.ButtonStyleName, "Quiet"), (SiteBuilderAliases.ButtonStyleBase, "ghost"))));

        IReadOnlyList<RecipeButtonStyle> custom = Custom(buttons);
        Assert.Equal(2, custom.Count);

        RecipeButtonStyle first = custom[0];
        Assert.Equal(StyleRegistry.ButtonIdFor(FirstKey), first.Id);
        Assert.Equal("Call to action", first.Name);
        Assert.Equal("solid", first.Base);
        Assert.Equal("accent", first.Scheme);
        Assert.Equal("pill", first.Shape);
        Assert.Equal("roomy", first.Size);
        Assert.Equal("uppercase", first.Case);
        Assert.Equal("bold", first.Weight);

        RecipeButtonStyle second = custom[1];
        Assert.Equal(StyleRegistry.ButtonIdFor(SecondKey), second.Id);
        Assert.Equal("ghost", second.Base);
        // Fields left empty follow the theme, so they stay unset rather than taking a value.
        Assert.Null(second.Shape);
        Assert.Null(second.Size);
        Assert.Null(second.Case);
        Assert.Null(second.Weight);
    }

    [Fact]
    public void An_empty_base_or_colour_falls_back_to_the_base_buttons_own_values()
    {
        RecipeButtonStyle style = Assert.Single(
            Custom(Project(Blocks(Entry(FirstKey, (SiteBuilderAliases.ButtonStyleName, "Plain"))))));

        Assert.Equal("solid", style.Base);
        Assert.Equal("brand", style.Scheme);
    }

    [Fact]
    public void The_registry_always_carries_the_permanent_base_button()
    {
        RecipeButtons? buttons = Project(Blocks(Entry(FirstKey, (SiteBuilderAliases.ButtonStyleName, "One"))));

        Assert.Contains(buttons!.Styles!, s => s.Id == StyleRegistry.ButtonDefaultId);
    }

    [Fact]
    public void An_unreadable_value_keeps_the_stored_registry()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Buttons = new RecipeButtons { Styles = [new RecipeButtonStyle { Id = "umbfy-btn-1", Name = "Old" }] },
        }.Normalize();

        Assert.Equal("umbfy-btn-1", Assert.Single(Custom(Project("{ not json", previous))).Id);
        Assert.Equal("umbfy-btn-1", Assert.Single(Custom(Project("\"a string\"", previous))).Id);
    }

    [Fact]
    public void An_absent_or_unmigrated_value_keeps_the_stored_registry_but_a_clear_empties_it()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Buttons = new RecipeButtons { Styles = [new RecipeButtonStyle { Id = "umbfy-btn-1", Name = "Old" }] },
        }.Normalize();

        // The property is not on the document type yet.
        Assert.Equal("umbfy-btn-1", Assert.Single(Custom(Project(null, previous))).Id);

        // It is, but nothing native has ever been written: still unmigrated.
        Assert.Equal("umbfy-btn-1", Assert.Single(Custom(Project(string.Empty, previous))).Id);

        // One native value makes the theme migrated, so an emptied collection is a choice: the theme's own
        // styles go, and only the permanent Base Button is left.
        ThemeRecipe cleared = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["colorPrimary"] = "#123456",
                [SiteBuilderAliases.ThemeButtonStyles] = string.Empty,
            },
            previous);

        Assert.Empty(Custom(cleared.Buttons));
        Assert.Contains(cleared.Buttons!.Styles!, s => s.Id == StyleRegistry.ButtonDefaultId);
    }

    // ------------------------------------------------------------------ catalogue and CSS

    [Fact]
    public void A_projected_style_is_offered_by_the_catalogue_and_compiles_to_CSS_under_its_id()
    {
        ThemeRecipe recipe = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                [SiteBuilderAliases.ThemeButtonStyles] = Blocks(Entry(
                    FirstKey,
                    (SiteBuilderAliases.ButtonStyleName, "Call to action"),
                    (SiteBuilderAliases.ButtonStyleScheme, "accent"))),
            },
            null);

        string id = StyleRegistry.ButtonIdFor(FirstKey);
        Assert.Contains(ButtonStyleCatalog.For(recipe), s => s.Id == id && s.Name == "Call to action");
        Assert.Contains(".umbfy-btn.umbfy-btn--" + id, ButtonStyleCatalog.Css(recipe.Buttons), StringComparison.Ordinal);
    }

    [Fact]
    public void The_base_button_is_offered_even_when_a_theme_has_no_registry()
    {
        Assert.Contains(
            ButtonStyleCatalog.For(new ThemeRecipe()),
            s => s.Id == StyleRegistry.ButtonDefaultId && s.IsDefault);
    }
}
