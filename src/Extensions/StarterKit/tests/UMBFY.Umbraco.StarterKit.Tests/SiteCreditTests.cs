using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>0.105: "Designed &amp; developed by UMBFY" under the copyright, on unless the website turns it off.</summary>
public sealed class SiteCreditTests
{
    [Fact]
    public void The_credit_links_to_umbfy_with_a_nofollow_link_that_opens_in_the_same_tab()
    {
        Assert.Contains("Designed &amp; developed by <a href=\"https://www.umbfy.com\" rel=\"noopener nofollow\">UMBFY</a>", SiteCredit.Html, StringComparison.Ordinal);
        Assert.DoesNotContain("target=", SiteCredit.Html, StringComparison.Ordinal);
    }

    [Fact]
    public void The_footer_builder_legal_row_shows_the_credit_only_when_asked()
    {
        FooterLegalRenderModel model = new(new FooterItemFrame("umbfy-footer-legal", FooterDesignTests.Footer("minimal")), "© 2026 Acme", []);
        Assert.DoesNotContain("umbfy-footer__credit", FooterBuilderMarkup.RenderLegal(model), StringComparison.Ordinal);

        string html = FooterBuilderMarkup.RenderLegal(model with { ShowCredit = true });
        int copyright = html.IndexOf("umbfy-footer__copyright", StringComparison.Ordinal);
        int credit = html.IndexOf("umbfy-footer__credit", StringComparison.Ordinal);
        Assert.True(copyright >= 0 && credit > copyright, "the credit follows the copyright");
    }

    [Theory]
    [InlineData("minimal")]
    [InlineData("corporate")]
    [InlineData("agency")]
    [InlineData("product")]
    [InlineData("campaign")]
    public void Every_footer_style_shows_the_credit_after_the_copyright_only_when_asked(string variant)
    {
        FoundationMarkupRenderer markup = new();
        Assert.DoesNotContain("umbfy-footer__credit", markup.RenderFooter(FooterDesignTests.Footer(variant)), StringComparison.Ordinal);

        string html = markup.RenderFooter(FooterDesignTests.Footer(variant) with { ShowCredit = true });
        int bottom = html.IndexOf("umbfy-footer__bottom", StringComparison.Ordinal);
        int copyright = html.IndexOf("umbfy-footer__copyright", StringComparison.Ordinal);
        int credit = html.IndexOf("umbfy-footer__credit", StringComparison.Ordinal);
        Assert.True(bottom >= 0 && copyright > bottom && credit > copyright, variant);
    }

    [Fact]
    public void Websites_can_turn_it_off_in_their_settings_and_it_is_on_otherwise()
    {
        Assert.Contains(SiteBuilderAliases.ShowSiteCredit, SiteBuilderAliases.SiteConfigurationProperties);
        string context = File.ReadAllText(Path.Combine(Root(), "src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/SiteBuilder/Site/UmbfySiteContext.cs"));
        Assert.Contains("ShowCredit = site.Bool(SiteBuilderAliases.ShowSiteCredit, defaultValue: true)", context, StringComparison.Ordinal);
    }

    private static string Root()
    {
        string dir = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir)!;
        }

        return dir;
    }
}
