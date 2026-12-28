using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Xunit;
using static UMBFY.Umbraco.StarterKit.SiteBuilder.Settings.HeaderFooterConsolidation;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.10: headers and footers move from the settings into Header and Footer nodes, rendering unchanged.</summary>
public sealed class HeaderFooterConsolidationTests
{
    private static Values V(params (string Alias, object? Value)[] values) =>
        new(values.ToDictionary(v => v.Alias, v => v.Value));

    private const string EmptyBlocks = """{"layout":{},"contentData":[],"settingsData":[],"expose":[]}""";

    [Fact]
    public void GlobalDefaults_AlwaysGetTheirOwnNode_WithTheirValuesAndSwitches()
    {
        IReadOnlyDictionary<string, object?> plan = Plan(HeaderFooterConsolidation.Header, V((SiteBuilderAliases.HeaderVariant, "[\"classic\"]")), null, pickerResolves: false)!;
        Assert.Equal("[\"classic\"]", plan[SiteBuilderAliases.HeaderVariant]);
        Assert.Equal(1, plan[SiteBuilderAliases.StickyHeader]);      // empty = on (the switch's default)
        Assert.Equal(0, plan[SiteBuilderAliases.TransparentHeader]);
    }

    [Fact]
    public void AWebsiteWithItsOwnValues_GetsANode_FilledFromGlobalDefaultsWhereItHasNone()
    {
        Values global = V((SiteBuilderAliases.HeaderVariant, "[\"floating\"]"), (SiteBuilderAliases.HeaderButtons, "{\"contentData\":[{}]}"));
        Values site = V((SiteBuilderAliases.HeaderButtons, "{\"contentData\":[{\"key\":\"x\"}]}"), (SiteBuilderAliases.StickyHeader, 1));
        IReadOnlyDictionary<string, object?> plan = Plan(HeaderFooterConsolidation.Header, site, global, pickerResolves: false)!;
        Assert.Equal("[\"floating\"]", plan[SiteBuilderAliases.HeaderVariant]);                 // inherited
        Assert.Equal(site[SiteBuilderAliases.HeaderButtons], plan[SiteBuilderAliases.HeaderButtons]); // its own wins
    }

    [Fact]
    public void AWebsiteThatOnlyInherits_GetsNoNode_ItKeepsFollowingGlobalDefaults()
    {
        Values global = V((SiteBuilderAliases.FooterVariant, "[\"agency\"]"), (SiteBuilderAliases.ShowContact, 1));
        Values site = V((SiteBuilderAliases.FooterColumns, EmptyBlocks), (SiteBuilderAliases.ShowContact, 1), (SiteBuilderAliases.Copyright, "  "));
        Assert.Null(Plan(HeaderFooterConsolidation.Footer, site, global, pickerResolves: false));
    }

    [Fact]
    public void AWebsiteWhoseSwitchDiffers_GetsItsOwnNode()
    {
        Values global = V((SiteBuilderAliases.StickyHeader, 1));
        Values site = V((SiteBuilderAliases.StickyHeader, 0));
        Assert.Equal(0, Plan(HeaderFooterConsolidation.Header, site, global, pickerResolves: false)![SiteBuilderAliases.StickyHeader]);
    }

    [Fact]
    public void AWebsiteWithItsOwnMenuDesign_GetsItsOwnHeader_ButTheDesignIsNotCopiedOntoIt()
    {
        Values site = V((SiteBuilderAliases.MenuDesign, "{\"preset\":\"floating\"}"));
        IReadOnlyDictionary<string, object?> plan = Plan(HeaderFooterConsolidation.Header, site, V(), pickerResolves: false)!;
        Assert.False(plan.ContainsKey(SiteBuilderAliases.MenuDesign));
    }

    [Fact]
    public void AWebsiteThatAlreadyPicksAHeader_GetsNothing_ItsFieldsWereNeverShown()
    {
        Values site = V((SiteBuilderAliases.HeaderVariant, "[\"minimal\"]"));
        Assert.Null(Plan(HeaderFooterConsolidation.Header, site, V(), pickerResolves: true));
    }

    [Fact]
    public void ThePickerThatApplies_IsTheWebsitesElseGlobalDefaults()
    {
        Values global = V((SiteBuilderAliases.WebsiteFooter, "umb://document/1"));
        Assert.Equal("umb://document/1", EffectivePicker(HeaderFooterConsolidation.Footer, V(), global));
        Assert.Equal("umb://document/2", EffectivePicker(HeaderFooterConsolidation.Footer, V((SiteBuilderAliases.WebsiteFooter, "umb://document/2")), global));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("[]", false)]
    [InlineData("{}", false)]
    [InlineData(EmptyBlocks, false)]
    [InlineData("[\"classic\"]", true)]
    [InlineData("{\"preset\":\"floating\"}", true)]
    [InlineData("© {year} Acme", true)]
    public void StoredValuesCount_AsTheSettingsChainCountsThem(string? stored, bool expected) =>
        Assert.Equal(expected, HasValue(stored));

