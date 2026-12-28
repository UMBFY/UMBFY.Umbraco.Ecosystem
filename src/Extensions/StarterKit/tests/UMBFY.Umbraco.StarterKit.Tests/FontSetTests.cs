using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: the Fonts tab shows what an editor needs: a font set, the two fonts, body size and line height, and one
/// place to upload a font of their own. Fine-tuning and the earlier own-font fields moved to Advanced, kept.
/// </summary>
public sealed class FontSetTests
{
    [Fact]
    public void Every_font_a_set_names_is_in_the_catalogue()
    {
        string ts = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/src/property-editors/font-set-picker.element.ts"));
        string[] ids = Regex.Matches(ts, @"(?:heading|body): ""((?:google|system):[a-z0-9-]+)""").Select(m => m.Groups[1].Value).Distinct().ToArray();
        Assert.True(ids.Length >= 10);
        Assert.All(ids, id => Assert.NotNull(ThemeFontCatalog.Find(id)));
    }

    [Fact]
    public void The_fonts_tab_holds_only_what_an_editor_needs()
    {
        Assert.Equal(
            ["fontSet", "fontHeadingId", "fontBodyId", "fontHosting", "typeBaseSize", "typeLineHeight", SiteBuilder.SiteBuilderAliases.ThemeFonts],
            NativeThemeProperties.All.Where(p => p.Tab == NativeThemeProperties.FontsTab)
                .OrderBy(p => NativeThemeProperties.FontsGroups.First(g => g.Alias == p.Group).SortOrder).ThenBy(p => p.SortOrder)
                .Select(p => p.Alias));
        Assert.Equal(NativeThemeValueKind.FontSet, NativeThemeProperties.All.Single(p => p.Alias == "fontSet").Kind);
    }

    [Theory]
    [InlineData("fontHeadingName", "ownFontFiles")]
    [InlineData("fontBodyFiles", "ownFontFiles")]
    [InlineData("typeBodyWeight", "textDetails")]
    [InlineData("typeLinkUnderline", "textDetails")]
    public void Fine_tuning_and_earlier_own_font_fields_are_kept_under_advanced(string alias, string group)
    {
        NativeThemeProperty property = NativeThemeProperties.All.Single(p => p.Alias == alias);
        Assert.Equal(NativeThemeProperties.AdvancedTab, property.Tab);
        Assert.Equal(group, property.Group);
        Assert.Contains(NativeThemeProperties.AdvancedGroups, g => g.Alias == group);
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
