using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.95: the bottom dock, configured in Header Design and fed by the header's own menu.</summary>
public sealed class Sk095BottomDockTests
{
    private static readonly NavigationResolver Resolver = new(new UmbfyLinkResolver());

    private static ResolvedNavigation Navigation(params NavigationItem[] items) =>
        Resolver.Resolve(items, "/about/", "horizontal", maxDepth: 3);

    private static NavigationItem Item(string label, string url, int order, bool dock = false, string? dockLabel = null, string? icon = null, NavigationItem[]? children = null) =>
        new(label, new UmbfyLinkInput(null, Url: url), children, icon, SortOrder: order, Dock: dock, DockLabel: dockLabel);

    private static ResolvedNavigation SiteMenu() => Navigation(
        Item("Home", "/", 0),
        Item("About us", "/about/", 1),
        Item("Our Products", "/products/", 2),
        Item("Journal", "/journal/", 3),
        Item("Contact", "/contact/", 4),
        Item("Careers", "/careers/", 5));

    private static HeaderRenderModel Header(HeaderDesign? design, bool showNavigation = true, UmbfyButtonGroup? cta = null) => new(
        BrandIdentity.CreateDemo(),
        SiteMenu(),
        cta,
        HeaderConfiguration.CreateDefault(),
        "standard",
        StarterKitConstants.DefaultThemeId,
        "umbfy-component umbfy-component--header",
        ShowNavigation: showNavigation,
        Design: design);

    private static string Dock(HeaderDesign? design, ResolvedNavigation? nav = null, bool hasMenu = true, string? phone = null, UmbfyButtonGroup? cta = null, bool showNavigation = true) =>
        BottomDock.Render(Header(design, showNavigation, cta), nav ?? SiteMenu(), hasMenu, phone);

    private static string[] Labels(string html) =>
        Regex.Matches(html, "<span class=\"umbfy-dock__label[^\"]*\">([^<]*)</span>").Select(m => m.Groups[1].Value).ToArray();

    [Fact]
    public void Off_Unset_OrALandingPage_RendersNothing()
    {
        Assert.Equal(string.Empty, Dock(null));
        Assert.Equal(string.Empty, Dock(new HeaderDesign()));
        Assert.Equal(string.Empty, Dock(new HeaderDesign { Dock = "off" }));
        Assert.Equal(string.Empty, Dock(new HeaderDesign { Dock = "phone" }, showNavigation: false));
        Assert.Equal(string.Empty, Dock(new HeaderDesign { Dock = "phone", DockMenu = "header" }, Navigation(), hasMenu: true));
    }

