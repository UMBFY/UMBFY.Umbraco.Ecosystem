using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.2: menus with dropdowns and mega menus, the utility bar, landing header and footer extras.</summary>
public sealed class NavigationRenderingTests
{
    private static readonly NavigationResolver Resolver = new(new UmbfyLinkResolver());
    private static readonly FoundationMarkupRenderer Markup = new();

    private static ResolvedNavigation Menu(string current = "/") => Resolver.Resolve(
        [
            new NavigationItem("Product", new UmbfyLinkInput(null), Mega: true, Children:
            [
                new NavigationItem("Features", new UmbfyLinkInput(null, Url: "/features/"), Icon: "zap", Description: "Automate <everything>"),
                new NavigationItem("Pricing", new UmbfyLinkInput(null, Url: "/pricing/")),
            ]),
            new NavigationItem("Services", new UmbfyLinkInput(null, Url: "/services/"), SortOrder: 1, Children:
            [
                new NavigationItem("Design", new UmbfyLinkInput(null, Url: "/services/design/")),
            ]),
            new NavigationItem("Empty heading", new UmbfyLinkInput(null), SortOrder: 2),
            new NavigationItem("Contact", new UmbfyLinkInput(null, Url: "/contact/"), SortOrder: 3),
        ],
        current,
        "horizontal",
        maxDepth: 2);

    private static HeaderRenderModel Header(ResolvedNavigation nav, UtilityBarModel? utility = null, bool showNavigation = true, string variant = "standard") => new(
        BrandIdentity.CreateDemo(),
        nav,
        null,
        HeaderConfiguration.CreateDefault(),
        variant,
        StarterKitConstants.DefaultThemeId,
        "umbfy-component umbfy-component--header umbfy-component--variant-" + variant,
        Utility: utility,
        ShowNavigation: showNavigation);

    [Fact]
    public void Resolver_KeepsLabelOnlyParents_WithChildren_AndDropsEmptyOnes()
    {
        ResolvedNavigation nav = Menu();

        Assert.Equal(["Product", "Services", "Contact"], nav.Items.Select(i => i.Label));
        ResolvedNavigationItem product = nav.Items[0];
        Assert.False(product.HasLink);
        Assert.True(product.CanRender);
        Assert.True(product.Mega);
        Assert.Equal("Automate <everything>", product.Children[0].Description);
    }

    [Fact]
    public void Dropdowns_UseDisclosureButtons_WithMatchingIds()
    {
        string html = Markup.RenderHeader(Header(Menu()));

        // Label-only entry: the button is the entry.
        Assert.Contains("<button type=\"button\" class=\"umbfy-nav__link umbfy-nav__toggle umbfy-nav__toggle--label\" aria-expanded=\"false\" aria-controls=\"umbfy-primary-nav-sub-1\" data-umbfy-submenu-toggle>Product", html, StringComparison.Ordinal);
        // Linked entry: keeps its link, plus a separate toggle with a hidden label.
        Assert.Contains("<a class=\"umbfy-nav__link\" href=\"/services/\">Services</a><button type=\"button\" class=\"umbfy-nav__toggle\"", html, StringComparison.Ordinal);
        Assert.Contains("Services submenu</span>", html, StringComparison.Ordinal);

        // Every aria-controls points at an element that exists, and ids are unique (desktop + drawer).
        string[] controls = Regex.Matches(html, "aria-controls=\"(umbfy-[a-z-]+-sub-\\d+)\"").Select(m => m.Groups[1].Value).ToArray();
        string[] ids = Regex.Matches(html, "<ul id=\"(umbfy-[a-z-]+-sub-\\d+)\"").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(4, controls.Length);
        Assert.Equal(controls.Order(), ids.Order());
        Assert.Equal(ids.Length, ids.Distinct().Count());
    }

    [Fact]
    public void MegaMenu_RendersIconsAndEncodedDescriptions()
    {
        string html = Markup.RenderHeader(Header(Menu()));

        Assert.Contains("umbfy-nav__item--has-children umbfy-nav__item--mega", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-nav__icon\" data-icon=\"zap\" aria-hidden=\"true\"></span>", html, StringComparison.Ordinal);
        Assert.Contains("<span class=\"umbfy-nav__description\">Automate &lt;everything&gt;</span>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Empty heading", html, StringComparison.Ordinal);
    }

