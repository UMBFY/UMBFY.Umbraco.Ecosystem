using System.Text.Json;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105: the style libraries cover every field they edit, so nothing is left only in Advanced.</summary>
public sealed class StyleLibraryTests
{
    [Fact]
    public void The_Sections_library_covers_every_base_section_field()
    {
        string[] baseFields = NativeThemeProperties.All
            .Where(p => p.Group == StyleLibraries.Sections.ValuesGroup && p.Kind != NativeThemeValueKind.Collection)
            .Select(p => p.Alias)
            .Order()
            .ToArray();

        Assert.Equal(24, baseFields.Length);
        Assert.Equal(
            baseFields,
            StyleLibraries.Sections.Fields.Where(f => f.BaseAlias is not null).Select(f => f.BaseAlias!).Order());
    }

    [Fact]
    public void The_Sections_library_covers_every_field_of_a_named_section_style()
    {
        // Every field the collection writes for a style, from a style with every setting filled in.
        var style = new RecipeSectionStyle { Id = "umbfy-s1", Name = "Dark band" };
        foreach (var property in typeof(RecipeSectionStyle).GetProperties().Where(p => p.CanWrite && p.Name is not ("Id" or "Name")))
        {
            if (property.PropertyType == typeof(string))
            {
                property.SetValue(style, "value");
            }
            else if (property.PropertyType == typeof(int?))
            {
                property.SetValue(style, 90);
            }
        }

        string json = NativeStyleCollections.Sections(new RecipeSections { Styles = [style] })!;
        using JsonDocument doc = JsonDocument.Parse(json);
        string[] written = doc.RootElement.GetProperty("contentData")[0].GetProperty("values").EnumerateArray()
            .Select(v => v.GetProperty("alias").GetString()!)
            .Where(a => a != SiteBuilderAliases.SectionStyleName)
            .Order()
            .ToArray();

        Assert.NotEmpty(written);
        Assert.Equal(
            written,
            StyleLibraries.Sections.Fields.Where(f => f.NamedAlias is not null).Select(f => f.NamedAlias!).Order());
    }

    [Fact]
    public void The_Buttons_library_covers_every_base_button_field()
    {
        string[] baseFields = NativeThemeProperties.All
            .Where(p => p.Group == StyleLibraries.Buttons.ValuesGroup && p.Kind != NativeThemeValueKind.Collection)
            .Select(p => p.Alias)
            .Order()
            .ToArray();

        Assert.Equal(21, baseFields.Length);
        Assert.Equal(
            baseFields,
            StyleLibraries.Buttons.Fields.Where(f => f.BaseAlias is not null).Select(f => f.BaseAlias!).Order());
    }

    [Fact]
    public void The_Buttons_library_covers_every_field_of_a_named_button_style()
    {
        var style = new RecipeButtonStyle { Id = StyleRegistry.ButtonPrefix + "1", Name = "Outline" };
        foreach (var property in typeof(RecipeButtonStyle).GetProperties().Where(p => p.CanWrite && p.Name is not ("Id" or "Name")))
        {
            if (property.PropertyType == typeof(string))
            {
                property.SetValue(style, "value");
            }
            else if (property.PropertyType == typeof(int?))
            {
                property.SetValue(style, 90);
            }
        }

        string json = NativeStyleCollections.Buttons(new RecipeButtons { Styles = [style] })!;
        using JsonDocument doc = JsonDocument.Parse(json);
        string[] written = doc.RootElement.GetProperty("contentData")[0].GetProperty("values").EnumerateArray()
            .Select(v => v.GetProperty("alias").GetString()!)
            .Where(a => a != SiteBuilderAliases.ButtonStyleName)
            .Order()
            .ToArray();

        Assert.Equal(25, written.Length);
        Assert.Equal(
            written,
            StyleLibraries.Buttons.Fields.Where(f => f.NamedAlias is not null).Select(f => f.NamedAlias!).Order());
    }

    [Fact]
    public void Every_field_sits_in_a_declared_group_and_has_one_role()
    {
        foreach (StyleLibrary library in StyleLibraries.All)
        {
            string[] groups = library.Groups.Select(g => g.Alias).ToArray();
            Assert.All(library.Fields, f => Assert.Contains(f.Group, groups));
            Assert.Equal(library.Fields.Count, library.Fields.Select(f => f.Role).Distinct().Count());
            Assert.All(library.Fields, f => Assert.True(f.BaseAlias is not null || f.NamedAlias is not null));
        }
    }

    [Fact]
    public void Each_library_sits_alone_on_its_tab_and_the_client_gets_its_field_map()
    {
        foreach (StyleLibrary each in StyleLibraries.All)
        {
            NativeThemeProperty only = Assert.Single(NativeThemeProperties.All, p => p.Tab == each.Tab);
            Assert.Equal(each.Alias, only.Alias);
        }

        StyleLibrary library = StyleLibraries.Sections;
        NativeThemeProperty property = Assert.Single(NativeThemeProperties.All, p => p.Tab == NativeThemeProperties.SectionsTab);
        Assert.Equal(library.Alias, property.Alias);
        Assert.Equal(NativeThemeValueKind.Library, property.Kind);

        using JsonDocument config = JsonDocument.Parse(library.ToConfigJson());
        Assert.Equal("sections", config.RootElement.GetProperty("kind").GetString());
        Assert.Equal(SiteBuilderAliases.ThemeSectionStyles, config.RootElement.GetProperty("collectionAlias").GetString());
        Assert.Equal(library.Fields.Count, config.RootElement.GetProperty("fields").GetArrayLength());
        Assert.Equal(SiteBuilderAliases.SectionBaseScheme, config.RootElement.GetProperty("fields")[0].GetProperty("baseAlias").GetString());
    }
}
