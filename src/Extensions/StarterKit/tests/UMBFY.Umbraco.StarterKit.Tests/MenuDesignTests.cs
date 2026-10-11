using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Menus;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.4: menu design presets and options, structured mega menus.</summary>
public sealed class MenuDesignTests
{
    private static readonly NavigationResolver Resolver = new(new UmbfyLinkResolver());
    private static readonly FoundationMarkupRenderer Markup = new();

    private static NavigationItem Link(string label, string url, int order = 0) => new(label, new UmbfyLinkInput(null, Url: url), SortOrder: order);

    private static NavigationItem Heading(string label, int order) => new(label, new UmbfyLinkInput(label), SortOrder: order, Heading: true);

    /// <summary>A product mega menu with categories and a featured panel, plus a simple dropdown.</summary>
    private static ResolvedNavigation Menu(MegaPanelInput? panel = null, bool headings = true) => Resolver.Resolve(
        [
            new NavigationItem("Shop", new UmbfyLinkInput(null, Url: "/shop/"), Mega: true, MegaPanel: panel, Children: headings
                ?
                [
                    Heading("Tents", 0), Link("Dome tents", "/shop/dome/", 1), Link("Tunnel tents", "/shop/tunnel/", 2),
                    Heading("Sleeping", 3), Link("Sleeping bags", "/shop/bags/", 4), Link("Mats", "/shop/mats/", 5),
                    Heading("Cooking", 6), Link("Stoves", "/shop/stoves/", 7),
                ]
                : [Link("Dome tents", "/shop/dome/"), Link("Stoves", "/shop/stoves/", 1)]),
            new NavigationItem("Services", new UmbfyLinkInput(null, Url: "/services/"), SortOrder: 1, Children: [Link("Design", "/services/design/"), Link("Build", "/services/build/", 1)]),
        ],
        "/",
        "horizontal",
        maxDepth: 2);

    private static string Render(ResolvedNavigation nav, MenuDesign? menu = null) => Markup.RenderHeader(new HeaderRenderModel(
        BrandIdentity.CreateDemo(), nav, null, HeaderConfiguration.CreateDefault(), "standard", StarterKitConstants.DefaultThemeId,
        "umbfy-component umbfy-component--header umbfy-component--variant-standard", Menu: menu));

    private static string Desktop(string html) => html[..html.IndexOf("id=\"umbfy-mobile-nav\"", StringComparison.Ordinal)];