    [Fact]
    public void ActivePage_IsMarkedAndItsBranchFlagged()
    {
        string html = Markup.RenderHeader(Header(Menu("/services/design/")));

        Assert.Contains("href=\"/services/design/\" aria-current=\"page\"", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-nav__item umbfy-nav__item--ancestor umbfy-nav__item--has-children", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LandingHeader_HasNoMenuToggleOrDrawer()
    {
        string html = Markup.RenderHeader(Header(ResolvedNavigation.Empty, showNavigation: false, variant: "landing"));

        Assert.Contains("umbfy-header--no-nav", html, StringComparison.Ordinal);
        Assert.DoesNotContain("data-umbfy-nav-toggle", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-mobile-nav", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<nav", html, StringComparison.Ordinal);
    }

    [Fact]
    public void UtilityBar_ShowsContactAndLinks_AndRepeatsLinksInTheDrawer()
    {
        IReadOnlyList<ResolvedNavigationItem> links = Resolver.Resolve(
            [new NavigationItem("Careers", new UmbfyLinkInput(null, Url: "/careers/")), new NavigationItem("Bad", new UmbfyLinkInput(null, Url: "javascript:alert(1)"), SortOrder: 1)],
            maxDepth: 1).Items;
        string html = Markup.RenderHeader(Header(Menu(), new UtilityBarModel("+31 (0)20 123 4567", "hello@example.com", links)));

        Assert.Contains("<div class=\"umbfy-utility\">", html, StringComparison.Ordinal);
        Assert.Contains("href=\"tel:+310201234567\"", html, StringComparison.Ordinal);
        Assert.Contains("href=\"mailto:hello@example.com\"", html, StringComparison.Ordinal);
        Assert.Contains("<nav class=\"umbfy-utility__nav\" aria-label=\"Secondary\">", html, StringComparison.Ordinal);
        Assert.Contains("id=\"umbfy-mobile-utility\"", html, StringComparison.Ordinal);
        Assert.Equal(2, Regex.Matches(html, "href=\"/careers/\"").Count);
        Assert.DoesNotContain("javascript:", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UtilityBar_IgnoresAnInvalidEmail_AndIsOmittedWhenEmpty()
    {
        string invalid = Markup.RenderHeader(Header(Menu(), new UtilityBarModel(null, "not an email", [])));
        Assert.DoesNotContain("mailto:", invalid, StringComparison.Ordinal);

        string empty = Markup.RenderHeader(Header(Menu(), new UtilityBarModel(null, null, [])));
        Assert.DoesNotContain("umbfy-utility", empty, StringComparison.Ordinal);
    }

    [Fact]
    public void Footer_RendersCtaBand_LegalLinks_AndBottomRow()
    {
        UmbfyButtonGroup buttons = new ButtonGroupResolver(new UmbfyLinkResolver(), new PropertyEditorValueValidator()).Resolve(
            [new UmbfyButtonInput(new UmbfyLinkInput("Start now", Url: "/start/"), ButtonStyleValue.Primary())],
            ButtonGroupAppearance.HeroDefaults);
        UmbfyLink privacy = new UmbfyLinkResolver().Resolve(new UmbfyLinkInput("Privacy", Url: "/privacy/"));
        FooterRenderModel footer = new(
            BrandIdentity.CreateDemo(),
            new FooterConfiguration("multi-column", null, null, LinkGroups: []),
            [],
            [],
            "© 2026 Acme",
            "multi-column",
            "theme",
            "umbfy-component umbfy-component--footer",
            Cta: new FooterCta("Ready <now>?", "Talk to us.", buttons),
            LegalLinks: [privacy]);

        string html = Markup.RenderFooter(footer);

        Assert.Contains("<section class=\"umbfy-footer__cta\">", html, StringComparison.Ordinal);
        Assert.Contains("<h2 class=\"umbfy-footer__cta-heading\">Ready &lt;now&gt;?</h2>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"/start/\"", html, StringComparison.Ordinal);
        Assert.Contains("<div class=\"umbfy-footer__bottom\"><p class=\"umbfy-footer__copyright\">&#169; 2026 Acme</p>", html, StringComparison.Ordinal);
        Assert.Contains("<nav class=\"umbfy-footer__legal\" aria-label=\"Legal\"><ul><li><a href=\"/privacy/\">Privacy</a></li></ul></nav>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Footer_WithoutCtaOrLegalLinks_RendersNoEmptyWrappers()
    {
        FooterRenderModel footer = new(
            BrandIdentity.CreateDemo(),
            new FooterConfiguration("compact", null, null, LinkGroups: []),
            [],
            [],
            null,
            "compact",
            "theme",
            "umbfy-component umbfy-component--footer",
            Cta: new FooterCta(" ", null, null));

        string html = Markup.RenderFooter(footer);

        Assert.DoesNotContain("umbfy-footer__cta", html, StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-footer__bottom", html, StringComparison.Ordinal);
    }
}
