using System.Reflection;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Components.Tracking;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-08.4.5: footer layouts from the same content, Footer Design and the footer newsletter.</summary>
public sealed class FooterDesignTests
{
    private static readonly FoundationMarkupRenderer Markup = new();
    private static readonly UmbfyLinkResolver Links = new();

    private static UmbfyLink Link(string label, string url) => Links.Resolve(new UmbfyLinkInput(label, Url: url));

    /// <summary>One footer's content: columns, contact, social, legal links and a call to action.</summary>
    internal static FooterRenderModel Footer(string variant, FooterDesign? design = null, string? newsletter = null)
    {
        UmbfyButtonGroup buttons = new ButtonGroupResolver(Links, new PropertyEditorValueValidator()).Resolve(
            [new UmbfyButtonInput(new UmbfyLinkInput("Start a project", Url: "/contact/"), ButtonStyleValue.Primary())],
            ButtonGroupAppearance.HeroDefaults);
        return new FooterRenderModel(
            BrandIdentity.CreateDemo(),
            new FooterConfiguration(variant, null, null, LinkGroups: []),
            [
                ("Products", [Link("Tents", "/tents/"), Link("Stoves", "/stoves/")]),
                ("Support", [Link("Docs", "/docs/"), Link("Status", "/status/")]),
            ],
            [new ResolvedSocialLink("x", Link("X", "https://x.com/acme"), "X", null, ComponentTrackingMetadata.Disabled)],
            "© 2026 Acme",
            variant,
            "theme",
            "umbfy-component umbfy-component--footer umbfy-component--variant-" + variant,
            new FooterContact("hello@acme.test", "+44 20 7946 0000", ["1 High Street"], []),
            new FooterCta("Have a project in mind?", "Tell us about it.", buttons),
            [Link("Privacy", "/privacy/"), Link("Terms", "/terms/"), Link("Cookies", "/cookies/"), Link("Imprint", "/imprint/")],
            design,
            newsletter);
    }

