using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>SK-10: element types and fields that nothing renders are retired, never reused.</summary>
public sealed class SchemaAuditTests
{
    [Fact]
    public void RetiredElementTypes_AreTheFourUnreachableSk06Elements_WithStableKeys()
    {
        Assert.Equal(
            [
                Guid.Parse("a1000001-0006-4000-8000-000000000003"),
                Guid.Parse("a1000001-0006-4000-8000-000000000004"),
                Guid.Parse("a1000001-0006-4000-8000-000000000005"),
                Guid.Parse("a1000001-0006-4000-8000-000000000030"),
            ],
            RetiredSchema.ElementTypes);
    }

    [Fact]
    public void RetiredElementTypes_AreNotOfferedAsBlocks()
    {
        foreach (Guid key in RetiredSchema.ElementTypes)
        {
            Assert.DoesNotContain(key, BlockGridLayout.PackageBlockKeys);
            Assert.DoesNotContain(key, BlockGridLayout.ColumnContentKeys);
        }
    }

    [Fact]
    public void GlobalDescriptors_PointAtTheTypesThatAreRendered()
    {
        string[] retired =
        [
            ComponentSchemaAliases.HeaderSettings,
            ComponentSchemaAliases.FooterSettings,
            ComponentSchemaAliases.ColumnsSettings,
            ComponentSchemaAliases.SiteSettings,
        ];
        foreach (IComponentDescriptor descriptor in new IComponentDescriptor[]
                 {
                     HeaderComponent.Instance, FooterComponent.Instance, ColumnsComponent.Instance,
                 })
        {
            Assert.DoesNotContain(descriptor.ContentElementAlias, retired);
            Assert.DoesNotContain(descriptor.SettingsElementAlias, retired);
        }

        Assert.Equal(SiteBuilderAliases.HeaderDocumentType, HeaderComponent.Instance.ContentElementAlias);
        Assert.Equal(SiteBuilderAliases.FooterDocumentType, FooterComponent.Instance.ContentElementAlias);
        Assert.Equal(SiteBuilderAliases.TwoColumnsBlock, ColumnsComponent.Instance.ContentElementAlias);
        Assert.Equal(SiteBuilderAliases.TwoColumnsSettings, ColumnsComponent.Instance.SettingsElementAlias);
    }

    [Fact]
    public void RetiredProperties_AreUniqueAndNeverOnTheBlockLabelFields()
    {
        Assert.Equal(RetiredSchema.Properties.Count, RetiredSchema.Properties.Distinct().Count());
        Assert.DoesNotContain(RetiredSchema.Properties, p => p.Alias is "internalName" or "heading");
    }

    [Fact]
    public void SchemaVersion_IsBumpedSoExistingInstallsRetire()
    {
        const string prefix = "starter-kit-site-builder-v";
        Assert.StartsWith(prefix, SiteBuilderAliases.SchemaVersion, StringComparison.Ordinal);
        Assert.True(int.Parse(SiteBuilderAliases.SchemaVersion[prefix.Length..], System.Globalization.CultureInfo.InvariantCulture) >= 10);
    }

    private static readonly MarketingMarkupRenderer Renderer = new(new FoundationMarkupRenderer(), new UmbfyLinkResolver());

    private static MarketingRenderModel<T> Model<T>(T content, string variant = "default") =>
        new(content, variant, string.Empty, "umbfy-component", InstanceId: "t1");

    [Fact]
    public void FieldsThatWereIgnored_NowRender()
    {
        string cards = Renderer.RenderCardGrid(Model(new CardGridContent("Cards", [new CardItem("A", Badge: "New")])));
        Assert.Contains("<span class=\"umbfy-badge\">New</span>", cards);

        string cta = Renderer.RenderCtaBanner(Model(new CtaBannerContent("Go", MediaUrl: "/media/cta.jpg", MediaAlt: "Team")));
        Assert.Contains("umbfy-cta-banner__media", cta);
        Assert.Contains("alt=\"Team\"", cta);

        string quotes = Renderer.RenderTestimonials(Model(new TestimonialsContent("Q",
            [new TestimonialItem("Great", "Ann", AvatarUrl: "/media/ann.jpg", Rating: 4)])));
        Assert.Contains("aria-label=\"Rated 4 out of 5\"", quotes);
        Assert.Contains("umbfy-testimonial__avatar", quotes);

        string pricing = Renderer.RenderPricing(Model(new PricingTableContent("P", [new PricingPlan("Pro", 10m, Description: "For teams")])));
        Assert.Contains("<p class=\"umbfy-pricing__desc\">For teams</p>", pricing);

        string icons = Renderer.RenderIconList(Model(new IconListContent("I", [new FeatureItem("Fast", Badge: "Beta")])));
        Assert.Contains("umbfy-badge\">Beta", icons);
    }

