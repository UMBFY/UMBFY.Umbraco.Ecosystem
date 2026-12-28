using System.Reflection;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Strings;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105 backoffice clean-up: empty theme tabs, unnamed styles and the back-to-top script.</summary>
public sealed class BackofficeCleanupTests
{
    private static readonly IShortStringHelper Strings = new DefaultShortStringHelper(new DefaultShortStringHelperConfig());

    [Fact]
    public void Empty_theme_tabs_are_removed_and_tabs_with_fields_are_kept()
    {
        var theme = new ContentType(Strings, -1) { Alias = "umbfyTheme" };
        theme.AddPropertyGroup("design", "Design");
        theme.AddPropertyType(
            new PropertyType(Strings, "Umbraco.TextBox", ValueStorageType.Nvarchar, "colorPrimary") { Name = "Primary" },
            "themeColours",
            "Colours");

        Assert.True(StarterKitComponentSchemaInstaller.RemoveEmptyTabs(theme));

        Assert.DoesNotContain(theme.PropertyGroups, g => g.Alias == "design");
        Assert.Contains(theme.PropertyGroups, g => g.Alias == "themeColours");
        Assert.NotNull(theme.PropertyTypes.FirstOrDefault(p => p.Alias == "colorPrimary"));
        Assert.False(StarterKitComponentSchemaInstaller.RemoveEmptyTabs(theme));
    }

    [Fact]
    public void Unnamed_styles_get_a_readable_name_not_their_id()
    {
        RecipeButtonStyle button = new RecipeButtonStyle { Id = "umbfy-btn-7ce7b0e7e63f4d6c8f9c45350ad88b04", Name = "" }.NormalizeFields();
        Assert.Equal(ButtonStyleCatalog.UnnamedName, button.Name);
        Assert.Equal("umbfy-btn-7ce7b0e7e63f4d6c8f9c45350ad88b04", button.Id);
    }

    [Fact]
    public void Every_page_loads_the_back_to_top_script()
    {
        string root = Root();
        string helpers = System.IO.File.ReadAllText(Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/UmbfyHtmlHelperExtensions.cs"));
        Assert.Contains("umbfy-back-to-top.js", helpers, StringComparison.Ordinal);

        string js = System.IO.File.ReadAllText(Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-back-to-top.js"));
        Assert.Contains("prefers-reduced-motion: reduce", js, StringComparison.Ordinal);
        Assert.Contains("\"Back to top\"", js, StringComparison.Ordinal);

        string css = System.IO.File.ReadAllText(Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        Assert.Contains(".umbfy-back-to-top.is-visible", css, StringComparison.Ordinal);
        Assert.Contains("@media print { .umbfy-back-to-top { display: none; } }", css, StringComparison.Ordinal);
    }

    [Fact]
    public void Palette_field_moves_to_text_storage_so_it_can_keep_the_themes_own_palettes()
    {
        Assert.NotEqual(SiteBuilderAliases.ColourPaletteDataTypeKey, SiteBuilderAliases.ColourPaletteLibraryDataTypeKey);

        string root = Root();
        string native = System.IO.File.ReadAllText(Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.NativeTheme.cs"));
        int at = native.IndexOf("SiteBuilderAliases.ColourPaletteLibraryDataTypeKey,", StringComparison.Ordinal);
        Assert.True(at > 0);
        Assert.Contains("ValueStorageType.Ntext", native[at..(at + 600)], StringComparison.Ordinal);

        // An upgraded site's field is re-pointed from the 512-character Nvarchar data type, not left on it.
        string themes = System.IO.File.ReadAllText(Path.Combine(root, "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema/StarterKitComponentSchemaInstaller.Themes.cs"));
        Assert.Contains("[SiteBuilderAliases.ColourPaletteDataTypeKey]", themes, StringComparison.Ordinal);
        Assert.Contains("\"colorPalette\",", themes, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!System.IO.File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
