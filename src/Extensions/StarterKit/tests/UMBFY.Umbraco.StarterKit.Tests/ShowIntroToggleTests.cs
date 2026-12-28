using System.Reflection;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #435: the intro switch reads an empty value as "show", because every block saved before the switch
/// existed shows its intro. Umbraco's own toggle draws an empty value off, so on a real host the editor said
/// "off" while the page showed the intro and the first click appeared to do nothing. The switch therefore uses
/// the package's Default-On Toggle UI, on the same Boolean schema and integer storage.
/// </summary>
public sealed class ShowIntroToggleTests
{
    private static readonly string Source = File.ReadAllText(Path.Combine(
        RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit", "Components", "Schema",
        "StarterKitComponentSchemaInstaller.ElementCompositions.cs"));

    [Fact]
    public void TheShowIntroDataTypeKey_IsItsOwn()
    {
        Guid[] keys = typeof(SiteBuilderAliases)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Guid))
            .Select(f => (Guid)f.GetValue(null)!)
            .ToArray();

        Assert.Contains(SiteBuilderAliases.ShowIntroToggleDataTypeKey, keys);
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.NotEqual(SiteBuilderAliases.ToggleOnDataTypeKey, SiteBuilderAliases.ShowIntroToggleDataTypeKey);
    }

    [Fact]
    public void TheInstaller_GivesTheIntroSwitchTheDefaultOnEditor()
    {
        Assert.Contains("SiteBuilderAliases.ShowIntroToggleDataTypeKey", Source, StringComparison.Ordinal);
        Assert.Contains("PropertyEditorCatalog.DefaultOnToggle", Source, StringComparison.Ordinal);
        Assert.Contains("Constants.PropertyEditors.Aliases.Boolean", Source, StringComparison.Ordinal);
        Assert.Contains("ValueStorageType.Integer", Source, StringComparison.Ordinal);
    }

    [Fact]
    public void TheUpgrade_MovesOnlyPropertiesStillOnThePackagesTrueFalse()
    {
        // Same storage, so saved choices are kept; a site that pointed the property at its own data type keeps it.
        Assert.Contains(
            "RepointPropertyAsync(\n                ComponentSchemaAliases.BlockIntroCompositionKey,\n" +
            "                ComponentSchemaAliases.ShowIntroAlias,\n                showIntroToggle,\n" +
            "                [dts.TrueFalse.Key],",
            Source.Replace("\r\n", "\n", StringComparison.Ordinal),
            StringComparison.Ordinal);
    }

    [Fact]
    public void TheOutroSwitch_StaysOnThePlainTrueFalse_BecauseEmptyMeansHidden()
    {
        // The outro is new: nothing shows it unless an editor turned it on, so an empty value must read as off.
        int outro = Source.IndexOf("ComponentSchemaAliases.ShowOutroAlias,", StringComparison.Ordinal);
        Assert.True(outro > 0);
        string declaration = Source[outro..(outro + 300)];
        Assert.Contains("dts.TrueFalse", declaration, StringComparison.Ordinal);
        Assert.DoesNotContain("showIntroToggle", declaration, StringComparison.Ordinal);
    }

    [Fact]
    public void TheEditorAlias_MatchesTheClientManifest()
    {
        string manifests = File.ReadAllText(Path.Combine(
            RepositoryRoot(), "src", "Extensions", "StarterKit", "UMBFY.Umbraco.StarterKit", "Client", "src",
            "constants.ts"));

        Assert.Contains("\"" + PropertyEditorCatalog.DefaultOnToggle + "\"", manifests, StringComparison.Ordinal);
    }

    private static string RepositoryRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
