using System.Reflection;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Header;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.3: header styles and Header Design options.</summary>
public sealed class HeaderDesignTests
{
    private static readonly NavigationResolver Resolver = new(new UmbfyLinkResolver());
    private static readonly FoundationMarkupRenderer Markup = new();

    private static ResolvedNavigation Menu(int count) => Resolver.Resolve(
        Enumerable.Range(1, count).Select(i => new NavigationItem("Item " + i, new UmbfyLinkInput(null, Url: "/p" + i + "/"), SortOrder: i)).ToArray(),
        "/",
        "horizontal",
        maxDepth: 2);

    private static string Render(string variant = "standard", HeaderDesign? design = null, int items = 4) => Markup.RenderHeader(new HeaderRenderModel(
        BrandIdentity.CreateDemo(),
        Menu(items),
        null,
        HeaderConfiguration.CreateDefault(),
        variant,
        StarterKitConstants.DefaultThemeId,
        "umbfy-component umbfy-component--header umbfy-component--variant-" + variant,
        Design: design));

    private static string HeaderClasses(string html) => Regex.Match(html, "<header class=\"([^\"]+)\"").Groups[1].Value;

    [Fact]
    public void NoDesign_RendersExactlyAsBefore()
    {
        foreach (string variant in new[] { "standard", "centered", "split", "minimal" })
        {
            string html = Render(variant);
            Assert.Equal(html, Render(variant, new HeaderDesign()));
            Assert.Equal($"umbfy-component umbfy-component--header umbfy-component--variant-{variant} umbfy-header--sticky", HeaderClasses(html));
            Assert.Contains("role=\"dialog\" aria-modal=\"true\"", html, StringComparison.Ordinal);
            Assert.DoesNotContain("umbfy-nav__item--split", html, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Choices_BecomeClasses_ForEveryOption()
    {
        HeaderDesign design = new()
        {
            Width = "full", Height = "tall", PaddingX = "roomy", PaddingY = "small", LogoPosition = "start", MenuAlign = "center",
            MenuGap = "loose", CtaPosition = "menu", Background = "translucent", BorderPosition = "around", BorderWidth = "medium",
            Radius = "pill", Shadow = "floating", Offset = "large", HideOnScroll = true, ScrollBackground = "elevate", MobileLayout = "fullscreen",
        };
        string classes = HeaderClasses(Render(design: design));

        foreach (string expected in new[]
                 {
                     "umbfy-header--width-full", "umbfy-header--h-tall", "umbfy-header--px-roomy", "umbfy-header--py-small",
                     "umbfy-header--logo-start", "umbfy-header--menu-center", "umbfy-header--gap-loose", "umbfy-header--cta-menu",
                     "umbfy-header--bg-translucent", "umbfy-header--border-around", "umbfy-header--bw-medium", "umbfy-header--radius-pill",
                     "umbfy-header--shadow-floating", "umbfy-header--offset-large", "umbfy-header--hide-on-scroll",
                     "umbfy-header--scroll-elevate", "umbfy-header--mobile-fullscreen",
                 })
        {
            Assert.Contains(expected, classes.Split(' '));
        }
    }

    [Fact]
    public void GlassAndScrolledAppearance_EmitClassesAndInlineStyle()
    {
        HeaderDesign design = new HeaderDesign
        {
            Background = "glass",
            ScrollBackground = "change",
            ScrolledAppearance = "dark-glass",
            GlassOpacity = 70,
            GlassBlur = 16,
            GlassSaturation = 150,
            GlassBorderOpacity = 40,
            GlassTransition = true,
        }.Normalize();

        string html = Render(design: design);
        string classes = HeaderClasses(html);
        Assert.Contains("umbfy-header--bg-glass", classes.Split(' '));
        Assert.Contains("umbfy-header--scroll-change", classes.Split(' '));
        Assert.Contains("umbfy-header--scrolled-bg-dark-glass", classes.Split(' '));
        Assert.Contains("umbfy-header--glass-transition", classes.Split(' '));
        Assert.Contains("style=\"--umbfy-header-glass-opacity:70;--umbfy-header-glass-blur:16px;--umbfy-header-glass-saturate:150;--umbfy-header-glass-border-opacity:40;\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void LegacyScrollSolid_ImpliesScrolledSolidClass()
    {
        string classes = HeaderClasses(Render(design: new HeaderDesign { ScrollBackground = "solid" }));
        Assert.Contains("umbfy-header--scroll-solid", classes.Split(' '));
        Assert.Contains("umbfy-header--scrolled-bg-solid", classes.Split(' '));
    }

    [Fact]
    public void TransparentIsNeverConvertedToGlass()
    {
        HeaderDesign d = HeaderDesign.Parse("""{"background":"transparent","scrollBackground":"none"}""");
        Assert.Equal("transparent", d.Background);
        Assert.Equal("none", d.ScrollBackground);
        Assert.False(HeaderDesign.IsGlassAppearance(d.Background));
        Assert.Null(d.GlassOpacity);
    }

    [Fact]
    public void StoredValues_AreValidated_UnknownValuesAndStylesAreDropped()
    {
        HeaderDesign d = HeaderDesign.Parse("""{"background":"url(javascript:alert(1))","radius":"large","height":"999px","hideOnScroll":true,"style":"x"}""");

        Assert.Null(d.Background);
        Assert.Null(d.Height);
        Assert.Equal("large", d.Radius);
        Assert.True(d.HideOnScroll);
        Assert.Equal(new HeaderDesign(), HeaderDesign.Parse("not json"));
        Assert.Equal(new HeaderDesign(), HeaderDesign.Parse(null));
        Assert.True(HeaderDesign.Parse("{}").IsEmpty);
        Assert.Equal(d, HeaderDesign.Parse(d.ToJson()));

        // Every class the server can emit is a fixed, safe token.
        foreach ((string option, string[] values) in HeaderDesign.Choices)
        {
            Assert.All(values, v => Assert.Matches("^[a-z0-9-]+$", v));
        }
    }

    [Fact]
    public void CenteredLogo_SplitsTheMenuInBalancedHalves()
    {
        string html = Render(design: new HeaderDesign { LogoPosition = "center" }, items: 5);
        string desktop = html[..html.IndexOf("id=\"umbfy-mobile-nav\"", StringComparison.Ordinal)];

        // Five entries: three before the logo, two after.
        Assert.Single(Regex.Matches(desktop, "umbfy-nav__item--split"));
        Assert.Matches("<li class=\"umbfy-nav__item umbfy-nav__item--split\"><a class=\"umbfy-nav__link\" href=\"/p4/\"", desktop);
        Assert.DoesNotContain("umbfy-nav__item--split", html[html.IndexOf("id=\"umbfy-mobile-nav\"", StringComparison.Ordinal)..], StringComparison.Ordinal);
    }

    [Fact]
    public void Minimal_ShowsFourEntries_AndKeepsTheMenuButtonForMore()
    {
        Assert.DoesNotContain("umbfy-header--overflow", Render("minimal", items: 4), StringComparison.Ordinal);
        Assert.Contains("umbfy-header--overflow", Render("minimal", items: 6), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-header--overflow", Render("standard", items: 6), StringComparison.Ordinal);
        Assert.Equal(4, FoundationMarkupRenderer.MinimalMenuItems);
    }

    [Fact]
    public void DropdownPhoneMenu_IsANonModalRegion()
    {
        string html = Render(design: new HeaderDesign { MobileLayout = "dropdown" });
        Assert.Contains("class=\"umbfy-mobile-nav__panel\" role=\"region\" aria-label=\"Mobile navigation\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("aria-modal", html, StringComparison.Ordinal);
        Assert.Contains("role=\"dialog\" aria-modal=\"true\"", Render(design: new HeaderDesign { MobileLayout = "fullscreen" }), StringComparison.Ordinal);
    }

    [Fact]
    public void HeaderStyles_IncludeClassicFloatingOverlayAndKeepLanding()
    {
        string[] ids = HeaderComponent.Instance.SupportedVariants.Select(v => v.Id).ToArray();
        Assert.Equal(["standard", "floating", "centered", "split", "minimal", "overlay", "landing", "navbar"], ids);
        Assert.Equal("Classic", HeaderComponent.Instance.SupportedVariants[0].Name);
        Assert.Equal("standard", HeaderComponent.Instance.DefaultVariantId);
        Assert.Contains(SiteBuilderAliases.HeaderDesign, SiteBuilderAliases.HeaderProperties);
        Assert.Contains(SiteBuilderAliases.HeaderDesign, SiteBuilderAliases.SiteConfigurationProperties);
    }

    [Fact]
    public void Stylesheet_ImplementsEveryClass_AndStaysEquivalentWithoutChoices()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        Dictionary<string, string> prefix = new()
        {
            ["Width"] = "width", ["Height"] = "h", ["PaddingX"] = "px", ["PaddingY"] = "py", ["LogoPosition"] = "logo", ["MenuAlign"] = "menu",
            ["MenuGap"] = "gap", ["CtaPosition"] = "cta", ["Background"] = "bg", ["BorderPosition"] = "border", ["BorderWidth"] = "bw",
            ["Radius"] = "radius", ["Shadow"] = "shadow", ["Offset"] = "offset", ["ScrollBackground"] = "scroll",
            ["ScrolledAppearance"] = "scrolled-bg", ["MobileLayout"] = "mobile",
        };

        // Defaults that equal the preset's look need no rule of their own.
        HashSet<string> noRule = ["umbfy-header--logo-start", "umbfy-header--cta-end", "umbfy-header--border-bottom", "umbfy-header--mobile-drawer"];
        // The Bottom Dock options (0.95) style the dock, not the header: Sk095BottomDockTests covers them.
        foreach ((string option, string[] values) in HeaderDesign.Choices.Where(c => !c.Key.StartsWith("Dock", StringComparison.Ordinal)))
        {
            foreach (string value in values)
            {
                string css_class = "umbfy-header--" + prefix[option] + "-" + value;
                if (!noRule.Contains(css_class))
                {
                    Assert.True(css.Contains("." + css_class, StringComparison.Ordinal) || css.Contains(":is(." + css_class, StringComparison.Ordinal) || css.Contains("," + css_class, StringComparison.Ordinal) || css.Contains(" " + css_class, StringComparison.Ordinal), css_class + " has no CSS rule");
                }
            }
        }

        // Existing rules read the new variables with their previous values as fallback.
        Assert.Contains("min-height: var(--umbfy-header-min-height, 4.5rem)", css, StringComparison.Ordinal);
        Assert.Contains("gap: var(--umbfy-header-menu-gap, var(--umbfy-space-6, 1.5rem))", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-surface", css, StringComparison.Ordinal);

        // Transparent overlay positions absolutely; scroll paint uses the surface cascade (no forced !important solid).
        Assert.Contains(".umbfy-header--transparent {", css, StringComparison.Ordinal);
        Assert.Contains("--umbfy-header-surface: transparent", css, StringComparison.Ordinal);
        Assert.DoesNotContain(
            ".umbfy-header--transparent.umbfy-header--scrolled { background: var(--umbfy-header-sticky-bg, var(--umbfy-color-surface-primary, #fff)) !important;",
            css,
            StringComparison.Ordinal);
        Assert.Contains(
            ".umbfy-component--header.umbfy-component--variant-floating.umbfy-header--scrolled",
            css,
            StringComparison.Ordinal);
        Assert.Contains("background: transparent; box-shadow: none;", css, StringComparison.Ordinal);

        // Floating outer stays clear while scrolled (regression: full-width bar behind the pill).
        Assert.Contains(
            ".umbfy-component--header.umbfy-component--variant-floating.umbfy-header--scrolled,\n.umbfy-component--header.umbfy-component--variant-floating.umbfy-header--stuck {\n  background: transparent; box-shadow: none;\n}",
            css,
            StringComparison.Ordinal);

        // A backdrop-filter on the header would trap the fixed phone menu inside it: blur only on pseudo-elements.
        // Only rules that *apply* the filter (not transition lists or @supports queries) must target ::before.
        foreach (Match m in Regex.Matches(css, @"[^{}]*\{[^}]*\b(?:-webkit-)?backdrop-filter\s*:"))
        {
            string block = m.Value;
            if (block.Contains("@supports", StringComparison.Ordinal))
            {
                continue;
            }

            if (block.Contains("umbfy-header", StringComparison.Ordinal) || block.Contains("umbfy-component--header", StringComparison.Ordinal))
            {
                Assert.Contains("::before", block, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void ScrollNone_KeepsTransparentSurfaceRule()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        Assert.Contains(
            ".umbfy-header--transparent.umbfy-header--scroll-none.umbfy-header--scrolled",
            css,
            StringComparison.Ordinal);
        Assert.Contains("umbfy-header--scroll-change", css, StringComparison.Ordinal);
        Assert.Contains("umbfy-header--bg-dark-glass", css, StringComparison.Ordinal);
        Assert.Contains("umbfy-header--bg-gradient", css, StringComparison.Ordinal);
    }

    [Fact]
    public void AFloatingHeaderNeverCarriesTheScrolledShadowOnItsOuterBand()
    {
        // The outer element of a Floating header spans the viewport while only the inner panel is painted.
        // A box-shadow there drew a faint full-width line across the page as soon as it scrolled, so the
        // shadow belongs to the selectors that exclude Floating, and to the panel.
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));

        int shared = css.IndexOf(
            ".umbfy-component--header.umbfy-header--scroll-change.umbfy-header--scrolled:not([class*=\"umbfy-header--scrolled-bg-\"]) {",
            StringComparison.Ordinal);
        Assert.True(shared > 0, "the shared scrolled-appearance block is gone; check this rule still holds");
        string block = css[shared..css.IndexOf('}', shared)];
        Assert.DoesNotContain("box-shadow", block, StringComparison.Ordinal);

        // Every selector that does paint the scrolled shadow leaves Floating out.
        foreach (string selector in css.Split("box-shadow: var(--umbfy-shadow-small")[..^1])
        {
            string rule = selector[(selector.LastIndexOf('}') + 1)..];
            if (!rule.Contains("umbfy-header--scrolled", StringComparison.Ordinal))
            {
                continue;
            }

            Assert.Contains(":not(.umbfy-component--variant-floating)", rule, StringComparison.Ordinal);
            Assert.Contains(":not(.umbfy-header--has-floating)", rule, StringComparison.Ordinal);
        }

        Assert.Contains(
            ".umbfy-component--variant-floating.umbfy-header--scrolled,\n.umbfy-component--variant-floating.umbfy-header--stuck,",
            css,
            StringComparison.Ordinal);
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