    [Theory]
    [InlineData("simple")]
    [InlineData("multi-column")]
    [InlineData("centered")]
    [InlineData("compact")]
    public void OriginalStyles_RenderAsBefore(string variant)
    {
        string html = Markup.RenderFooter(Footer(variant));
        Assert.Equal(html, Markup.RenderFooter(Footer(variant, new FooterDesign())));
        Assert.StartsWith($"<footer class=\"umbfy-component umbfy-component--footer umbfy-component--variant-{variant}\" data-umbfy-component=\"footer\"", html, StringComparison.Ordinal);
        // Every part, in the original order: band, brand, columns + contact, social, bottom.
        string[] order = ["umbfy-footer__cta\"", "umbfy-brand", "umbfy-footer__groups", "umbfy-footer__contact", "umbfy-social\"", "umbfy-footer__bottom"];
        int last = -1;
        foreach (string part in order)
        {
            int at = html.IndexOf(part, StringComparison.Ordinal);
            Assert.True(at > last, part + " missing or out of order");
            last = at;
        }

        Assert.DoesNotContain("umbfy-footer__lead", html, StringComparison.Ordinal);
        Assert.Contains("<nav class=\"umbfy-footer__legal\" aria-label=\"Legal\"><ul><li><a href=\"/privacy/\">Privacy</a></li><li><a href=\"/terms/\">Terms</a></li><li><a href=\"/cookies/\">Cookies</a></li><li><a href=\"/imprint/\">Imprint</a></li></ul></nav>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void TheSameContent_GivesVisiblyDifferentLayouts()
    {
        Dictionary<string, string> html = new[] { "corporate", "agency", "minimal", "product", "campaign" }
            .ToDictionary(v => v, v => Markup.RenderFooter(Footer(v)));
        Assert.Equal(5, html.Values.Distinct().Count());

        // Corporate: logo, columns, contact column, social, legal bar.
        Assert.All(["umbfy-brand", "umbfy-footer__groups", "umbfy-footer__contact", "umbfy-social\"", "umbfy-footer__bottom", "umbfy-footer__cta\""],
            part => Assert.Contains(part, html["corporate"], StringComparison.Ordinal));

        // Agency: a big statement and a prominent email/phone instead of a contact column.
        Assert.Contains("<h2 class=\"umbfy-footer__statement-heading\">Have a project in mind?</h2>", html["agency"], StringComparison.Ordinal);
        Assert.Contains("<a class=\"umbfy-footer__reach-link umbfy-footer__reach-email\" href=\"mailto:hello@acme.test\">hello@acme.test</a>", html["agency"], StringComparison.Ordinal);
        Assert.Contains("href=\"tel:+442079460000\"", html["agency"], StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-footer__cta\"", html["agency"], StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-footer__contact", html["agency"], StringComparison.Ordinal);
        Assert.Contains("umbfy-footer__groups", html["agency"], StringComparison.Ordinal);

        // Minimal: copyright and essential links only.
        Assert.All(["umbfy-brand", "umbfy-footer__groups", "umbfy-footer__contact", "umbfy-footer__cta\"", "umbfy-footer__lead"],
            part => Assert.DoesNotContain(part, html["minimal"], StringComparison.Ordinal));
        Assert.Contains("umbfy-footer__copyright", html["minimal"], StringComparison.Ordinal);

        // Product: columns but no contact column; Campaign: CTA band, brand, compact legal, no columns or social.
        Assert.Contains("umbfy-footer__groups", html["product"], StringComparison.Ordinal);
        Assert.All(["umbfy-footer__groups", "umbfy-footer__contact", "umbfy-social\""],
            part => Assert.DoesNotContain(part, html["campaign"], StringComparison.Ordinal));
        Assert.Contains("umbfy-footer__cta\"", html["campaign"], StringComparison.Ordinal);
        Assert.Contains("umbfy-brand", html["campaign"], StringComparison.Ordinal);
    }

    [Fact]
    public void SmallLayouts_LimitTheirLinks()
    {
        string campaign = Markup.RenderFooter(Footer("campaign"));
        Assert.Contains("/cookies/", campaign, StringComparison.Ordinal);
        Assert.DoesNotContain("/imprint/", campaign, StringComparison.Ordinal);

        // Minimal without legal links uses its first column as essential links.
        string minimal = Markup.RenderFooter(Footer("minimal") with { LegalLinks = [] });
        Assert.Contains("<nav class=\"umbfy-footer__legal\" aria-label=\"Products\"><ul><li><a href=\"/tents/\">Tents</a></li><li><a href=\"/stoves/\">Stoves</a></li></ul></nav>", minimal, StringComparison.Ordinal);
    }

    [Fact]
    public void FooterDesign_AddsValidatedClasses_AndCanMoveTheCallToAction()
    {
        FooterDesign design = FooterDesign.Parse("""{"columns":4,"background":"light","shape":"floating","cta":"card","social":"neon","bogus":"x"}""");
        Assert.Equal(new FooterDesign { Columns = "4", Background = "light", Shape = "floating", Cta = "card" }, design);
        Assert.True(FooterDesign.Parse("not json").IsEmpty);
        Assert.True(FooterDesign.Parse("[1]").IsEmpty);

        string html = Markup.RenderFooter(Footer("multi-column", design));
        Assert.StartsWith("<footer class=\"umbfy-component umbfy-component--footer umbfy-component--variant-multi-column umbfy-footer--cols-4 umbfy-footer--bg-light umbfy-footer--shape-floating umbfy-footer--cta-card\"", html, StringComparison.Ordinal);

        // Agency's statement can go back to a band; any style can use the statement.
        Assert.Contains("umbfy-footer__cta\"", Markup.RenderFooter(Footer("agency", new FooterDesign { Cta = "band" })), StringComparison.Ordinal);
        Assert.Contains("umbfy-footer__statement", Markup.RenderFooter(Footer("corporate", new FooterDesign { Cta = "inline" })), StringComparison.Ordinal);
    }

    [Fact]
    public void DarkFooters_ShowTheLogoForDarkBackgrounds_UnlessTheLogoChoiceSaysOtherwise()
    {
        BrandIdentity brand = new("/media/logo.svg", "/media/logo-inverse.svg", "Acme", "Acme", "/");
        string Render(FooterDesign? design) => Markup.RenderFooter(Footer("corporate", design) with { Brand = brand });
        const string inverse = "<img class=\"umbfy-brand__logo umbfy-brand__logo--alt\" src=\"/media/logo-inverse.svg\"";
        const string original = "<img class=\"umbfy-brand__logo\" src=\"/media/logo.svg\"";

        // Automatic: dark and brand footers use the dark-background logo; light ones keep the main logo.
        Assert.Contains(inverse, Render(null), StringComparison.Ordinal);
        Assert.Contains(inverse, Render(new FooterDesign { Background = "brand" }), StringComparison.Ordinal);
        Assert.Contains(original, Render(new FooterDesign { Background = "light" }), StringComparison.Ordinal);
        Assert.Contains(original, Render(new FooterDesign { Background = "subtle" }), StringComparison.Ordinal);

        // An explicit choice keeps the main logo and only changes how it is coloured.
        string white = Render(new FooterDesign { Logo = "white" });
        Assert.Contains(original, white, StringComparison.Ordinal);
        Assert.Contains("umbfy-footer--logo-white", white, StringComparison.Ordinal);
        Assert.Contains("umbfy-footer--logo-original", Render(new FooterDesign { Logo = "original" }), StringComparison.Ordinal);

        // Without a dark-background logo nothing changes (the CSS turns the main logo white, as before).
        Assert.Contains(original, Markup.RenderFooter(Footer("corporate") with { Brand = brand with { AlternateLogoUrl = null } }), StringComparison.Ordinal);
        Assert.Equal(new FooterDesign { Logo = "white" }, FooterDesign.Parse("""{"logo":"white"}"""));
        Assert.True(FooterDesign.Parse("""{"logo":"pink"}""").IsEmpty);
    }

    [Fact]
    public void Newsletter_IsOnlyShownWhereTheLayoutHasRoom()
    {
        const string form = "<section class=\"umbfy-newsletter\">signup</section>";
        Assert.Contains("<div class=\"umbfy-footer__newsletter\">" + form + "</div>", Markup.RenderFooter(Footer("product", newsletter: form)), StringComparison.Ordinal);
        Assert.Contains("umbfy-footer__newsletter", Markup.RenderFooter(Footer("corporate", newsletter: form)), StringComparison.Ordinal);
        foreach (string small in new[] { "minimal", "campaign", "compact" })
        {
            Assert.DoesNotContain("umbfy-footer__newsletter", Markup.RenderFooter(Footer(small, newsletter: form)), StringComparison.Ordinal);
        }

        Assert.DoesNotContain("umbfy-footer__newsletter", Markup.RenderFooter(Footer("product")), StringComparison.Ordinal);
    }

    [Fact]
    public void FooterSignup_PostsItsSourceNode()
    {
        Guid source = Guid.NewGuid();
        NewsletterRenderModel model = new(
            "Product news", null, "none", null, null, null, "Subscribe", "Thanks!", NewsletterBlockFields.Endpoint,
            Guid.NewGuid(), Guid.NewGuid(), "token", "stacked", "umbfy-newsletter umbfy-newsletter--footer", null, null, "b1", null, false, null);
        string html = new SiteBuilderMarkupRenderer().RenderNewsletter(model with { SourceKey = source });
        Assert.Contains($"<input type=\"hidden\" name=\"_source\" value=\"{source:N}\" />", html, StringComparison.Ordinal);
        Assert.DoesNotContain("_source", new SiteBuilderMarkupRenderer().RenderNewsletter(model), StringComparison.Ordinal);
    }

    [Fact]
    public void Schema_AddsFooterDesignNewsletterAndLayouts()
    {
        Assert.StartsWith("starter-kit-site-builder-v", SiteBuilderAliases.SchemaVersion, StringComparison.Ordinal);
        foreach (string alias in new[] { SiteBuilderAliases.FooterDesign, SiteBuilderAliases.FooterNewsletter })
        {
            Assert.Contains(alias, SiteBuilderAliases.SiteConfigurationProperties);
            Assert.Contains(alias, SiteBuilderAliases.FooterProperties);
        }

        Guid[] keys = [SiteBuilderAliases.FooterDesignDataTypeKey, SiteBuilderAliases.FooterNewsletterDataTypeKey, SiteBuilderAliases.MenuDesignDataTypeKey,
            SiteBuilderAliases.HeaderDesignDataTypeKey, SiteBuilderAliases.MegaWidthDataTypeKey, SiteBuilderAliases.NewsletterStyleDataTypeKey];
        Assert.Equal(keys.Length, keys.Distinct().Count());
        Assert.Equal(["simple", "multi-column", "centered", "compact", "corporate", "agency", "minimal", "product", "campaign"],
            FooterComponent.Instance.SupportedVariants.Select(v => v.Id));
        Assert.Equal("multi-column", FooterComponent.Instance.DefaultVariantId);
        Assert.Equal("Umbfy.StarterKit.PropertyEditorUi.FooterDesigner", PropertyEditorCatalog.FooterDesigner);
    }

    [Fact]
    public void Stylesheet_ImplementsEveryClass_AndKeepsTheOldValues()
    {
        string css = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client/public/umbfy-site.css"));
        foreach ((string option, string[] values) in FooterDesign.Choices)
        {
            foreach (string value in values)
            {
                string cls = "umbfy-footer--" + FooterDesign.Prefixes[option] + "-" + value;
                Assert.True(css.Contains("." + cls, StringComparison.Ordinal), cls + " has no CSS rule");
            }
        }

        foreach (string layout in new[] { "corporate", "agency", "minimal", "product", "campaign" })
        {
            Assert.Contains(".umbfy-component--variant-" + layout, css, StringComparison.Ordinal);
        }

        Assert.Contains("background: var(--umbfy-footer-bg, var(--umbfy-color-surface-inverse, #0f172a))", css, StringComparison.Ordinal);
        Assert.Contains("padding-block: var(--umbfy-footer-py, var(--umbfy-space-12, 3rem))", css, StringComparison.Ordinal);
        Assert.Contains("border-top: var(--umbfy-footer-divider, 1px solid rgba(255,255,255,.15))", css, StringComparison.Ordinal);
        Assert.Contains("filter: var(--umbfy-footer-logo-filter, brightness(0) invert(1))", css, StringComparison.Ordinal);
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
