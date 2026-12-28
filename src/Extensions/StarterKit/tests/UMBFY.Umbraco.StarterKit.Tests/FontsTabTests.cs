using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Strings;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.PropertyRules;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105 Fonts tab: font families first, then body text, headings, heading styles and text details.</summary>
public sealed class FontsTabTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    [Fact]
    public void Every_fonts_field_belongs_to_a_declared_group_in_the_order_an_editor_works()
    {
        string[] groups = NativeThemeProperties.FontsGroups.Select(g => g.Alias).ToArray();
        NativeThemeProperty[] fonts = NativeThemeProperties.All.Where(p => p.Tab == NativeThemeProperties.FontsTab).ToArray();
        Assert.All(fonts, p => Assert.Contains(p.Group, groups));

        // 0.105: the set first, then the two fonts it fills; body text; and the one place to add your own font.
        Assert.Equal(["families", "body", "library"], groups);
        Assert.Equal("fontSet", fonts.Where(p => p.Group == "families").MinBy(p => p.SortOrder)!.Alias);
        Assert.Equal("families", fonts.Single(p => p.Alias == "fontHeadingId").Group);
        Assert.Equal("families", fonts.Single(p => p.Alias == "fontBodyId").Group);
        Assert.Equal("library", fonts.Single(p => p.Alias == SiteBuilder.SiteBuilderAliases.ThemeFonts).Group);
        // The heading type settings and the typography rows are in the Headings library.
        Assert.DoesNotContain(fonts, p => p.Alias is "typeScale" or "typeHeadingWeight" || p.Alias == SiteBuilder.SiteBuilderAliases.ThemeTypography);
    }

    [Fact]
    public void An_upgraded_theme_has_its_loose_font_fields_moved_into_groups_with_nothing_removed()
    {
        var theme = new ContentType(Strings, -1) { Alias = "umbfyTheme" };
        string tab = NativeThemeProperties.FontsTab;
        string advanced = NativeThemeProperties.AdvancedTab;
        foreach (string alias in new[] { "fontHeadingId", "fontBodyId", "typeBaseSize", "fontHosting", "typeBodyWeight", "fontBodyFiles" })
        {
            theme.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, alias) { Name = alias }, tab, "Fonts");
        }

        theme.AddPropertyGroup(advanced, "Advanced");
        foreach (PropertyGroup g in theme.PropertyGroups)
        {
            g.Type = PropertyGroupType.Tab;
        }

        Assert.True(StarterKitComponentSchemaInstaller.ArrangeFontsTab(theme)
            | StarterKitComponentSchemaInstaller.ArrangeTabGroups(theme, advanced, NativeThemeProperties.AdvancedGroups));

        Assert.Equal(6, theme.PropertyTypes.Count());
        Assert.Equal(["fontHeadingId", "fontBodyId", "fontHosting"], Group(theme, tab + "/families"));
        Assert.Equal(["typeBaseSize"], Group(theme, tab + "/body"));
        Assert.Equal(["typeBodyWeight"], Group(theme, advanced + "/textDetails"));
        Assert.Equal(["fontBodyFiles"], Group(theme, advanced + "/ownFontFiles"));
        Assert.Empty(theme.PropertyGroups.First(g => g.Alias == tab).PropertyTypes!);
        Assert.Equal("Fonts", theme.PropertyGroups.First(g => g.Alias == tab + "/families").Name);

        // A group with none of the theme's fields is not created, and a second run changes nothing.
        Assert.DoesNotContain(theme.PropertyGroups, g => g.Alias == tab + "/library");
        Assert.False(StarterKitComponentSchemaInstaller.ArrangeFontsTab(theme)
            | StarterKitComponentSchemaInstaller.ArrangeTabGroups(theme, advanced, NativeThemeProperties.AdvancedGroups));
        Assert.False(StarterKitComponentSchemaInstaller.RemoveEmptyTabs(theme));
    }

    [Fact]
    public void An_upgraded_theme_has_its_colour_fields_moved_from_Colours_to_Advanced_with_nothing_removed()
    {
        // 0.105: the Colours tab holds only the palettes; the nine colour values live in Advanced › Colour values.
        var theme = new ContentType(Strings, -1) { Alias = "umbfyTheme" };
        string colours = NativeThemeProperties.ColoursTab;
        string advanced = NativeThemeProperties.AdvancedTab;
        foreach (string alias in new[] { "colorPalette", "colorPrimary", "colorDark" })
        {
            theme.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, alias) { Name = alias }, colours, "Colours");
        }

        theme.AddPropertyType(new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, "customCss") { Name = "customCss" }, advanced, "Advanced");
        theme.PropertyGroups.First(g => g.Alias == colours).Type = PropertyGroupType.Tab;
        theme.PropertyGroups.First(g => g.Alias == advanced).Type = PropertyGroupType.Tab;

        Assert.True(StarterKitComponentSchemaInstaller.ArrangeTabGroups(theme, advanced, NativeThemeProperties.AdvancedGroups));

        Assert.Equal(4, theme.PropertyTypes.Count());
        Assert.Equal(["colorPalette"], theme.PropertyGroups.First(g => g.Alias == colours).PropertyTypes!.Select(p => p.Alias));
        Assert.Equal(["colorDark", "colorPrimary"], Group(theme, advanced + "/colourValues").Order());
        Assert.Equal("Colour values", theme.PropertyGroups.First(g => g.Alias == advanced + "/colourValues").Name);
        Assert.False(StarterKitComponentSchemaInstaller.ArrangeTabGroups(theme, advanced, NativeThemeProperties.AdvancedGroups));
    }

    [Fact]
    public void Own_font_fields_show_only_while_your_own_font_is_picked()
    {
        Guid themeKey = Guid.NewGuid();
        Dictionary<string, Guid> properties = new[]
            {
                "fontHeadingId", "fontHeadingName", "fontHeadingCategory", "fontHeadingFiles",
                "fontBodyId", "fontBodyName", "fontBodyCategory", "fontBodyFiles",
            }
            .ToDictionary(a => a, _ => Guid.NewGuid(), StringComparer.OrdinalIgnoreCase);

        RulesExport export = StarterKitPropertyRules.Build([new RuleElement(themeKey, "umbfyTheme", properties)], DateTimeOffset.UnixEpoch);

        Assert.Equal(2, export.Rules.Count);
        ExportedRule heading = export.Rules.Single(r => r.Specification.Condition.Conditions[0].PropertyAlias == "fontHeadingId");
        Assert.Equal("equals", heading.Specification.Condition.Conditions[0].Operator);
        Assert.Equal(["custom"], heading.Specification.Condition.Conditions[0].Values);
        Assert.Equal(["fontHeadingName", "fontHeadingCategory", "fontHeadingFiles"], heading.Specification.Targets.Select(t => t.PropertyAlias));
        Assert.All(heading.Specification.Targets, t => Assert.Equal("hide", t.OnMismatch.Visibility));
    }

    [Fact]
    public void The_font_library_is_renamed_your_fonts_unless_the_site_named_it_itself()
    {
        var theme = new ContentType(Strings, -1) { Alias = "umbfyTheme" };
        theme.AddPropertyType(new PropertyType(Strings, "Umbraco.BlockList", ValueStorageType.Ntext, SiteBuilder.SiteBuilderAliases.ThemeFonts) { Name = "Font library" }, NativeThemeProperties.FontsTab, "Fonts");

        Assert.True(StarterKitComponentSchemaInstaller.RenameFontLibrary(theme));
        Assert.Equal("Your fonts", theme.PropertyTypes.Single().Name);
        Assert.False(StarterKitComponentSchemaInstaller.RenameFontLibrary(theme));

        theme.PropertyTypes.Single().Name = "Brand fonts";
        Assert.False(StarterKitComponentSchemaInstaller.RenameFontLibrary(theme));
        Assert.Equal("Brand fonts", theme.PropertyTypes.Single().Name);
    }

    private static string[] Group(IContentType theme, string alias) =>
        theme.PropertyGroups.First(g => g.Alias == alias).PropertyTypes!.OrderBy(t => t.SortOrder).Select(t => t.Alias).ToArray();
}