    [Fact]
    public void WithoutTickedEntries_TheFirstTopLevelLinksShow_ThenMenu()
    {
        string html = Dock(new HeaderDesign { Dock = "phone" });

        Assert.StartsWith("<nav class=\"umbfy-dock umbfy-dock--phone umbfy-dock--bar umbfy-dock--bg-solid umbfy-dock--labels-below\" aria-label=\"Quick links\" data-umbfy-dock", html, StringComparison.Ordinal);
        Assert.Equal(["Home", "About us", "Our Products", "Journal", "Menu"], Labels(html));
        // Icons come from the label (or the home page link) when an entry has none.
        Assert.Contains("data-icon=\"home\"", html, StringComparison.Ordinal);
        Assert.Contains("data-icon=\"info\"", html, StringComparison.Ordinal);
        Assert.Contains("data-icon=\"shopping-bag\"", html, StringComparison.Ordinal);
        Assert.Contains("data-icon=\"newspaper\"", html, StringComparison.Ordinal);
        // The Menu entry opens the header's own phone menu.
        Assert.Contains("<button type=\"button\" class=\"umbfy-dock__link\" aria-expanded=\"false\" aria-controls=\"umbfy-mobile-nav\" data-umbfy-nav-toggle>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TickedEntries_AtAnyDepth_Win_WithShortLabelsAndOwnIcons()
    {
        ResolvedNavigation nav = Navigation(
            Item("Home", "/", 0),
            Item("Services", "/services/", 1, children: [Item("Book a table", "/book/", 0, dock: true, icon: "calendar")]),
            Item("Our Products", "/products/", 2, dock: true, dockLabel: "Shop"),
            Item("Contact", "/contact/", 3));

        string html = Dock(new HeaderDesign { Dock = "tablet" }, nav);

        Assert.Equal(["Book a table", "Shop", "Menu"], Labels(html));
        Assert.Contains("data-icon=\"calendar\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"/contact/\"", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("3", 3)]
    [InlineData("4", 4)]
    [InlineData("5", 5)]
    [InlineData(null, 4)]
    public void MostEntries_LimitsTheMenuLinks(string? items, int expected)
    {
        string html = Dock(new HeaderDesign { Dock = "phone", DockItems = items, DockMenu = "header" });
        Assert.Equal(expected, Labels(html).Length);
    }

    [Fact]
    public void CurrentPage_IsMarked_WithAriaCurrent()
    {
        string html = Dock(new HeaderDesign { Dock = "phone" });
        Assert.Contains("<a class=\"umbfy-dock__link umbfy-dock__link--active\" href=\"/about/\" aria-current=\"page\">", html, StringComparison.Ordinal);
        Assert.Single(Regex.Matches(html, "aria-current"));
    }

    [Fact]
    public void CallAction_SitsInTheMiddle_WithATelephoneLink()
    {
        string html = Dock(new HeaderDesign { Dock = "phone", DockAction = "phone", DockMenu = "header" }, phone: "+44 (0)20 7946 0958");

        Assert.Equal(["Home", "About us", "Call", "Our Products", "Journal"], Labels(html));
        Assert.Contains("<li class=\"umbfy-dock__item umbfy-dock__item--action\"><a class=\"umbfy-dock__link\" href=\"tel:+4402079460958\" aria-label=\"Call +44 (0)20 7946 0958\">", html, StringComparison.Ordinal);
        // No phone number: no Call entry.
        Assert.DoesNotContain("tel:", Dock(new HeaderDesign { Dock = "phone", DockAction = "phone" }, phone: " "), StringComparison.Ordinal);
    }

    [Fact]
    public void ButtonAction_UsesTheHeadersFirstButton_AndDropsTheSameLinkFromTheEntries()
    {
        UmbfyButton button = new(
            new UmbfyLink(UmbfyLinkKind.Internal, "Contact", "/contact/"), "primary", null, "medium", "rounded", null, "end",
            ComponentTrackingMetadata.Disabled, string.Empty);
        ResolvedNavigation nav = Navigation(Item("Home", "/", 0), Item("Contact", "/contact/", 1), Item("Journal", "/journal/", 2));

        string html = Dock(new HeaderDesign { Dock = "phone", DockAction = "button" }, nav, cta: new UmbfyButtonGroup([button]));

        Assert.Equal(["Home", "Contact", "Journal", "Menu"], Labels(html));
        Assert.Single(Regex.Matches(html, "href=\"/contact/\""));
        Assert.Contains("umbfy-dock__item--action\"><a class=\"umbfy-dock__link\" href=\"/contact/\"><span class=\"umbfy-dock__icon\" data-icon=\"mail\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Labels_IconsOnly_KeepTheLabelForScreenReaders_TextOnly_HasNoIcons()
    {
        string icons = Dock(new HeaderDesign { Dock = "phone", DockLabels = "icons" });
        Assert.Contains("<span class=\"umbfy-dock__label umbfy-visually-hidden\">Home</span>", icons, StringComparison.Ordinal);

        string text = Dock(new HeaderDesign { Dock = "phone", DockLabels = "text" });
        Assert.DoesNotContain("data-icon", text, StringComparison.Ordinal);
        Assert.Contains("umbfy-dock--labels-text", text, StringComparison.Ordinal);
    }

    [Fact]
    public void MenuButton_FollowsTheChoice_AndNeedsTheHeadersMenu()
    {
        Assert.Contains("umbfy-dock__item--menu", Dock(new HeaderDesign { Dock = "phone", DockMenu = "both" }), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-dock__item--menu", Dock(new HeaderDesign { Dock = "phone", DockMenu = "header" }), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-dock__item--menu", Dock(new HeaderDesign { Dock = "phone" }, hasMenu: false), StringComparison.Ordinal);
    }

    [Fact]
    public void Shape_Colours_AndHideOnScroll_BecomeDockClasses()
    {
        string html = Dock(new HeaderDesign { Dock = "always", DockStyle = "floating", DockBackground = "brand", DockHideOnScroll = true });
        Assert.Contains("class=\"umbfy-dock umbfy-dock--always umbfy-dock--floating umbfy-dock--bg-brand umbfy-dock--labels-below umbfy-dock--hide-on-scroll\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderGetsDockClasses_SoItsMenuButtonCanStepAside()
    {
        Assert.Equal(
            ["umbfy-header--dock-phone", "umbfy-header--dock-menu-dock"],
            new HeaderDesign { Dock = "phone" }.CssClasses());
        Assert.Contains("umbfy-header--dock-menu-both", new HeaderDesign { Dock = "tablet", DockMenu = "both" }.CssClasses());
        Assert.Empty(new HeaderDesign { Dock = "off", DockMenu = "both" }.CssClasses());

        string header = new FoundationMarkupRenderer().RenderHeader(Header(new HeaderDesign { Dock = "phone" }));
        Assert.Contains("umbfy-header--dock-phone umbfy-header--dock-menu-dock", header, StringComparison.Ordinal);
    }

    [Fact]
    public void StoredValues_AreValidated()
    {
        HeaderDesign d = HeaderDesign.Parse("""{"dock":"phone","dockStyle":"blob","dockItems":"9","dockLabels":"icons","dockHideOnScroll":true}""");
        Assert.Equal("phone", d.Dock);
        Assert.Null(d.DockStyle);
        Assert.Null(d.DockItems);
        Assert.Equal("icons", d.DockLabels);
        Assert.True(d.DockHideOnScroll);
        Assert.True(d.HasDock);
        Assert.False(HeaderDesign.Parse("""{"dock":"off"}""").HasDock);
    }

    [Fact]
    public void Stylesheet_StylesEveryDockChoice_AndReservesRoom()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach (string value in new[] { "phone", "tablet", "always", "floating", "bg-glass", "bg-brand", "bg-dark", "labels-icons", "labels-text", "hidden" })
        {
            Assert.Contains(".umbfy-dock--" + value, css, StringComparison.Ordinal);
        }

        foreach (string dock in new[] { "phone", "tablet", "always" })
        {
            Assert.Contains(".umbfy-header--dock-" + dock + ".umbfy-header--dock-menu-dock .umbfy-header__menu-toggle { display: none; }", css, StringComparison.Ordinal);
        }

        Assert.Contains(":root:has(.umbfy-dock) body.umbfy-site { padding-bottom: var(--umbfy-dock-offset, 0px); }", css, StringComparison.Ordinal);
        Assert.Contains(":root:has(.umbfy-dock) .umbfy-consent {", css, StringComparison.Ordinal);
        Assert.Contains("html:not(.umbfy-js) .umbfy-dock__item--menu { display: none; }", css, StringComparison.Ordinal);
        // #270: without min-width:0 the button keeps its min-content width and five entries' labels overlap
        // on a phone. The label's own ellipsis only works once the button may shrink.
        Assert.Contains("min-width: 0; max-width: 100%;", css, StringComparison.Ordinal);
        Assert.Contains(".umbfy-dock__label { max-width: 100%; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }", css, StringComparison.Ordinal);
        Assert.Matches(@"@media print \{\s*[^}]*\.umbfy-dock", css);
    }

    [Fact]
    public void Script_TreatsEveryToggleAsTheMenuButton_AndHidesTheDockOnScroll()
    {
        string js = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-mobile-nav.js"));
        Assert.Contains("document.querySelectorAll(\"[data-umbfy-nav-toggle]\")", js, StringComparison.Ordinal);
        Assert.Contains("navToggles.forEach((button) => button.addEventListener(\"click\"", js, StringComparison.Ordinal);
        Assert.Contains("[data-umbfy-dock].umbfy-dock--hide-on-scroll", js, StringComparison.Ordinal);
        Assert.Contains("umbfy-dock--hidden", js, StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_MenuEntriesChooseTheDock_AndAMenuItemsIconIsBack()
    {
        string root = Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Components/Schema");
        string navigation = File.ReadAllText(Path.Combine(root, "StarterKitComponentSchemaInstaller.Navigation.cs"));
        Assert.Equal(2, Regex.Matches(navigation, "MenuItemShowInDock, \"Show in Bottom Dock\"").Count);
        Assert.Equal(2, Regex.Matches(navigation, "MenuItemDockLabel, \"Short Label\"").Count);
        Assert.Contains("Prop(SiteBuilderAliases.MenuItemIcon, \"Icon\", iconPicker, \"dock\", \"Bottom Dock\"", navigation, StringComparison.Ordinal);

        string retirement = File.ReadAllText(Path.Combine(root, "StarterKitSchemaRetirement.cs"));
        Assert.DoesNotContain("new(SiteBuilderAliases.MenuItemElementKey, SiteBuilderAliases.MenuItemIcon)", retirement, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Contact us", "/x/", "mail")]
    [InlineData("Book now", "/x/", "calendar")]
    [InlineData("Pricing", "/x/", "dollar")]
    [InlineData("Find us", "/x/", "map-pin")]
    [InlineData("Anything", "/", "home")]
    [InlineData("Anything", "/x/", "link")]
    public void GuessIcon_ReadsTheLabel(string label, string href, string icon) =>
        Assert.Equal(icon, BottomDock.GuessIcon(label, href));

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
