using System.Reflection;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.7: Global Configuration layout (folders, tabs) and the per-page layout.</summary>
public sealed class GlobalConfigurationTests
{
    [Fact]
    public void Folders_HaveStableKeysAndAliases_DistinctFromEveryOtherType()
    {
        Assert.Equal("umbfyNavigationFolder", SiteBuilderAliases.NavigationFolderDocumentType);
        Assert.Equal("umbfyDesignsFolder", SiteBuilderAliases.DesignsFolderDocumentType);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-000000000041"), SiteBuilderAliases.NavigationFolderDocumentTypeKey);
        Assert.Equal(Guid.Parse("a1000001-0008-4000-8000-000000000042"), SiteBuilderAliases.DesignsFolderDocumentTypeKey);

        Guid[] keys = typeof(SiteBuilderAliases)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.FieldType == typeof(Guid))
            .Select(f => (Guid)f.GetValue(null)!)
            .ToArray();
        Assert.Equal(keys.Length, keys.Distinct().Count());

        // The settings tree keeps its stable aliases and content keys: only display names change.
        Assert.Equal("umbfyWebsiteSettings", SiteBuilderAliases.SettingsRootDocumentType);
        Assert.Equal("Global Configuration", WebsiteSettingsProvisioner.RootName);
        Assert.Equal("Website Settings", WebsiteSettingsProvisioner.LegacyRootName);
    }

    [Fact]
    public void SettingsTabs_StartWithCompany_AndOnlyHoldSiteConfigurationProperties()
    {
        var tabs = StarterKitComponentSchemaInstaller.SiteConfigurationTabs;
        Assert.Equal(
            ["company", "site", "design", "header", "footer", "domains", "marketing", "privacy"],
            tabs.Select(t => t.Alias).ToArray());
        Assert.Equal("Company", tabs[0].Name);

        string[] placed = tabs.SelectMany(t => t.Properties).ToArray();
        Assert.Equal(placed.Length, placed.Distinct(StringComparer.Ordinal).Count());
        Assert.All(placed, alias => Assert.Contains(alias, SiteBuilderAliases.SiteConfigurationProperties));

        // Company details and social profiles live together; both theme fields live on Design.
        Assert.Contains(SiteBuilderAliases.SocialLinks, tabs.Single(t => t.Alias == "company").Properties);
        Assert.Contains(SiteBuilderAliases.Phone, tabs.Single(t => t.Alias == "company").Properties);
        Assert.Equal([SiteBuilderAliases.SiteTheme, SiteBuilderAliases.Theme], tabs.Single(t => t.Alias == "design").Properties);
    }

    [Theory]
    [InlineData(null, "default")]
    [InlineData("", "default")]
    [InlineData("nonsense", "default")]
    [InlineData("Narrow (reading width)", "narrow")]
    [InlineData("wide", "wide")]
    [InlineData("Full width", "full")]
    [InlineData("Landing page (full width, no breadcrumbs)", "landing")]
    [InlineData("  LANDING  ", "landing")]
    public void PageLayout_ParsesLabelsAndValues_UnknownIsDefault(string? stored, string expected) =>
        Assert.Equal(expected, PageLayout.Parse(stored).Value);

    [Fact]
    public void PageLayout_DefaultAddsNoClass_SoExistingPagesRenderUnchanged()
    {
        Assert.Null(PageLayout.Default.CssClass);
        Assert.Equal("umbfy-layout--full", PageLayout.Full.CssClass);
        Assert.True(PageLayout.Landing.HidesBreadcrumbs);
        Assert.All(PageLayout.All.Where(l => l != PageLayout.Landing), l => Assert.False(l.HidesBreadcrumbs));
        Assert.Equal(PageLayout.All.Count, PageLayout.Labels.Distinct().Count());
    }

    [Fact]
    public void PageLayout_EveryClassHasCss_AndOnlyChangesTheSectionWidthToken()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach (PageLayout layout in PageLayout.All.Where(l => l.CssClass is not null))
        {
            Assert.Contains(".umbfy-main." + layout.CssClass, css, StringComparison.Ordinal);
        }

        string block = css[css.IndexOf("page layout (SK-08.4.7)", StringComparison.Ordinal)..];
        foreach (string rule in block.Split('}', StringSplitOptions.RemoveEmptyEntries).Where(r => r.Contains('{', StringComparison.Ordinal)))
        {
            string body = rule[(rule.IndexOf('{', StringComparison.Ordinal) + 1)..].Trim();
            Assert.StartsWith("--umbfy-section-width:", body, StringComparison.Ordinal);
        }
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
