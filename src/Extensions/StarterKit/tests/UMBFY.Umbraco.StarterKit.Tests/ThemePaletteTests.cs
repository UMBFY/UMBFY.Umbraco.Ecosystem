using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class ThemePaletteTests
{
    public static TheoryData<string> Ids()
    {
        TheoryData<string> data = [];
        foreach (ThemePalette p in ThemePaletteCatalog.All)
        {
            data.Add(p.Id);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void EveryPalette_PassesEveryContrastCheck_NotOnlyTheBlockingOnes(string id)
    {
        // A ready-made combination is a promise that it reads well: it must not hand the editor a warning on
        // the first save, so the non-blocking checks (muted text, links, button labels) are required too.
        ThemePalette palette = ThemePaletteCatalog.Find(id)!;
        IReadOnlyList<ContrastCheck> checks = ThemeContrastChecker.Check(palette.Colors);
        Assert.NotEmpty(checks);
        Assert.All(checks, c => Assert.True(c.Passes,
            $"{palette.Name}: {c.Label} is {c.Ratio:0.00}:1, needs {c.Required}:1 ({c.Foreground} on {c.Background})."));
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void EveryPalette_FillsEveryColourField_AndNothingElse(string id)
    {
        IReadOnlyDictionary<string, string> values = ThemePaletteCatalog.Find(id)!.Values();
        Assert.Equal(ThemePaletteCatalog.ColourAliases.OrderBy(a => a), values.Keys.OrderBy(a => a));
        Assert.All(values.Values, v => Assert.Matches("^#[0-9A-Fa-f]{6}$", v));
    }

    [Fact]
    public void TheColourAliases_AreTheThemesColourValues()
    {
        // 0.105: the colour values moved from the Colours tab to Advanced › Colour values; palettes set them.
        string[] tab = NativeThemeProperties.All
            .Where(p => p.Tab == NativeThemeProperties.AdvancedTab && p.Group == "colourValues" && p.Kind == NativeThemeValueKind.Color)
            .Select(p => p.Alias)
            .OrderBy(a => a)
            .ToArray();
        Assert.Equal(tab, ThemePaletteCatalog.ColourAliases.OrderBy(a => a));
    }

    [Fact]
    public void Ids_AreUnique_AndStable()
    {
        Assert.Equal(ThemePaletteCatalog.All.Count, ThemePaletteCatalog.All.Select(p => p.Id).Distinct().Count());
        // Stored on themes: these may never be renamed or removed.
        foreach (string id in new[] { "ocean", "slate", "midnight", "lavender", "forest", "mint", "sunset", "terracotta", "rose", "coral", "gold", "mono" })
        {
            Assert.NotNull(ThemePaletteCatalog.Find(id));
        }
    }
}
