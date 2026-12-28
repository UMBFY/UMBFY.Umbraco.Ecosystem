using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #434: the theme's font fields are a picker, not a text box, and a font of the site's own has a
/// native owner for its files (ADR-0020: the native properties are the editing surface).
/// </summary>
public sealed class NativeFontPickerTests
{
    private static NativeThemeProperty Property(string alias) =>
        NativeThemeProperties.All.Single(p => p.Alias == alias);

    [Theory]
    [InlineData("fontHeadingId", "Fonts.Heading.Id")]
    [InlineData("fontBodyId", "Fonts.Body.Id")]
    public void The_font_fields_are_pickers(string alias, string path)
    {
        NativeThemeProperty property = Property(alias);

        Assert.Equal(NativeThemeValueKind.Font, property.Kind);
        Assert.Equal(path, property.RecipePath);
        Assert.Equal(NativeThemeProperties.FontsTab, property.Tab);
    }

    [Theory]
    [InlineData("fontHeadingFiles", "Fonts.Heading.Files")]
    [InlineData("fontBodyFiles", "Fonts.Body.Files")]
    public void A_custom_font_owns_its_files_natively(string alias, string path)
    {
        NativeThemeProperty property = Property(alias);

        Assert.Equal(NativeThemeValueKind.MediaFiles, property.Kind);
        Assert.Equal(path, property.RecipePath);

        // 0.105: kept and still read, under Advanced; a font of the site's own is added under Fonts › Your fonts.
        Assert.Equal(NativeThemeProperties.AdvancedTab, property.Tab);
    }

    [Fact]
    public void The_picker_is_registered_as_a_property_editor()
    {
        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.FontPicker);
        Assert.Equal("Umbfy.StarterKit.PropertyEditorUi.FontPicker", PropertyEditorCatalog.FontPicker);
    }

    [Fact]
    public void The_fields_keep_their_own_data_types()
    {
        Assert.NotEqual(ThemeChoiceSets.FontPickerKey, ThemeChoiceSets.FontFilesKey);
        Assert.NotEqual(ThemeChoiceSets.FontPickerKey, ThemeChoiceSets.ButtonStylePickerKey);
        Assert.NotEqual(ThemeChoiceSets.FontFilesKey, ThemeChoiceSets.ColorKey);
        Assert.DoesNotContain(ThemeChoiceSets.All, s => s.Key == ThemeChoiceSets.FontPickerKey || s.Key == ThemeChoiceSets.FontFilesKey);
    }

    [Fact]
    public void Resolved_files_are_projected_onto_the_custom_font()
    {
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "custom",
                ["fontHeadingName"] = "Brand Sans",
                ["fontHeadingCategory"] = "sans",
                ["fontHeadingFiles"] = """[{"url":"/media/a/brand-bold.woff2","weight":700,"style":"normal"},{"url":"/media/a/brand.woff2","weight":400,"style":"normal"}]""",
            },
            null);

        Assert.Equal("custom", projected.Fonts.Heading.Id);
        Assert.Equal("Brand Sans", projected.Fonts.Heading.Name);
        Assert.Equal(2, projected.Fonts.Heading.Files!.Count);
        Assert.Equal("/media/a/brand-bold.woff2", projected.Fonts.Heading.Files![0].Url);
        Assert.Equal(700, projected.Fonts.Heading.Files![0].Weight);
        Assert.Equal("custom:brand-sans", projected.Fonts.Heading.Resolve().Id);
    }

    [Fact]
    public void An_emptied_files_field_clears_the_files()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Sans", Category = "sans", Files = [new RecipeFontFile { Url = "/media/a/brand.woff2" }] },
            },
        }.Normalize();

        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "custom",
                ["fontHeadingName"] = "Brand Sans",
                ["fontHeadingFiles"] = string.Empty,
            },
            previous);

        Assert.Null(projected.Fonts.Heading.Files);
        Assert.Equal("custom", projected.Fonts.Heading.Id);
    }

    [Fact]
    public void A_files_field_that_has_never_been_written_keeps_the_stored_files()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Sans", Category = "sans", Files = [new RecipeFontFile { Url = "/media/a/brand.woff2" }] },
            },
        }.Normalize();

        // No alias at all: an older document type, before this property existed.
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?> { ["fontHeadingId"] = "custom", ["fontHeadingName"] = "Brand Sans" },
            previous);

        Assert.Equal("/media/a/brand.woff2", Assert.Single(projected.Fonts.Heading.Files!).Url);
    }

    [Fact]
    public void An_unreadable_files_value_keeps_the_stored_files()
    {
        ThemeRecipe previous = new ThemeRecipe
        {
            Fonts = new RecipeFonts
            {
                Heading = new RecipeFont { Id = "custom", Name = "Brand Sans", Category = "sans", Files = [new RecipeFontFile { Url = "/media/a/brand.woff2" }] },
            },
        }.Normalize();

        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "custom",
                ["fontHeadingName"] = "Brand Sans",
                ["fontHeadingFiles"] = "not json",
            },
            previous);

        Assert.Equal("/media/a/brand.woff2", Assert.Single(projected.Fonts.Heading.Files!).Url);
    }

    [Fact]
    public void A_file_the_browser_cannot_load_is_dropped_by_the_recipe()
    {
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "custom",
                ["fontHeadingName"] = "Brand Sans",
                ["fontHeadingFiles"] = """[{"url":"/media/a/brand.ttf","weight":400,"style":"normal"},{"url":"https://cdn.example.com/brand.woff2","weight":400,"style":"normal"}]""",
            },
            null);

        Assert.Null(projected.Fonts.Heading.Files);
    }

    [Fact]
    public void Choosing_a_catalogue_font_drops_the_custom_font_data()
    {
        ThemeRecipe projected = ThemeRecipeProjection.Project(
            new Dictionary<string, string?>
            {
                ["fontHeadingId"] = "google:inter",
                ["fontHeadingName"] = "Brand Sans",
                ["fontHeadingFiles"] = """[{"url":"/media/a/brand.woff2","weight":400,"style":"normal"}]""",
            },
            null);

        Assert.Equal("google:inter", projected.Fonts.Heading.Id);
        Assert.Null(projected.Fonts.Heading.Files);
        Assert.Null(projected.Fonts.Heading.Name);
    }
}
