using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class MarketingSiteTests
{
    private static readonly Guid HomeKey = Guid.NewGuid();

    [Fact]
    public void Pixels_AreValidated_AndInheritedFromGlobalDefaults()
    {
        UmbfySettingsChain chain = Chain(
            settings: [(SiteBuilderAliases.MetaPixelId, "123456789012345"), (SiteBuilderAliases.GoogleAdsId, "aw-1234567"), (SiteBuilderAliases.TikTokPixelId, "bad id!")],
            global: [(SiteBuilderAliases.ClarityProjectId, "ABCD1234EF"), (SiteBuilderAliases.HotjarSiteId, "<script>")]);

        UmbfyMarketingPixels pixels = UmbfyMarketingPixelsFactory.Create(chain);

        Assert.Equal("123456789012345", pixels.Meta);
        Assert.Equal("AW-1234567", pixels.GoogleAds);
        Assert.Null(pixels.TikTok);
        Assert.Equal("abcd1234ef", pixels.Clarity);
        Assert.Null(pixels.Hotjar);
        Assert.Equal(2, pixels.Problems.Count);
        Assert.True(pixels.Any);
    }

    [Fact]
    public void Pixels_TurnOnTheBanner_GoToTheConfig_AndNeverInPreview()
    {
        UmbfySettingsChain chain = Chain(settings: [(SiteBuilderAliases.MetaPixelId, "123456789012345")]);
        UmbfyConsentSettings settings = UmbfyConsentSettingsFactory.Create(chain, new NoLinks());
        Assert.True(settings.ShowBanner);

        string live = UmbfyConsentMarkup.Render(settings, isPreview: false);
        JsonNode config = Config(live);
        Assert.Equal("123456789012345", config["pixels"]!["meta"]!.ToString());
        Assert.Contains("id=\"umbfy-consent\"", live, StringComparison.Ordinal);

        string preview = UmbfyConsentMarkup.Render(settings, isPreview: true);
        Assert.Null(Config(preview)["pixels"]);
    }

    [Fact]
    public void InvalidPixel_IsExplainedInPreviewOnly()
    {
        UmbfySettingsChain chain = Chain(settings: [(SiteBuilderAliases.LinkedInPartnerId, "abc")]);
        UmbfyConsentSettings settings = UmbfyConsentSettingsFactory.Create(chain, new NoLinks());
        Assert.Contains("LinkedIn", settings.Problem, StringComparison.Ordinal);
        Assert.Contains("umbfy-preview-note", UmbfyConsentMarkup.Render(settings, isPreview: true), StringComparison.Ordinal);
        Assert.DoesNotContain("umbfy-preview-note", UmbfyConsentMarkup.Render(settings, isPreview: false), StringComparison.Ordinal);
    }

    [Fact]
    public void NewsletterTarget_BlockOverridesSite_SiteFallsBackToGlobalDefaults()
    {
        string site = """{"connection":"mailchimp","listId":"site-list","doubleOptIn":true,"tags":["website"]}""";
        string global = """{"connection":"mailchimp","listId":"global-list","doubleOptIn":false}""";

        Assert.Equal("site-list", NewsletterTargetValue.Resolve(null, Chain(settings: [(SiteBuilderAliases.NewsletterTarget, site)], global: [(SiteBuilderAliases.NewsletterTarget, global)]))!.ListId);
        Assert.Equal("global-list", NewsletterTargetValue.Resolve(null, Chain(settings: [], global: [(SiteBuilderAliases.NewsletterTarget, global)]))!.ListId);

        var block = Fake.Element(SiteBuilderAliases.NewsletterBlock, (SiteBuilderAliases.NewsletterTarget, """{"connection":"brevo","listId":"7"}"""));
        NewsletterTargetValue fromBlock = NewsletterTargetValue.Resolve(block, Chain(settings: [(SiteBuilderAliases.NewsletterTarget, site)]))!;
        Assert.Equal("brevo", fromBlock.Connection);
        Assert.True(fromBlock.DoubleOptIn); // missing → on

        Assert.Null(NewsletterTargetValue.Parse("""{"connection":"x"}"""));
        Assert.Null(NewsletterTargetValue.Parse("not json"));
        NewsletterTarget target = NewsletterTargetValue.Parse(site)!.ToTarget(["contact-form", "Website"]);
        Assert.Equal(["website", "contact-form"], target.Tags);
    }

    [Fact]
    public void NewsletterMarkup_HasNoAntiforgeryToken_HoneypotAndAccessibleFields()
    {
        NewsletterRenderModel model = new(
            "Join", "Monthly tips", "first", "Yes please", "/privacy/", "Privacy policy", "Subscribe", "Thanks!",
            NewsletterBlockFields.Endpoint, Guid.NewGuid(), Guid.NewGuid(), "token", "inline", "umbfy-newsletter umbfy-newsletter--inline",
            null, "umbfy-newsletter-b1", "b1", null, IsPreview: false, PreviewProblem: null);

        string html = new SiteBuilderMarkupRenderer().RenderNewsletter(model);

        Assert.Contains("data-umbfy-newsletter", html, StringComparison.Ordinal);
        Assert.DoesNotContain("RequestVerificationToken", html, StringComparison.Ordinal);
        Assert.Contains("name=\"website\"", html, StringComparison.Ordinal); // honeypot
        Assert.Contains("autocomplete=\"given-name\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("name=\"lastName\"", html, StringComparison.Ordinal);
        Assert.Contains("type=\"checkbox\" id=\"b1-consent\"", html, StringComparison.Ordinal);
        Assert.Contains("for=\"b1-email\"", html, StringComparison.Ordinal);

        string sent = new SiteBuilderMarkupRenderer().RenderNewsletter(model with { Result = "sent" });
        Assert.Contains("Thanks!", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("<form", sent, StringComparison.Ordinal);

        string preview = new SiteBuilderMarkupRenderer().RenderNewsletter(model with { IsPreview = true, PreviewProblem = "Choose a list." });
        Assert.Contains("Choose a list.", preview, StringComparison.Ordinal);
    }

    [Fact]
    public void NameFields_AcceptEditorLabels()
    {
        Assert.Equal("none", NewsletterBlockMapper.NameFields(null));
        Assert.Equal("first", NewsletterBlockMapper.NameFields("First name"));
        Assert.Equal("full", NewsletterBlockMapper.NameFields("First and last name"));
    }

    private static JsonNode Config(string html)
    {
        const string start = "id=\"umbfy-consent-config\">";
        int from = html.IndexOf(start, StringComparison.Ordinal) + start.Length;
        int to = html.IndexOf("</script>", from, StringComparison.Ordinal);
        return JsonNode.Parse(html[from..to])!;
    }

    private static UmbfySettingsChain Chain((string, object?)[]? settings = null, (string, object?)[]? global = null) =>
        new(
            Fake.Content(SiteBuilderAliases.HomeDocumentType, HomeKey, []),
            settings is null ? null : Fake.Content(SiteBuilderAliases.SiteSettingsDocumentType, Guid.NewGuid(), settings),
            global is null ? null : Fake.Content(SiteBuilderAliases.GlobalSettingsDocumentType, Guid.NewGuid(), global));

    private sealed class NoLinks : UMBFY.Umbraco.StarterKit.Components.Links.IUmbfyLinkResolver
    {
        public UMBFY.Umbraco.StarterKit.Components.Links.UmbfyLink Resolve(UMBFY.Umbraco.StarterKit.Components.Links.UmbfyLinkInput input) =>
            throw new NotSupportedException();

        public IReadOnlyList<UMBFY.Umbraco.StarterKit.Components.Links.UmbfyLink> ResolveMany(IEnumerable<UMBFY.Umbraco.StarterKit.Components.Links.UmbfyLinkInput> inputs) => [];
    }
}
