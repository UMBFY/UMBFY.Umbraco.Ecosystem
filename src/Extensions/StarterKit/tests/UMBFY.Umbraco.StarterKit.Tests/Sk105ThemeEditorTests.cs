using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;
using System.Text.RegularExpressions;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.105: two defects a browser found on the theme's native tabs, and the guards that would have found them
/// without one. Both are about what an editor sees, so both are checked against the source that renders it.
/// </summary>
public sealed partial class Sk105ThemeEditorTests
{
    private static string PackageDirectory()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit");
    }

    [GeneratedRegex(@"blockLabel:\s*""\{\{")]
    private static partial Regex AngularBlockLabel();

    [GeneratedRegex(@"blockLabel:\s*BlockLabel\(")]
    private static partial Regex SharedBlockLabel();

    [Fact]
    public void NoBlockLabel_UsesTheAngularSpelling_ThatUmbraco18PrintsVerbatim()
    {
        // Umbraco 18 renders a block's label through UFM, whose marker is `{=alias}`. The AngularJS backoffice
        // took `{{alias}}`, and that spelling is not interpreted: the panel's title showed "Add {{buttonName}}"
        // to every editor adding a button style, and the same in three other collections.
        string root = PackageDirectory();
        List<string> offenders = [];
        int labels = 0;
        foreach (string file in Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories))
        {
            string text = File.ReadAllText(file);
            if (AngularBlockLabel().IsMatch(text))
            {
                offenders.Add(Path.GetFileName(file));
            }

            labels += SharedBlockLabel().Matches(text).Count;
        }

        Assert.Empty(offenders);
        Assert.True(labels >= 4, $"Expected the theme's block collections to label themselves; found {labels}.");
    }

    [Fact]
    public void TheGradientAngle_IsTurnedOnTheDial_NotTypedIntoANumberBox()
    {
        // The dial existed, but only inside the Theme Designer editor, which no property points at any more.
        // On the native tabs the angle was a bare Umbraco.Integer box, which is what an editor actually met.
        string native = File.ReadAllText(Path.Combine(
            PackageDirectory(), "Components", "Schema", "StarterKitComponentSchemaInstaller.NativeTheme.cs"));

        Assert.Contains("PropertyEditorCatalog.AngleDial", native, StringComparison.Ordinal);
        foreach (string alias in new[] { "ButtonStyleGradientAngle", "SectionStyleGradientAngle" })
        {
            int at = native.IndexOf(alias, StringComparison.Ordinal);
            Assert.True(at > 0, $"{alias} is not provisioned.");
            string declaration = native[at..Math.Min(native.Length, at + 220)];
            Assert.DoesNotContain("dts.Integer", declaration, StringComparison.Ordinal);
            Assert.Contains("angle", declaration, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void TheSectionsBaseAngle_IsADialToo()
    {
        NativeThemeProperty baseAngle = NativeThemeProperties.All
            .Single(p => p.Alias == SiteBuilderAliases.SectionBaseGradientAngle);
        Assert.Equal(NativeThemeValueKind.Angle, baseAngle.Kind);
        Assert.DoesNotContain(NativeThemeProperties.All, p => p.Kind == NativeThemeValueKind.Integer
            && p.Alias.Contains("GradientAngle", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void AnUpgradedSite_MovesEveryAngleField_OntoTheDial()
    {
        // A fresh install provisions the dial; an existing site has these fields on UMBFY - Integer already, and
        // EnsureMissingPropertiesAsync never moves an existing property, so only an explicit repoint reaches them.
        string themes = File.ReadAllText(Path.Combine(
            PackageDirectory(), "Components", "Schema", "StarterKitComponentSchemaInstaller.Themes.cs"));
        int at = themes.IndexOf("EnsureGradientAngleDataTypeAsync", StringComparison.Ordinal);
        Assert.True(at > 0, "The upgrade does not move existing angle fields onto the dial.");
        string block = themes[at..Math.Min(themes.Length, at + 1200)];
        foreach (string alias in new[] { "ButtonStyleGradientAngle", "SectionStyleGradientAngle", "SectionBaseGradientAngle" })
        {
            Assert.Contains(alias, block, StringComparison.Ordinal);
        }

        Assert.Contains("StarterKitDataTypeCatalog.IntegerKey", block, StringComparison.Ordinal);
    }

    [Fact]
    public void TheAngleDial_StoresTheSameWholeNumber_SoNoSavedAngleChangesMeaning()
    {
        string native = File.ReadAllText(Path.Combine(
            PackageDirectory(), "Components", "Schema", "StarterKitComponentSchemaInstaller.NativeTheme.cs"));
        int at = native.IndexOf("GradientAngleDataTypeKey", StringComparison.Ordinal);
        Assert.True(at > 0);
        string declaration = native[at..Math.Min(native.Length, at + 600)];

        Assert.Contains("Aliases.Integer", declaration, StringComparison.Ordinal);
        Assert.Contains("ValueStorageType.Integer", declaration, StringComparison.Ordinal);
        Assert.Contains("[\"default\"] = 135", declaration, StringComparison.Ordinal);
    }
}
