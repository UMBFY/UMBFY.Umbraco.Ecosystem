using System.Reflection;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// ADR-0020: the native tabs are the editing surface, so the derived <c>design</c> snapshot is bound to a
/// read-only editor and is not a second editable copy of a theme's design.
/// </summary>
public sealed class DesignSnapshotEditorTests
{
    [Fact]
    public void TheSnapshotEditor_IsInTheCatalog_AndIsNotTheThemeDesigner()
    {
        PropertyEditorDescriptor snapshot = Assert.Single(
            PropertyEditorCatalog.All,
            d => d.Alias == PropertyEditorCatalog.DesignSnapshot);

        Assert.NotEqual(PropertyEditorCatalog.ThemeDesigner, PropertyEditorCatalog.DesignSnapshot);
        Assert.Equal(PropertyEditorCatalog.GroupTheme, snapshot.Group);
        Assert.Contains("Read-only", snapshot.Description, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSnapshotDataTypeKey_IsItsOwn()
    {
        Assert.NotEqual(SiteBuilderAliases.ThemeDesignerDataTypeKey, SiteBuilderAliases.ThemeDesignSnapshotDataTypeKey);

        Guid[] keys = typeof(SiteBuilderAliases)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Guid))
            .Select(f => (Guid)f.GetValue(null)!)
            .ToArray();

        Assert.Contains(SiteBuilderAliases.ThemeDesignSnapshotDataTypeKey, keys);
        Assert.Equal(keys.Length, keys.Distinct().Count());
    }

    [Fact]
    public void TheInstaller_DeclaresTheSnapshotWithTheReadOnlyEditor_AndRepointsUpgradedSites()
    {
        // The installer needs Umbraco's services, so this guards the wiring at the source: the `design`
        // declaration must use the snapshot editor, and an upgraded site must be re-pointed off the designer.
        string source = File.ReadAllText(
            Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit",
                "Components", "Schema", "StarterKitComponentSchemaInstaller.Themes.cs"));

        Assert.Contains("Prop(SiteBuilderAliases.ThemeDesign, SnapshotName, snapshotEditor", source, StringComparison.Ordinal);
        Assert.Contains("SiteBuilderAliases.ThemeDesignSnapshotDataTypeKey", source, StringComparison.Ordinal);
        Assert.Contains("RepointPropertyAsync(", source, StringComparison.Ordinal);
        Assert.DoesNotContain("Prop(SiteBuilderAliases.ThemeDesign, SnapshotName, designer", source, StringComparison.Ordinal);
    }

    /// <summary>
    /// Owner decision, 2026-12-15: the native tabs are the final V1 editing surface. The Theme Designer data
    /// type stays provisioned as ADR-0020's rollback path, but no property of the theme may be declared on it —
    /// a second editable copy of the design is exactly what ADR-0020 removed, and re-binding it would put a
    /// competing writer back on the derived snapshot.
    /// </summary>
    [Fact]
    public void NoThemeProperty_IsDeclaredOnTheRetiredDesigner()
    {
        string source = File.ReadAllText(
            Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit",
                "Components", "Schema", "StarterKitComponentSchemaInstaller.Themes.cs"));

        // The only mentions of the designer data type are the one that provisions it and the one that re-points
        // an upgraded site off it; none declares a property with it.
        Assert.DoesNotContain(", designer,", source, StringComparison.Ordinal);
        Assert.DoesNotContain(", designer)", source, StringComparison.Ordinal);
        Assert.DoesNotContain("designer with {", source, StringComparison.Ordinal);

        Assert.DoesNotContain(
            NativeThemeProperties.All,
            property => property.Alias == SiteBuilderAliases.ThemeDesign);
    }

    [Fact]
    public void BasedOn_UsesThePresetPicker_SoAPresetFillsInTheNativeProperties()
    {
        NativeThemeProperty basedOn = Assert.Single(NativeThemeProperties.All, p => p.Alias == "basedOn");
        Assert.Equal(NativeThemeValueKind.Preset, basedOn.Kind);
        Assert.Equal(NativeThemeProperties.GeneralTab, basedOn.Tab);

        // Only "Based on" is a preset: every other value is edited on its own tab.
        Assert.Single(NativeThemeProperties.All, p => p.Kind == NativeThemeValueKind.Preset);

        Assert.Contains(PropertyEditorCatalog.All, d => d.Alias == PropertyEditorCatalog.ThemePresetPicker);
    }

    [Fact]
    public void ThePresetEndpoint_ProjectsEachPreset_ThroughTheSameMappingAsTheSavePath()
    {
        string source = File.ReadAllText(
            Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit",
                "Api", "StarterKitThemeDesignerController.cs"));

        Assert.Contains("ThemeRecipeProjection.Flatten(recipe)", source, StringComparison.Ordinal);
    }

    [Fact]
    public void NoThemeProperty_VariesByCultureOrSegment_SoTheSnapshotHasOneValue()
    {
        // The projection and every reader of `design` work without a culture, so a culture-variant theme would
        // silently project the invariant values. Only the ADR-0023 step asks for variance, and only for the website's
        // pages (MultilingualTests pins which); this holds that for every other file.
        string[] sources = Directory.GetFiles(
            Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit"),
            "*.cs",
            SearchOption.AllDirectories);

        foreach (string file in sources.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                                                   && Path.GetFileName(f) != MultilingualTests.CultureVariationSource))
        {
            string text = File.ReadAllText(file);
            Assert.DoesNotContain("ContentVariation.Culture", text, StringComparison.Ordinal);
            Assert.DoesNotContain("ContentVariation.Segment", text, StringComparison.Ordinal);
            Assert.DoesNotContain("ContentVariation.CultureAndSegment", text, StringComparison.Ordinal);
        }
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