    [Fact]
    public void Gallery_FullSizeLinks_OnlyWhenSwitchedOn()
    {
        GalleryItem item = new("/media/full.jpg", "Boat", ThumbnailUrl: "/media/thumb.jpg");
        Assert.DoesNotContain("<a ", Renderer.RenderGallery(Model(new ImageGalleryContent("G", [item]))));
        string zoom = Renderer.RenderGallery(Model(new ImageGalleryContent("G", [item], EnableLightbox: true)));
        Assert.Contains("href=\"/media/full.jpg?width=1920\"", zoom); // 0.92: a large version, not the original
        // 0.92: the lightbox opens it over the page (no new tab); the plain link is the no-JavaScript fallback.
        Assert.Contains("data-umbfy-lightbox-item", zoom);
        Assert.DoesNotContain("target=\"_blank\"", zoom);
    }

    [Fact]
    public void Video_Poster_LoadsThePlayerOnlyOnPlay_AndIsEscaped()
    {
        string plain = Renderer.RenderVideo(Model(new VideoEmbedContent("Tour", ApprovedVideoProvider.YouTube, "https://www.youtube-nocookie.com/embed/abc")));
        Assert.DoesNotContain("srcdoc", plain);

        string poster = Renderer.RenderVideo(Model(new VideoEmbedContent("Tour \"x\"", ApprovedVideoProvider.YouTube,
            "https://www.youtube-nocookie.com/embed/abc?rel=0", PosterUrl: "/media/p.jpg\"><script>")));
        Assert.Contains("srcdoc=\"", poster);
        Assert.Contains("rel=0&amp;amp;autoplay=1", poster);
        Assert.DoesNotContain("<script>", poster);
    }

    [Fact]
    public void Carousel_IsKeyboardFocusable_VerticalTabs_DeclareOrientation()
    {
        TestimonialsContent quotes = new("Q", [new TestimonialItem("Great", "Ann")]);
        Assert.Contains("tabindex=\"0\"", Renderer.RenderTestimonials(Model(quotes, "carousel")));
        Assert.DoesNotContain("tabindex=\"0\" aria-label", Renderer.RenderTestimonials(Model(quotes, "grid")));

        TabsContent tabs = new("T", [new TabItem("One", "<p>1</p>"), new TabItem("Two", "<p>2</p>")]);
        Assert.Contains("aria-orientation=\"vertical\"", Renderer.RenderTabs(Model(tabs, "vertical")));
        Assert.DoesNotContain("aria-orientation", Renderer.RenderTabs(Model(tabs, "horizontal")));
    }

    [Fact]
    public void BlockValues_OnlyCountsValuesOfTheGivenElementType()
    {
        Guid item = Guid.Parse("11111111-1111-1111-1111-111111111111");
        Guid sub = Guid.Parse("22222222-2222-2222-2222-222222222222");
        string json = $$"""
            {"layout":{},"contentData":[
              {"contentTypeKey":"{{item}}","key":"a","values":[{"alias":"label","value":"Home"},{"alias":"description","value":""}]},
              {"contentTypeKey":"{{sub}}","key":"b","values":[{"alias":"description","value":"Shown"}]}
            ]}
            """;
        Assert.False(BlockValues.HasValue(json, item, "description"));
        Assert.True(BlockValues.HasValue(json, item, "label"));
        Assert.True(BlockValues.HasValue(json, sub, "description"));

        string nested = "{\"contentData\":[{\"contentTypeKey\":\"" + sub + "\",\"values\":[{\"alias\":\"children\",\"value\":" +
                        System.Text.Json.JsonSerializer.Serialize(json) + "}]}]}";
        Assert.False(BlockValues.HasValue(nested, item, "description"));

        string legacy = "{\"contentData\":[{\"contentTypeKey\":\"" + item + "\",\"description\":\"Old\"}]}";
        Assert.True(BlockValues.HasValue(legacy, item, "description"));
        Assert.True(BlockValues.HasValue("{not json", item, "description"));
    }
}