    [Fact]
    public void WithoutDesignOrOptions_TheMarkupIsUnchanged()
    {
        ResolvedNavigation plain = Menu(headings: false);
        string html = Render(plain);
        Assert.Equal(html, Render(plain, new MenuDesign()));
        Assert.Contains("<nav id=\"umbfy-primary-nav\" class=\"umbfy-nav umbfy-nav--horizontal\" aria-label=\"Primary\">", html, StringComparison.Ordinal);
        Assert.Contains("<li class=\"umbfy-nav__item umbfy-nav__item--has-children umbfy-nav__item--mega\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-mega", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-menu--", html, StringComparison.Ordinal);
    }

    [Fact]
    public void MenuDesign_AddsClassesToTheDesktopMenuOnly()
    {
        string html = Render(Menu(), new MenuDesign { Preset = "minimal", Radius = "large", Animation = "fade" });
        Assert.Contains("class=\"umbfy-nav umbfy-nav--horizontal umbfy-menu--preset-minimal umbfy-menu--radius-large umbfy-menu--anim-fade\" aria-label=\"Primary\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-menu--", html[html.IndexOf("id=\"umbfy-mobile-nav\"", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public void StoredDesigns_AreValidated()
    {
        MenuDesign d = MenuDesign.Parse("""{"preset":"floating","radius":"999px","background":"url(x)","hover":"tint","css":"a{}"}""");
        Assert.Equal(new MenuDesign { Preset = "floating", Hover = "tint" }, d);
        Assert.Equal(d, MenuDesign.Parse(d.ToJson()));
        Assert.True(MenuDesign.Parse("not json").IsEmpty);
        Assert.True(MenuDesign.Parse(null).IsEmpty);
        foreach (string[] values in MenuDesign.Choices.Values)
        {
            Assert.All(values, v => Assert.Matches("^[a-z]+$", v));
        }
    }

    [Fact]
    public void CategoryHeadings_GroupLinks_IntoLabelledLists()
    {
        string desktop = Desktop(Render(Menu()));
        Assert.Equal(3, Regex.Matches(desktop, "<li class=\"umbfy-mega__group\">").Count);
        Assert.Contains("<span class=\"umbfy-mega__heading\" id=\"umbfy-primary-nav-sub-1-g1\">Tents</span><ul class=\"umbfy-mega__links\" aria-labelledby=\"umbfy-primary-nav-sub-1-g1\">", desktop, StringComparison.Ordinal);
        Assert.DoesNotContain("href=\"#\"", desktop, StringComparison.Ordinal); // headings are never links
        // Headings only exist inside dropdowns: a top-level "heading" entry needs a link like any entry.
        ResolvedNavigation top = Resolver.Resolve([Heading("Lonely", 0)], "/", "horizontal", 2);
        Assert.Empty(top.Items);
    }

    [Fact]
    public void MegaOptions_SetColumnsWidthAndFeaturedPanel_WithALazyImage()
    {
        MegaPanelInput panel = new(
            Columns: 3,
            FullWidth: true,
            FeaturedTitle: "Summer sale",
            FeaturedText: "Up to 30% off <tents>",
            FeaturedImage: new UmbfyMenuImage("/media/abc/tent.jpg", "A tent", 1200, 800),
            FeaturedLink: new UmbfyLinkInput("Shop the sale", Url: "/sale/"));
        string desktop = Desktop(Render(Menu(panel)));

        Assert.Contains("umbfy-nav__item--mega umbfy-mega--cols-3 umbfy-mega--full umbfy-mega--featured\"", desktop, StringComparison.Ordinal);
        Assert.Contains("<li class=\"umbfy-mega__featured\">", desktop, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-src=\"/media/abc/tent.jpg\"", desktop, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-srcset=\"/media/abc/tent.jpg?width=480 480w", desktop, StringComparison.Ordinal);
        Assert.DoesNotContain("<img class=\"umbfy-mega__image\" alt=\"A tent\" width=\"1200\" height=\"800\" decoding=\"async\" src=", desktop, StringComparison.Ordinal);
        Assert.Contains("<noscript><img class=\"umbfy-mega__image\" src=\"/media/abc/tent.jpg\"", desktop, StringComparison.Ordinal);
        Assert.Contains("Up to 30% off &lt;tents&gt;", desktop, StringComparison.Ordinal);
        Assert.Contains("<a class=\"umbfy-btn umbfy-btn--primary umbfy-btn--small umbfy-mega__cta\" href=\"/sale/\">Shop the sale</a>", desktop, StringComparison.Ordinal);
    }

    [Fact]
    public void FeaturedColumn_SpansEveryRowOfGroups()
    {
        // Three groups in two columns: two rows, so the featured column spans both.
        string html = Desktop(Render(Menu(new MegaPanelInput(Columns: 2, FeaturedTitle: "New"))));
        Assert.Contains("umbfy-mega--cols-2 umbfy-mega--featured umbfy-mega--rows-2", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-mega--rows", Desktop(Render(Menu(new MegaPanelInput(Columns: 3, FeaturedTitle: "New")))), StringComparison.Ordinal);
    }

    [Fact]
    public void UnsafeOrEmptyMegaOptions_AreIgnored()
    {
        ResolvedNavigation nav = Menu(new MegaPanelInput(Columns: 9, FeaturedLink: new UmbfyLinkInput("x", Url: "javascript:alert(1)")));
        Assert.Null(nav.Items[0].MegaPanel); // 9 columns is out of range, the link is unsafe: nothing left
        string html = Render(nav);
        Assert.DoesNotContain("javascript:", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-mega--", html, StringComparison.Ordinal);

        // Options only apply to mega menus: a simple dropdown ignores them.
        ResolvedNavigation simple = Resolver.Resolve(
            [new NavigationItem("Services", new UmbfyLinkInput(null, Url: "/s/"), Children: [Link("A", "/a/")], MegaPanel: new MegaPanelInput(Columns: 2))],
            "/", "horizontal", 2);
        Assert.Null(simple.Items[0].MegaPanel);
    }

    [Fact]
    public void Schema_AddsMenuDesignAndMegaOptions()
    {
        Assert.Contains(SiteBuilderAliases.MenuDesign, SiteBuilderAliases.SiteConfigurationProperties);
        Assert.StartsWith("starter-kit-site-builder-v", SiteBuilderAliases.SchemaVersion, StringComparison.Ordinal);
        Assert.NotEqual(SiteBuilderAliases.MenuDesignDataTypeKey, SiteBuilderAliases.HeaderDesignDataTypeKey);
    }

    [Fact]
    public void Stylesheet_ImplementsEveryClass_AndKeepsTheThemeFallbacks()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach ((string option, string[] values) in MenuDesign.Choices)
        {
            foreach (string value in values)
            {
                string cls = "umbfy-menu--" + MenuDesign.Prefixes[option] + "-" + value;
                Assert.True(css.Contains("." + cls, StringComparison.Ordinal), cls + " has no CSS rule");
            }
        }

        foreach (string cls in new[] { "umbfy-mega--cols-2", "umbfy-mega--cols-3", "umbfy-mega--cols-4", "umbfy-mega--full", "umbfy-mega--featured", "umbfy-mega--rows-2", "umbfy-mega__group", "umbfy-mega__heading", "umbfy-mega__featured" })
        {
            Assert.Contains("." + cls, css, StringComparison.Ordinal);
        }

        // Without a design, dropdowns keep the theme's tokens.
        Assert.Contains("border-radius: var(--umbfy-menu-radius, var(--umbfy-dropdown-radius, var(--umbfy-radius-medium, .5rem)))", css, StringComparison.Ordinal);
        Assert.Contains("box-shadow: var(--umbfy-menu-shadow, var(--umbfy-dropdown-shadow, var(--umbfy-shadow-medium", css, StringComparison.Ordinal);
        Assert.Contains("transform: var(--umbfy-menu-from, translateY(.25rem))", css, StringComparison.Ordinal);
        // The phone menu never downloads featured images.
        Assert.Contains(".umbfy-mobile-nav .umbfy-mega__image { display: none; }", css, StringComparison.Ordinal);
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
