using System.Reflection;
using System.Text.Json;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>Core close-out (0.27.0): footer logo colours (SITE-3) and the Navigation catalogue entry (UI-3).</summary>
public sealed class CoreCloseoutTests
{
    private static readonly string Package = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit");

    [Fact]
    public void FooterCss_KeepsTheLogoColoursTheEditorChose()
    {
        string css = File.ReadAllText(Path.Combine(Package, "Client/public/umbfy-site.css"));
        // The light "Logo for Dark Backgrounds" is shown as it is unless a light theme footer asks to darken it (0.71).
        Assert.Contains(".umbfy-component--footer .umbfy-brand__logo--alt { filter: var(--umbfy-footer-alt-logo-filter, none); }", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--footer.umbfy-footer--logo-original .umbfy-brand__logo { filter: none; }", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-component--footer.umbfy-footer--logo-white .umbfy-brand__logo { filter: brightness(0) invert(1); }", css, StringComparison.Ordinal);
    }

    [Fact]
    public void LogoForDarkBackgrounds_IsACompanySetting_AndEveryKitShipsOne()
    {
        Assert.Contains(SiteBuilderAliases.LogoInverse, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.Contains(SiteBuilderAliases.Favicon, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.True(File.Exists(Path.Combine(Package, "StarterSites/Media/logo-inverse.svg")));

        string[] kits = Directory.GetFiles(Path.Combine(Package, "StarterSites/Kits"), "*.json")
            .Where(f => !Path.GetFileName(f).StartsWith('_')).ToArray();
        Assert.NotEmpty(kits);
        foreach (string kit in kits)
        {
            string json = File.ReadAllText(kit);
            Assert.Contains("\"logoInverse\": \"$media:logo-inverse\"", json, StringComparison.Ordinal);
            Assert.Contains("\"template\": \"logo-inverse.svg\"", json, StringComparison.Ordinal);
            using JsonDocument _ = JsonDocument.Parse(json);
        }
    }

    [Fact]
    public void Navigation_PointsAtTheMenuType_AndDescribesTheShippedMegaMenu()
    {
        NavigationComponent nav = NavigationComponent.Instance;
        Assert.Equal(SiteBuilderAliases.MenuDocumentType, nav.ContentElementAlias);
        Assert.Equal(SiteBuilderAliases.MenuDocumentType, nav.SettingsElementAlias);

        ComponentVariant mega = Assert.Single(nav.SupportedVariants, v => v.Id == "mega");
        Assert.Equal("Mega menu", mega.Name);
        Assert.DoesNotContain("future", mega.Description, StringComparison.OrdinalIgnoreCase);
        Assert.All(nav.SupportedVariants, v => Assert.DoesNotContain("future", v.Description, StringComparison.OrdinalIgnoreCase));
    }

    private static string Root()
    {
        string dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir!;
    }
}