    [Fact]
    public void Settings_KeepOnlyThePickers()
    {
        Assert.DoesNotContain(SiteBuilderAliases.WebsiteHeader, RemovedFromSettings);
        Assert.DoesNotContain(SiteBuilderAliases.WebsiteFooter, RemovedFromSettings);
        Assert.Contains(HeaderBuilderAliases.HeaderLayout, RemovedFromSettings);
        Assert.Contains(FooterBuilderAliases.FooterLayout, RemovedFromSettings);
        Assert.Contains(SiteBuilderAliases.MenuDesign, RemovedFromSettings);
        Assert.Contains(SiteBuilderAliases.SocialLinks, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.DoesNotContain(SiteBuilderAliases.SocialLinks, RemovedFromSettings); // company details stay
        Assert.Empty(HeaderFooterConsolidation.Header.Fields.Concat(HeaderFooterConsolidation.Header.Switches.Keys)
            .Except(SiteBuilderAliases.HeaderProperties));
        Assert.Empty(HeaderFooterConsolidation.Footer.Fields.Concat(HeaderFooterConsolidation.Footer.Switches.Keys)
            .Except(SiteBuilderAliases.FooterProperties));
    }

    // ------------------------------------------------------------------ kits

    private static readonly EmbeddedStarterSiteCatalog Catalog = new();

    public static TheoryData<string> KitIds() => new(Catalog.All.Select(k => k.Id));

    [Theory]
    [MemberData(nameof(KitIds))]
    public void EveryKit_GetsItsOwnWebsiteHeaderAndFooterNodes_AndHomeKeepsNoHeaderFields(string id)
    {
        StarterSiteBlueprint kit = KitHeaderFooter.Normalize(Catalog.Find(id)!);
        Assert.Equal("$settings:" + KitHeaderFooter.HeaderRef, (string?)kit.Home.Values[SiteBuilderAliases.WebsiteHeader]);
        Assert.Equal("$settings:" + KitHeaderFooter.FooterRef, (string?)kit.Home.Values[SiteBuilderAliases.WebsiteFooter]);
        Assert.Empty(kit.Home.Values.Select(p => p.Key).Intersect(RemovedFromSettings));
        Assert.Single(kit.SettingsNodes, n => n.Ref == KitHeaderFooter.HeaderRef && n.Type == BlueprintSettingsNode.HeaderType);
        Assert.Single(kit.SettingsNodes, n => n.Ref == KitHeaderFooter.FooterRef && n.Type == BlueprintSettingsNode.FooterType);
        Assert.True(BlueprintParser.Validate(kit, _ => true).IsValid);
    }

    [Fact]
    public void Kits_MoveHomeHeaderValues_IntoTheHeaderNode_AndLeaveTheCatalogUntouched()
    {
        StarterSiteBlueprint original = Catalog.Find("saas")!;
        StarterSiteBlueprint kit = KitHeaderFooter.Normalize(original);
        JsonObject header = kit.SettingsNodes.Single(n => n.Ref == KitHeaderFooter.HeaderRef).Values;
        Assert.Equal("$settings:main-menu", (string?)header[SiteBuilderAliases.Menu]);
        Assert.NotNull(header[HeaderBuilderAliases.HeaderLayout]);
        Assert.True(original.Home.Values.ContainsKey(HeaderBuilderAliases.HeaderLayout)); // the catalog's kit is not changed
    }

    [Fact]
    public void AnAutomaticMenuWithADesign_BecomesAMenuWithoutEntries()
    {
        StarterSiteBlueprint kit = Catalog.Find("blank")!;
        kit = kit with { Home = kit.Home with { Values = new JsonObject { [SiteBuilderAliases.MenuDesign] = new JsonObject { ["preset"] = "floating" } } } };
        StarterSiteBlueprint normalized = KitHeaderFooter.Normalize(kit);
        BlueprintSettingsNode menu = Assert.Single(normalized.SettingsNodes, n => n.Ref == KitHeaderFooter.MenuRef);
        Assert.Null(menu.Values[SiteBuilderAliases.MenuItems]);
        Assert.Equal("$settings:" + KitHeaderFooter.MenuRef,
            (string?)normalized.SettingsNodes.Single(n => n.Ref == KitHeaderFooter.HeaderRef).Values[SiteBuilderAliases.Menu]);
    }
}
