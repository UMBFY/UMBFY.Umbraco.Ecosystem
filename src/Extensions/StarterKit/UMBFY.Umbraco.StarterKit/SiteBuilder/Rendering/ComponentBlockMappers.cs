using Microsoft.AspNetCore.Mvc.ViewComponents;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>Text Section block (<c>umbfyTextSection</c>).</summary>
public sealed class TextSectionBlockMapper : IUmbfyBlockMapper
{
    private readonly BlockMappingServices _services;
    private readonly AppearanceResolver _appearance;
    private readonly ITextSectionMarkupRenderer _markup;

    public TextSectionBlockMapper(BlockMappingServices services, AppearanceResolver appearance, ITextSectionMarkupRenderer markup)
    {
        _services = services;
        _appearance = appearance;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [ComponentSchemaAliases.TextSectionContent];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IComponentDescriptor? component = _services.Component(StarterKitConstants.TextSectionComponentId);
        BlockAppearance look = _services.Appearance.Map(component, context.Settings);
        if (look.Hidden)
        {
            return null;
        }

        IPublishedElement c = context.Content;
        HeadingValue heading = HeadingValue.Read(c, "heading");
        string body = RichText.Sanitize(PublishedValues.Html(c, "body"));
        string? intro = PublishedValues.Text(c, "introduction");
        UmbfyButtonGroup? buttons = _services.ButtonGroup(c);
        if (heading.Text.Length == 0 && body.Length == 0 && intro is null && buttons is null)
        {
            return null;
        }

        // 0.94: a style named by its display name maps to its id; unknown ids fall back to Standard.
        string variantId = TextSectionLayout.Normalize(look.VariantId);
        ComponentVariant variant = component?.SupportedVariants.FirstOrDefault(v => v.Id == variantId)
            ?? new ComponentVariant(variantId, variantId, string.Empty);
        ComponentAppearanceSettings defaults = component?.DefaultAppearance ?? ComponentAppearanceSettings.TextSectionDefaults;
        ResolvedAppearance resolved = _appearance.Resolve(context.Render.Theme.Tokens, component: defaults);
        string extra = TextSectionLayout.Classes(variant.Id);
        int headingLevel = heading.Level > 0 ? heading.Level : 2;

        TextSectionRenderModel model = new(
            new TextSectionContent(heading.Text, body, intro, buttons, Title: heading),
            new TextSectionSettings(variant.Id, defaults),
            variant,
            context.Render.Theme,
            resolved,
            ThemeScopeAttribute: context.Render.ThemeScope,
            CssClasses: BlockMappingServices.CssClasses("text-section", look, extra),
            InlineStyle: look.InlineStyle ?? string.Empty,
            AnchorId: look.AnchorId,
            HeadingLevel: headingLevel,
            HeadingStyle: BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.HeadingStyle, heading.Element, UmbfyTextStyle.HeadingElements),
            LeadStyle: BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements),
            Heading: heading,
            ShowIntro: BlockMappingServices.ShowIntro(c),
            Outro: _services.Outro(c));

        return new UmbfyBlockView(component, "TextSection", variant.Id, model, () => _markup.Render(model));
    }
}

/// <summary>Hero block (<c>umbfyHero</c>).</summary>
public sealed class HeroBlockMapper : IUmbfyBlockMapper
{
    private readonly BlockMappingServices _services;
    private readonly AppearanceResolver _appearance;
    private readonly IFoundationMarkupRenderer _markup;

    public HeroBlockMapper(BlockMappingServices services, AppearanceResolver appearance, IFoundationMarkupRenderer markup)
    {
        _services = services;
        _appearance = appearance;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [ComponentSchemaAliases.HeroContent];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IComponentDescriptor? component = _services.Component(StarterKitConstants.HeroComponentId);
        BlockAppearance look = _services.Appearance.Map(component, context.Settings);
        if (look.Hidden || component is null)
        {
            return null;
        }

        IPublishedElement c = context.Content;
        string? mediaAlt = PublishedValues.Text(c, "mediaAlt");
        UmbfyImage? image = _services.Media.Image(c, "media", mediaAlt);
        string? legacyMediaUrl = image?.Url ?? BlockAppearanceMapper.SafeUrl(PublishedValues.Text(c, "mediaUrl"));
        string? legacyVideoUrl = SafeHeroVideoUrl(PublishedValues.Text(c, "videoUrl"))
                                 ?? (IsVideoUrl(legacyMediaUrl) ? legacyMediaUrl : null);

        HeadingValue heading = HeadingValue.Read(c, "heading", "headingLevel", defaultElement: "h1", legacyEyebrowAlias: "eyebrow");
        int headingLevel = heading.Level > 0 ? heading.Level : HeadingLevel(PublishedValues.Text(c, "headingLevel"), 1);

        // A page has one h1: only the first slide of a Hero Slider keeps it (the size does not change).
        bool laterSlide = context.EmbeddedIndex > 0;
        if (laterSlide && headingLevel == 1)
        {
            headingLevel = 2;
        }

        string? descriptionHtml = RichText.Sanitize(PublishedValues.Html(c, "description"));
        if (string.IsNullOrEmpty(descriptionHtml))
        {
            // Legacy plain TextArea description.
            string? plain = PublishedValues.Text(c, "description");
            descriptionHtml = string.IsNullOrWhiteSpace(plain) ? null : System.Net.WebUtility.HtmlEncode(plain);
        }

        MediaSourceValue media = MediaSourceValue.Read(c, "mediaSource");
        if (media.Kind is MediaSourceKind.None)
        {
            media = MediaSourceValue.FromLegacy(
                legacyMediaUrl,
                image?.Alt ?? mediaAlt,
                legacyVideoUrl ?? PublishedValues.Text(c, "videoUrl"));
        }

        media = media.ResolveUrls(_services.Media, providerCover: !context.Render.AsksConsent);

        string? mediaUrl = media.Kind is MediaSourceKind.Image ? media.Url : media.PosterUrl;
        string? videoUrl = media.Kind is MediaSourceKind.Video ? media.Url : null;
        string? embedUrl = media.Kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo ? media.EmbedUrl : null;

        HeroContent content = new(
            Heading: heading.Text,
            Eyebrow: heading.Eyebrow,
            Description: descriptionHtml,
            SupportingText: PublishedValues.Text(c, "supportingText"),
            MediaUrl: mediaUrl,
            MediaAlt: media.Alt ?? image?.Alt ?? mediaAlt,
            VideoUrl: videoUrl,
            EmbedUrl: embedUrl,
            Buttons: _services.ButtonGroup(c, appearance: ButtonGroupAppearance.HeroDefaults),
            HeadingLevel: headingLevel,
            EyebrowPosition: heading.EyebrowPosition,
            EyebrowAlign: heading.EyebrowAlign,
            HeadingWeight: heading.Weight,
            HeadingLine: heading.EffectiveLine,
            HeadingLineWidth: heading.LineWidth,
            MediaKind: media.Kind,
            HeadingIsParagraph: heading.Element == "p",
            EmbedWaitsForConsent: context.Render.AsksConsent,
            MediaSize: media.Kind is not MediaSourceKind.Image ? null
                : media.MediaKey is { } mediaKey ? _services.Media.SizeForKey(mediaKey)
                : image is { Width: > 0, Height: > 0 } ? (image.Width.Value, image.Height.Value) : null);

        ComponentVariant variant = component.SupportedVariants.First(v => v.Id == look.VariantId);
        // Split with Form shows the embedded form (rendered into the "form" area); other styles ignore it.
        if (variant.Id == "split-form" && context.Area(SiteBuilderAliases.HeroForm) is { Length: > 0 } form)
        {
            content = content with { FormHtml = form };
        }

        bool centered = HeroComponent.CentersText(variant.Id);
        // Style › Text alignment wins over the variant's default (before 0.72 the hero ignored it).
        string? chosenAlign = look.Classes.FirstOrDefault(cls => cls is "umbfy-text-start" or "umbfy-text-center" or "umbfy-text-end")?["umbfy-text-".Length..];
        HeroSettings settings = new(
            variant.Id,
            component.DefaultAppearance,
            TextAlignment: chosenAlign ?? (centered ? "center" : "start"),
            MediaPosition: variant.Id == "split-right" ? "start" : "end",
            UseOverlay: variant.Id is "background" or "video",
            PrioritizeImage: !laterSlide);

        ResolvedAppearance resolved = _appearance.Resolve(context.Render.Theme.Tokens, component: component.DefaultAppearance);
        string defaultHeadingTag = heading.Element is "p" ? "p" : "h" + Math.Clamp(content.HeadingLevel, 1, 6);
        string? heightClass = HeroHeightClass(PublishedValues.Text(context.Settings, SiteBuilderAliases.HeroHeight));
        HeroRenderModel model = new(
            content,
            settings,
            variant,
            resolved,
            context.Render.ThemeScope,
            BlockMappingServices.CssClasses(
                "hero",
                look,
                content.HasForm ? "umbfy-hero--has-form" : content.HasMedia ? "umbfy-hero--has-media" : "umbfy-hero--text-only",
                heightClass ?? string.Empty),
            StylesheetUrl: null,
            InlineStyle: look.InlineStyle,
            AnchorId: look.AnchorId,
            HeadingStyle: BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.HeadingStyle, defaultHeadingTag, UmbfyTextStyle.HeadingElements),
            LeadStyle: BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements));

        return new UmbfyBlockView(component, component.ViewFolder, variant.Id, model, () => _markup.RenderHero(model));
    }

    /// <summary>Maps Layout › Height to a stable CSS class, or null when unset / unknown.</summary>
    internal static string? HeroHeightClass(string? stored) =>
        stored?.Trim().ToLowerInvariant() switch
        {
            "small" => "umbfy-hero--height-small",
            "medium" => "umbfy-hero--height-medium",
            "large" => "umbfy-hero--height-large",
            "viewport" => "umbfy-hero--height-viewport",
            _ => null,
        };

    internal static int HeadingLevel(string? value, int fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return fallback;
        }

        string digits = value.Trim().TrimStart('h', 'H');
        return int.TryParse(digits, out int level) ? Math.Clamp(level, 1, 6) : fallback;
    }

    /// <summary>Site-relative .mp4/.webm only — never arbitrary remote video hosts in the hero.</summary>
    internal static string? SafeHeroVideoUrl(string? value)
    {
        string? url = BlockAppearanceMapper.SafeUrl(value);
        return IsVideoUrl(url) ? url : null;
    }

    internal static bool IsVideoUrl(string? url) =>
        url is not null &&
        (url.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase) ||
         url.EndsWith(".webm", StringComparison.OrdinalIgnoreCase));
}

/// <summary>Hero Slider block (<c>umbfyHeroSlider</c>): frames the heroes the renderer already rendered as its slides.</summary>
public sealed class HeroSliderBlockMapper : IUmbfyBlockMapper
{
    private readonly BlockMappingServices _services;
    private readonly IFoundationMarkupRenderer _markup;

    public HeroSliderBlockMapper(BlockMappingServices services, IFoundationMarkupRenderer markup)
    {
        _services = services;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [ComponentSchemaAliases.HeroSliderContent];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IComponentDescriptor? component = _services.Component(StarterKitConstants.HeroSliderComponentId);
        BlockAppearance look = _services.Appearance.Map(component, context.Settings);
        string[] slides = context.Area(SiteBuilderAliases.HeroSliderSlides)
            .Split(EmbeddedBlocks.Separator, StringSplitOptions.RemoveEmptyEntries);
        if (look.Hidden || component is null || slides.Length == 0)
        {
            return null;
        }

        HeroSliderRenderModel model = new(
            slides,
            PublishedValues.Text(context.Content, SiteBuilderAliases.HeroSliderLabel),
            look.VariantId,
            context.Render.ThemeScope,
            BlockMappingServices.CssClasses("hero-slider", look),
            HeroSliderLayout.Autoplay(PublishedValues.Text(context.Settings, SiteBuilderAliases.HeroSliderAutoplay)),
            HeroSliderLayout.Controls(PublishedValues.Text(context.Settings, SiteBuilderAliases.HeroSliderControls)),
            look.AnchorId,
            HeroSliderLayout.HasThumbnails(look.VariantId) ? Previews(context, slides.Length) : null);

        return new UmbfyBlockView(component, component.ViewFolder, look.VariantId, model, () => _markup.RenderHeroSlider(model));
    }

    /// <summary>
    /// The thumbnails, in the order of the rendered slides (hidden slides are not rendered). Null when the two do not
    /// match, so a thumbnail never opens another slide than the one it shows; the slider then falls back to numbers.
    /// </summary>
    private IReadOnlyList<HeroSliderPreview>? Previews(UmbfyBlockContext context, int count)
    {
        if (PublishedValues.Raw(context.Content, SiteBuilderAliases.HeroSliderSlides) is not BlockListModel list)
        {
            return null;
        }

        HeroSliderPreview[] previews = [.. list
            .Where(slide => !PublishedValues.Bool(slide.Settings, SiteBuilderAliases.HideBlock))
            .Select(slide => new HeroSliderPreview(
                HeadingValue.Read(slide.Content, "heading", "headingLevel", defaultElement: "h1", legacyEyebrowAlias: "eyebrow").Text,
                PreviewImage(slide.Content, slide.Settings, !context.Render.AsksConsent)))];
        return previews.Length == count ? previews : null;
    }

    /// <summary>The slide's own picture or video poster, else its Background picture; null when it has none.</summary>
    private string? PreviewImage(IPublishedElement content, IPublishedElement? settings, bool providerCover)
    {
        MediaSourceValue media = MediaSourceValue.Read(content, "mediaSource").ResolveUrls(_services.Media, providerCover);
        string? own = (media.Kind is MediaSourceKind.Image ? media.Url : media.PosterUrl) ?? _services.Media.Image(content, "media")?.Url;

        BackgroundStyleValue? background = PublishedValues.Json<BackgroundStyleValue>(settings, "background");
        Guid? key = background?.Kind?.ToLowerInvariant() switch
        {
            BackgroundStyleValue.KindMedia => background.MediaKey,
            BackgroundStyleValue.KindVideo => background.PosterMediaKey,
            _ => null,
        };
        return BlockAppearanceMapper.SafeUrl(own) ?? (key is { } k ? BlockAppearanceMapper.SafeUrl(_services.Media.UrlForKey(k)) : null);
    }
}

/// <summary>
/// All SK-07 marketing sections. Each alias maps to the existing typed content model and markup renderer.
/// </summary>
public sealed class MarketingBlockMapper : IUmbfyBlockMapper
{
    private const int MaxItems = 24;

    private readonly BlockMappingServices _services;
    private readonly IMarketingMarkupRenderer _markup;
    private readonly SiteBuilder.Forms.IUmbfyFormTexts? _texts;
    private readonly IUmbfyEmbedPolicy _embeds;
    private readonly Instagram.IInstagramFeedService? _instagram;
    private readonly Instagram.IInstagramConnectionStore? _instagramConnections;

    public MarketingBlockMapper(
        BlockMappingServices services,
        IMarketingMarkupRenderer markup,
        SiteBuilder.Forms.IUmbfyFormTexts? texts = null,
        IUmbfyEmbedPolicy? embeds = null,
        Licensing.IUmbfyRequestEntitlements? entitlements = null,
        Instagram.IInstagramFeedService? instagram = null,
        Instagram.IInstagramConnectionStore? instagramConnections = null,
        IOptions<StarterKitOptions>? options = null,
        Seo.IUmbfySitemap? sitemap = null,
        Microsoft.AspNetCore.Http.IHttpContextAccessor? http = null,
        IViewComponentDescriptorCollectionProvider? viewComponents = null)
    {
        _htmlEmbed = options?.Value.HtmlEmbed ?? new StarterKitHtmlEmbedOptions();
        _sitemap = sitemap;
        _http = http;
        _viewComponents = viewComponents;
        _services = services;
        _markup = markup;
        _texts = texts;
        _embeds = embeds ?? UmbfyEmbedPolicy.Defaults;
        _entitlements = entitlements;
        _instagram = instagram;
        _instagramConnections = instagramConnections;
    }

    private readonly Licensing.IUmbfyRequestEntitlements? _entitlements;

    private readonly StarterKitHtmlEmbedOptions _htmlEmbed;

    private readonly Seo.IUmbfySitemap? _sitemap;

    private readonly Microsoft.AspNetCore.Http.IHttpContextAccessor? _http;
    private readonly IViewComponentDescriptorCollectionProvider? _viewComponents;

    public IReadOnlyCollection<string> ContentTypeAliases { get; } =
    [
        ComponentSchemaAliases.FeatureGridContent,
        ComponentSchemaAliases.CardGridContent,
        ComponentSchemaAliases.ContentMediaContent,
        ComponentSchemaAliases.CtaBannerContent,
        ComponentSchemaAliases.FaqContent,
        ComponentSchemaAliases.TestimonialsContent,
        ComponentSchemaAliases.StatisticsContent,
        ComponentSchemaAliases.LogoCloudContent,
        ComponentSchemaAliases.PricingContent,
        ComponentSchemaAliases.ImageGalleryContent,
        ComponentSchemaAliases.InstagramFeedContent,
        ComponentSchemaAliases.IconListContent,
        ComponentSchemaAliases.RelatedContent,
        ComponentSchemaAliases.VideoEmbedContent,
        ComponentSchemaAliases.TabsContent,
        ComponentSchemaAliases.TeamContent,
        ComponentSchemaAliases.ProcessContent,
        ComponentSchemaAliases.CountdownContent,
        ComponentSchemaAliases.MapContent,
        ComponentSchemaAliases.InqivoFormContent,
        ComponentSchemaAliases.EmbedContent,
        ComponentSchemaAliases.HtmlEmbedContent,
        ComponentSchemaAliases.SiteMapContent,
        ComponentSchemaAliases.CodeContent,
        ComponentSchemaAliases.ScheduleContent,
        ComponentSchemaAliases.CaseStudyContent,
    ];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IPublishedElement c = context.Content;
        HeadingValue heading = HeadingValue.Read(c, "heading", legacyEyebrowAlias: "eyebrow");
        int headingLevel = heading.Level > 0 ? heading.Level : 2;
        string? eyebrow = heading.Eyebrow;
        return context.ContentTypeAlias switch
        {
            ComponentSchemaAliases.FeatureGridContent => Build(context, StarterKitConstants.FeatureGridComponentId, "feature-grid",
                () =>
                {
                    int columns = BlockMappingServices.Columns(PublishedValues.Int(c, "columns"));
                    int desktop = BlockMappingServices.DesktopColumns(context.Settings, columns);
                    return new FeatureGridContent(
                        heading.Text,
                        FeatureItems(c, desktop),
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        _services.ButtonGroup(c),
                        HeadingLevel: headingLevel,
                        Columns: columns,
                        DesktopColumns: desktop);
                },
                content => content.Items.Count > 0 || content.Heading.Length > 0,
                _markup.RenderFeatureGrid),

            ComponentSchemaAliases.CardGridContent => Build(context, StarterKitConstants.CardGridComponentId, "card-grid",
                () => new CardGridContent(
                    heading.Text,
                    CardItems(c, BlockMappingServices.DesktopColumns(context.Settings, BlockMappingServices.Columns(PublishedValues.Int(c, "columns")))),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    _services.ButtonGroup(c),
                    HeadingLevel: headingLevel,
                    Columns: BlockMappingServices.Columns(PublishedValues.Int(c, "columns"))),
                content => content.Items.Count > 0,
                _markup.RenderCardGrid),

            ComponentSchemaAliases.ContentMediaContent => Build(context, StarterKitConstants.ContentMediaComponentId, "content-media",
                () =>
                {
                    string? alt = PublishedValues.Text(c, "mediaAlt");
                    UmbfyImage? image = _services.Media.Image(c, "media", alt);

                    // 0.83: an optional video (file, YouTube or Vimeo) in the media's place; an image picked there
                    // stands in for an empty Image field.
                    MediaSourceValue picked = MediaSourceValue.Read(c, SiteBuilderAliases.ContentMediaVideo);
                    MediaSourceValue video = picked.ResolveUrls(_services.Media, providerCover: !context.Render.AsksConsent);
                    string? mediaUrl = image?.Url ?? (video.Kind is MediaSourceKind.Image ? video.Url : null);

                    // Poster: the video's own, else the Image, else the YouTube / Vimeo cover.
                    string? ownPoster = picked.PosterKey is not null || picked.PosterUrl is not null ? video.PosterUrl : null;
                    return new ContentMediaContent(
                        heading.Text,
                        eyebrow,
                        RichText.Sanitize(PublishedValues.Html(c, "body")),
                        mediaUrl,
                        image?.Alt ?? alt ?? video.Alt,
                        _services.ButtonGroup(c),
                        HeadingLevel: headingLevel,
                        VideoKind: video.Kind is MediaSourceKind.Image ? MediaSourceKind.None : video.Kind,
                        VideoUrl: video.Kind is MediaSourceKind.Video ? video.Url : null,
                        EmbedUrl: video.Kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo ? video.EmbedUrl : null,
                        PosterUrl: video.Kind is MediaSourceKind.Image ? null : ownPoster ?? mediaUrl ?? video.ThumbnailUrl,
                        WaitsForConsent: context.Render.AsksConsent);
                },
                content => content.Heading.Length > 0 || !string.IsNullOrEmpty(content.RichTextHtml) || content.HasMedia,
                _markup.RenderContentMedia),

            ComponentSchemaAliases.CtaBannerContent => Build(context, StarterKitConstants.CtaBannerComponentId, "cta-banner",
                () =>
                {
                    string? alt = PublishedValues.Text(c, "mediaAlt");
                    UmbfyImage? image = _services.Media.Image(c, "media", alt);
                    return new CtaBannerContent(
                        heading.Text,
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        image?.Url,
                        image?.Alt ?? alt,
                        _services.ButtonGroup(c, appearance: ButtonGroupAppearance.CtaDefaults),
                        HeadingLevel: headingLevel);
                },
                content => content.Heading.Length > 0 || !string.IsNullOrWhiteSpace(content.Description) || content.Buttons is { Buttons.Count: > 0 },
                _markup.RenderCtaBanner),

            ComponentSchemaAliases.FaqContent => Build(context, StarterKitConstants.FaqAccordionComponentId, "faq",
                () => new FaqAccordionContent(
                    heading.Text,
                    FaqItems(c),
                    PublishedValues.Text(c, "introduction"),
                    PublishedValues.Bool(c, "allowMultipleOpen", defaultValue: true),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    StructuredData: PublishedValues.Bool(c, "faqStructuredData")),
                content => content.Items.Count > 0,
                _markup.RenderFaq),

            ComponentSchemaAliases.TestimonialsContent => Build(context, StarterKitConstants.TestimonialsComponentId, "testimonials",
                () => new TestimonialsContent(
                    heading.Text,
                    TestimonialItems(c, BlockMappingServices.DesktopColumns(context.Settings, 3)),
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel),
                content => content.Items.Count > 0,
                _markup.RenderTestimonials),

            ComponentSchemaAliases.StatisticsContent => Build(context, StarterKitConstants.StatisticsComponentId, "statistics",
                () => new StatisticsContent(
                    heading.Text,
                    StatisticItems(c, BlockMappingServices.DesktopColumns(context.Settings, 4)),
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    CountUp: PublishedValues.Bool(context.Settings, "countUp")),
                content => content.Items.Count > 0,
                _markup.RenderStatistics),

            ComponentSchemaAliases.LogoCloudContent => Build(context, StarterKitConstants.LogoCloudComponentId, "logo-cloud",
                () => new LogoCloudContent(
                    heading.Text,
                    LogoItems(c),
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    LogoColour: LogoCloudLayout.Colour(PublishedValues.Text(context.Settings, "logoColour")),
                    LogoSize: LogoCloudLayout.Size(PublishedValues.Text(context.Settings, "logoSize"))),
                content => content.Items.Count > 0,
                _markup.RenderLogoCloud),

            ComponentSchemaAliases.PricingContent => Build(context, StarterKitConstants.PricingTableComponentId, "pricing",
                () => new PricingTableContent(
                    heading.Text,
                    PricingPlans(c, BlockMappingServices.DesktopColumns(context.Settings, 3)),
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    Billing: new PricingBilling(
                        PublishedValues.Text(c, "monthlyLabel") ?? VisitorTexts.Current[FormTexts.Monthly],
                        PublishedValues.Text(c, "yearlyLabel") ?? VisitorTexts.Current[FormTexts.Yearly],
                        PublishedValues.Text(c, "yearlyNote"),
                        PublishedValues.Bool(c, "startOnYearly"))),
                content => content.Plans.Count > 0,
                _markup.RenderPricing),

            ComponentSchemaAliases.ImageGalleryContent => Build(context, StarterKitConstants.ImageGalleryComponentId, "image-gallery",
                () => new ImageGalleryContent(
                    heading.Text,
                    GalleryItems(c),
                    PublishedValues.Text(c, "description"),
                    PublishedValues.Bool(c, "enableLightbox"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    ImageShape: PublishedValues.Text(context.Settings, "imageShape") ?? "auto"),
                content => content.Items.Count > 0,
                _markup.RenderGallery),

            ComponentSchemaAliases.InstagramFeedContent => Build(context, StarterKitConstants.InstagramFeedComponentId, "instagram-feed",
                () => MapInstagramFeed(c, context, heading.Text, headingLevel),
                // Like every other block: nothing to show (no synced posts, no curated URLs, no Follow link) hides it.
                content => content.Items?.Any(i => content.ShowReels || !i.IsReel) == true || content.ManualPostUrls is { Count: > 0 } ||
                    (content.ShowFollowButton && !string.IsNullOrWhiteSpace(content.InstagramUsername?.Trim().TrimStart('@'))),
                _markup.RenderInstagramFeed),

            ComponentSchemaAliases.IconListContent => Build(context, StarterKitConstants.IconListComponentId, "icon-list",
                () => new IconListContent(
                    heading.Text,
                    FeatureItems(c),
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    IconStyle: PublishedValues.Text(context.Settings, "iconStyle") ?? "plain",
                    Columns: BlockMappingServices.DesktopColumns(context.Settings, 3)),
                content => content.Items.Count > 0,
                _markup.RenderIconList),

            ComponentSchemaAliases.RelatedContent => Build(context, StarterKitConstants.RelatedContentComponentId, "related-content",
                () =>
                {
                    int max = Math.Clamp(PublishedValues.Int(c, "maxItems") ?? 6, 1, MaxItems);
                    return new RelatedContentSection(
                        heading.Text,
                        RelatedItems(c, max, PageListingLayout.Sort(PublishedValues.Text(c, "sortOrder")), context.Render.CurrentPage?.Key),
                        PublishedValues.Text(c, "description"),
                        max,
                        HeadingLevel: headingLevel,
                        Buttons: _services.ButtonGroup(c),
                        HideImages: PublishedValues.Bool(c, "hideImages"),
                        HideDates: PublishedValues.Bool(c, "hideDates"),
                        HideExcerpts: PublishedValues.Bool(c, "hideExcerpts"),
                        Columns: BlockMappingServices.DesktopColumns(context.Settings, 3));
                },
                content => content.Items.Count > 0,
                _markup.RenderRelated),

            ComponentSchemaAliases.VideoEmbedContent => Build(context, StarterKitConstants.VideoEmbedComponentId, "video-embed",
                () =>
                {
                    // 0.92: "sourceUrl" uses the Video Source editor (a file from Media, YouTube or Vimeo); a link typed
                    // before 0.92 is still read as text.
                    MediaSourceValue video = MediaSourceValue.Read(c, "sourceUrl").ResolveUrls(_services.Media, providerCover: !context.Render.AsksConsent);
                    bool embed = video.Kind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo && !string.IsNullOrWhiteSpace(video.EmbedUrl);
                    bool file = video.Kind is MediaSourceKind.Video && MediaSourceValue.IsVideoFile(video.Url);
                    return new VideoEmbedContent(
                        heading.Text,
                        embed ? (video.Kind is MediaSourceKind.Vimeo ? ApprovedVideoProvider.Vimeo : ApprovedVideoProvider.YouTube) : ApprovedVideoProvider.None,
                        embed ? video.EmbedUrl : null,
                        // The block's Poster, else the source's own (for YouTube / Vimeo: the provider's cover image).
                        _services.Media.Image(c, "poster")?.Url ?? video.PosterUrl,
                        PublishedValues.Text(c, "caption"),
                        MarketingMarkupRenderer.SafeAspectRatio(PublishedValues.Text(c, "aspectRatio")),
                        HeadingLevel: headingLevel,
                        VideoUrl: file ? video.Url : null,
                        Description: PublishedValues.Text(c, "description"),
                        Buttons: _services.ButtonGroup(c),
                        Title: video.Alt,
                        WaitsForConsent: context.Render.AsksConsent);
                },
                content => content.HasVideo || context.Render.IsPreview,
                _markup.RenderVideo),

            ComponentSchemaAliases.TabsContent => Build(context, StarterKitConstants.TabsComponentId, "tabs",
                () => new TabsContent(
                    heading.Text,
                    TabItems(c),
                    Math.Max(0, (PublishedValues.Int(c, "defaultActiveIndex") ?? 1) - 1),
                    HeadingLevel: headingLevel,
                    Description: PublishedValues.Text(c, "description")),
                content => content.Items.Count > 0,
                _markup.RenderTabs),

            ComponentSchemaAliases.TeamContent => Build(context, StarterKitConstants.TeamComponentId, "team",
                () => new TeamContent(
                    heading.Text,
                    TeamMembers(c, BlockMappingServices.DesktopColumns(context.Settings, BlockMappingServices.Columns(PublishedValues.Int(c, "columns")))),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Columns: BlockMappingServices.Columns(PublishedValues.Int(c, "columns")),
                    Buttons: _services.ButtonGroup(c),
                    PhotoShape: PublishedValues.Text(context.Settings, "photoShape") ?? "square"),
                content => content.Members.Count > 0,
                _markup.RenderTeam),

            ComponentSchemaAliases.ProcessContent => Build(context, StarterKitConstants.ProcessComponentId, "process",
                () => new ProcessContent(
                    heading.Text,
                    StepItems(c),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c)),
                content => content.Steps.Count > 0,
                _markup.RenderProcess),

            ComponentSchemaAliases.CountdownContent => Build(context, StarterKitConstants.CountdownComponentId, "countdown",
                () =>
                {
                    DateTimeOffset target = CountdownTarget(c);
                    return new CountdownContent(
                        heading.Text,
                        target,
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        PublishedValues.Text(c, "expiredMessage"),
                        PublishedValues.Text(c, "daysLabel") ?? VisitorTexts.Current[FormTexts.CountdownDays],
                        PublishedValues.Text(c, "hoursLabel") ?? VisitorTexts.Current[FormTexts.CountdownHours],
                        PublishedValues.Text(c, "minutesLabel") ?? VisitorTexts.Current[FormTexts.CountdownMinutes],
                        PublishedValues.Text(c, "secondsLabel") ?? VisitorTexts.Current[FormTexts.CountdownSeconds],
                        HeadingLevel: headingLevel,
                        Buttons: _services.ButtonGroup(c),
                        Units: CountdownLayout.Units(PublishedValues.Text(c, "units")),
                        WhenEnded: CountdownLayout.WhenEnded(PublishedValues.Text(c, "whenEnded")));
                },
                // "Hide the block" once the target has passed (the script hides it at the moment it ends).
                content => (content.Heading.Length > 0 || content.TargetUtc > DateTimeOffset.MinValue) &&
                           !(content.WhenEnded == "hide" && content.TargetUtc > DateTimeOffset.MinValue && content.TargetUtc <= DateTimeOffset.UtcNow),
                _markup.RenderCountdown),

            ComponentSchemaAliases.InqivoFormContent => MapInqivoForm(context, heading, headingLevel),

            ComponentSchemaAliases.MapContent => Build(context, StarterKitConstants.MapComponentId, "map",
                () => new MapContent(
                    heading.Text,
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    PublishedValues.Text(c, "locationName"),
                    Lines(PublishedValues.Text(c, "address")),
                    MapLayout.ParsePoint(PublishedValues.Text(c, "coordinates")),
                    PublishedValues.Text(c, "phone"),
                    PublishedValues.Text(c, "email"),
                    Lines(PublishedValues.Text(c, "openingHours")),
                    PublishedValues.Bool(c, "showDirections", defaultValue: true),
                    MapLayout.Provider(PublishedValues.Text(context.Settings, "mapProvider")),
                    MapLayout.Zoom(PublishedValues.Text(context.Settings, "mapZoom")),
                    MapLayout.Height(PublishedValues.Text(context.Settings, "mapHeight")),
                    MapLayout.Load(PublishedValues.Text(context.Settings, "mapLoad")),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c),
                    Texts: MapTexts(),
                    Language: context.Render.Culture ?? System.Globalization.CultureInfo.CurrentUICulture.Name),
                // Something to show: a heading, a place on the map or details.
                content => content.Heading.Length > 0 || content.Point is not null || content.HasDetails,
                _markup.RenderMap),

            ComponentSchemaAliases.EmbedContent => Build(context, StarterKitConstants.EmbedComponentId, "embed",
                () =>
                {
                    EmbedSource source = _embeds.Evaluate(PublishedValues.Text(c, "embed"));
                    SiteBuilder.Forms.FormTexts t = _texts?.For() ?? SiteBuilder.Forms.FormTexts.Default;
                    return new EmbedContent(
                        heading.Text,
                        source,
                        PublishedValues.Text(c, "frameTitle") ?? (heading.Text.Length > 0 ? heading.Text : VisitorTexts.Current.Format(FormTexts.EmbedFrom, source.Host)),
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        EmbedLayout.Size(PublishedValues.Text(context.Settings, "embedSize")),
                        EmbedLayout.Load(PublishedValues.Text(context.Settings, "embedLoad")),
                        headingLevel,
                        _services.ButtonGroup(c),
                        new EmbedTexts(t[SiteBuilder.Forms.FormTexts.EmbedShow], t[SiteBuilder.Forms.FormTexts.EmbedNotice], t[SiteBuilder.Forms.FormTexts.EmbedOpen]),
                        context.Render.IsPreview);
                },
                // A host that is not approved is never shown to visitors (editors see why in preview).
                content => content.Source.Allowed || content.Preview,
                _markup.RenderEmbed),

            ComponentSchemaAliases.HtmlEmbedContent => Build(context, StarterKitConstants.HtmlEmbedComponentId, "html-embed",
                () =>
                {
                    string? html = PublishedValues.Text(c, "html")?.Trim();
                    SiteBuilder.Forms.FormTexts t = _texts?.For() ?? SiteBuilder.Forms.FormTexts.Default;
                    string? blocked = !_htmlEmbed.Enabled
                        ? "HTML Embed is turned off for this installation (UMBFY:StarterKit:HtmlEmbed:Enabled)."
                        : html is { Length: > 0 } && html.Length > _htmlEmbed.MaxLength
                            ? "The code is longer than " + _htmlEmbed.MaxLength + " characters."
                            : null;
                    return new HtmlEmbedContent(
                        heading.Text,
                        blocked is null ? html : null,
                        PublishedValues.Text(c, "frameTitle") ?? (heading.Text.Length > 0 ? heading.Text : VisitorTexts.Current[FormTexts.EmbedWidget]),
                        HtmlEmbedLayout.Hosts(html),
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        HtmlEmbedLayout.Size(PublishedValues.Text(context.Settings, "embedSize")),
                        EmbedLayout.Load(PublishedValues.Text(context.Settings, "embedLoad")),
                        headingLevel,
                        _services.ButtonGroup(c),
                        new EmbedTexts(t[SiteBuilder.Forms.FormTexts.EmbedShow], t[SiteBuilder.Forms.FormTexts.EmbedNotice], t[SiteBuilder.Forms.FormTexts.EmbedOpen]),
                        context.Render.IsPreview,
                        blocked);
                },
                // No code, too long, or turned off: never shown to visitors (editors see why in preview).
                content => content.Html is { Length: > 0 } || content.Preview,
                _markup.RenderHtmlEmbed),

            ComponentSchemaAliases.SiteMapContent => Build(context, StarterKitConstants.SiteMapComponentId, "site-map",
                () => new SiteMapContent(
                    heading.Text,
                    SiteMapPages(c, context),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    PublishedValues.Bool(c, "showDescriptions"),
                    headingLevel,
                    _services.ButtonGroup(c),
                    context.Render.IsPreview),
                // Nothing to list: hidden live, a note in preview.
                content => content.Pages.Count > 0 || content.Preview,
                _markup.RenderSiteMap),

            ComponentSchemaAliases.CodeContent => Build(context, StarterKitConstants.CodeComponentId, "code",
                () =>
                {
                    SiteBuilder.Forms.FormTexts t = _texts?.For() ?? SiteBuilder.Forms.FormTexts.Default;
                    return new CodeContent(
                        heading.Text,
                        CodeLayout.Lines(PublishedValues.Text(c, "code")),
                        CodeLayout.Language(PublishedValues.Text(c, "language")),
                        eyebrow,
                        PublishedValues.Text(c, "description"),
                        PublishedValues.Text(c, "fileName"),
                        PublishedValues.Bool(c, "lineNumbers"),
                        PublishedValues.Bool(context.Settings, "wrapLines"),
                        headingLevel,
                        _services.ButtonGroup(c),
                        new CodeTexts(t[SiteBuilder.Forms.FormTexts.CodeCopy], t[SiteBuilder.Forms.FormTexts.CodeCopied]));
                },
                content => content.Lines.Count > 0,
                _markup.RenderCode),

            ComponentSchemaAliases.ScheduleContent => Build(context, StarterKitConstants.ScheduleComponentId, "schedule",
                () => new ScheduleContent(
                    heading.Text,
                    ScheduleSessions(c),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Buttons: _services.ButtonGroup(c)),
                content => content.Sessions.Count > 0,
                _markup.RenderSchedule),

            ComponentSchemaAliases.CaseStudyContent => Build(context, StarterKitConstants.CaseStudyComponentId, "case-study",
                () => new CaseStudyContent(
                    heading.Text,
                    CaseStudyItems(c, BlockMappingServices.DesktopColumns(context.Settings, BlockMappingServices.Columns(PublishedValues.Int(c, "columns")))),
                    eyebrow,
                    PublishedValues.Text(c, "description"),
                    HeadingLevel: headingLevel,
                    Columns: BlockMappingServices.Columns(PublishedValues.Int(c, "columns")),
                    Buttons: _services.ButtonGroup(c)),
                content => content.Items.Count > 0,
                _markup.RenderCaseStudy),

            _ => null,
        };
    }

    /// <summary>The map's visitor texts in the page's language (Translation › Umbfy.Forms), English by default.</summary>
    private MapTexts MapTexts()
    {
        SiteBuilder.Forms.FormTexts t = _texts?.For() ?? SiteBuilder.Forms.FormTexts.Default;
        return new MapTexts(
            t[SiteBuilder.Forms.FormTexts.MapShow],
            t[SiteBuilder.Forms.FormTexts.MapNotice],
            t[SiteBuilder.Forms.FormTexts.MapOpenIn],
            t[SiteBuilder.Forms.FormTexts.MapDirections],
            t[SiteBuilder.Forms.FormTexts.MapOpeningHours]);
    }

    /// <summary>Non-empty, trimmed lines of a multi-line field (at most 12).</summary>
    private static IReadOnlyList<string> Lines(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).Take(12).ToArray();

    /// <summary>
    /// The Site Map block's pages: below the chosen start page (default the website's Home), as deep as the block
    /// asks, with the rules of <c>/sitemap.xml</c> and each page's "Hide From Site Map Page" switch.
    /// </summary>
    private IReadOnlyList<SiteMapLink> SiteMapPages(IPublishedElement block, UmbfyBlockContext context)
    {
        if (_sitemap is null || context.Render.CurrentPage is not { } current)
        {
            return [];
        }

        // An explicit Start Page is listed itself, with the pages below it. Without that an editor who picks
        // a page with no sub-pages — most pages — gets an empty block and nothing to tell them why. The
        // default start is the home page, which stays unlisted: a link to the page the visitor came from.
        IPublishedContent? chosen = PublishedValues.Content(block, "startPage");
        IPublishedContent start = chosen ?? UmbfySiteSettingsService.HomeOf(current);
        Site.UmbfySiteContext? site = _http?.HttpContext?.Items[UmbfyHtmlHelperExtensions.SiteContextKey] as Site.UmbfySiteContext;
        IReadOnlyList<Seo.UmbfySitemapPage> pages = _sitemap.Pages(
            start,
            new Seo.UmbfySitemapScope(
                Seo.UmbfySitemapKind.Html,
                _entitlements?.Current ?? Licensing.UmbfyEntitlements.Development,
                site?.Settings.NotFoundPage?.Key,
                MaxDepth: SiteMapLayout.Depth(PublishedValues.Text(block, "depth")),
                IncludeRoot: chosen is not null,
                Cacheable: !context.Render.IsPreview,
                ChosenBranch: chosen is not null));
        return pages.Select(Link).ToArray();

        static SiteMapLink Link(Seo.UmbfySitemapPage page) =>
            new(page.Title, page.Url, page.Description, page.Children.Select(Link).ToArray());
    }

    private UmbfyBlockView? MapInqivoForm(UmbfyBlockContext context, HeadingValue heading, int headingLevel)
    {
        if (!InqivoFormIntegration.IsAvailable(_viewComponents) ||
            context.Render.CurrentPage is null ||
            context.BlockKey == Guid.Empty ||
            !Guid.TryParseExact(PublishedValues.Text(context.Content, ComponentSchemaAliases.InqivoFormProperty), "D", out Guid formId) ||
            formId == Guid.Empty)
        {
            return null;
        }

        return Build(context, StarterKitConstants.InqivoFormComponentId, "inqivo-form",
            () => new InqivoFormContent(formId, InqivoFormIntegration.Instance(context.BlockKey),
                heading.Text, heading.Eyebrow, PublishedValues.Text(context.Content, "description"),
                headingLevel, context.Render.IsPreview),
            _ => true,
            _ => string.Empty) is { } view ? view with { ViewFolder = "InqivoForm" } : null;
    }

    private UmbfyBlockView? Build<TContent>(
        UmbfyBlockContext context,
        string componentId,
        string kind,
        Func<TContent> content,
        Func<TContent, bool> hasContent,
        Func<MarketingRenderModel<TContent>, string> fallback)
    {
        IComponentDescriptor? component = _services.Component(componentId);
        BlockAppearance look = _services.Appearance.Map(component, context.Settings);
        if (look.Hidden)
        {
            return null;
        }

        TContent mapped = content();
        if (!hasContent(mapped))
        {
            return null;
        }

        HeadingValue heading = HeadingValue.Read(context.Content, "heading", legacyEyebrowAlias: "eyebrow");
        MarketingRenderModel<TContent> model = new(
            mapped,
            look.VariantId,
            context.Render.ThemeScope,
            BlockMappingServices.CssClasses(kind, look),
            StylesheetUrl: null,
            Rtl: context.Render.Rtl,
            InlineStyle: look.InlineStyle,
            AnchorId: look.AnchorId,
            InstanceId: context.InstanceId,
            HeadingStyle: BlockMappingServices.TextStyle(
                context.Settings,
                SiteBuilderAliases.HeadingStyle,
                heading.Element,
                UmbfyTextStyle.HeadingElements),
            LeadStyle: BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements),
            Heading: heading,
            ShowIntro: BlockMappingServices.ShowIntro(context.Content),
            Outro: _services.Outro(context.Content));

        string folder = component?.ViewFolder ?? kind;
        return new UmbfyBlockView(component, folder, look.VariantId, model, () => fallback(model));
    }

    private IReadOnlyList<FeatureItem> FeatureItems(IPublishedElement c, int columns = 3)
    {
        List<FeatureItem> items = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? title = PublishedValues.Text(item, "title");
            if (title is null)
            {
                continue;
            }

            string? icon = PublishedValues.Text(item, "iconKey");
            items.Add(new FeatureItem(
                title,
                PublishedValues.Text(item, "description"),
                MarketingValidation.IsSafeIconKey(icon) ? icon : null,
                BlockMappingServices.ItemLink(item),
                PublishedValues.Text(item, "badge"),
                order++,
                Appearance: _services.CardAppearance(settings, columns)));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<FeatureItem>(c, "itemsJson");
    }

    private IReadOnlyList<CardItem> CardItems(IPublishedElement c, int columns)
    {
        List<CardItem> items = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? title = PublishedValues.Text(item, "title");
            if (title is null)
            {
                continue;
            }

            UmbfyImage? image = _services.Media.Image(item, "image");
            string? icon = PublishedValues.Text(item, "iconKey");
            UmbfyButtonGroup? buttons = _services.ButtonGroup(item);
            items.Add(new CardItem(
                title,
                PublishedValues.Text(item, "description"),
                PublishedValues.Text(item, "eyebrow"),
                PublishedValues.Text(item, "badge"),
                image?.Url,
                image?.Alt,
                BlockMappingServices.ItemLink(item),
                buttons is { Buttons.Count: > 0 } ? buttons : null,
                SortOrder: order++,
                IconKey: MarketingValidation.IsSafeIconKey(icon) ? icon : null,
                Appearance: _services.CardAppearance(settings, columns)));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<CardItem>(c, "itemsJson");
    }

    private static IReadOnlyList<FaqItem> FaqItems(IPublishedElement c)
    {
        List<FaqItem> items = [];
        int order = 0;
        foreach (IPublishedElement item in PublishedValues.Elements(c, "items").Take(50))
        {
            string? question = PublishedValues.Text(item, "question");
            if (question is null)
            {
                continue;
            }

            items.Add(new FaqItem(
                question,
                RichText.Sanitize(PublishedValues.Html(item, "answer")),
                BlockAppearanceMapper.SanitizeAnchor(PublishedValues.Text(item, "anchorId")),
                PublishedValues.Bool(item, "initiallyOpen"),
                order++,
                PublishedValues.Text(item, "iconKey")));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<FaqItem>(c, "itemsJson");
    }

    private IReadOnlyList<TestimonialItem> TestimonialItems(IPublishedElement c, int columns = 3)
    {
        List<TestimonialItem> items = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? quote = PublishedValues.Text(item, "quote");
            string? author = PublishedValues.Text(item, "authorName");
            if (quote is null || author is null)
            {
                continue;
            }

            int? rating = PublishedValues.Int(item, "rating");
            items.Add(new TestimonialItem(
                quote,
                author,
                PublishedValues.Text(item, "role"),
                PublishedValues.Text(item, "organization"),
                _services.Media.Image(item, "avatar")?.Url,
                _services.Media.Image(item, "logo")?.Url,
                Rating: rating is >= 1 and <= 5 ? rating : null,
                SortOrder: order++,
                Appearance: _services.CardAppearance(settings, columns)));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<TestimonialItem>(c, "itemsJson");
    }

    private IReadOnlyList<StatisticItem> StatisticItems(IPublishedElement c, int columns = 4)
    {
        List<StatisticItem> items = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? label = PublishedValues.Text(item, "label");
            decimal? value = PublishedValues.Decimal(item, "value");
            string? display = PublishedValues.Text(item, "displayText");
            if (label is null || (value is null && display is null))
            {
                continue;
            }

            string? icon = PublishedValues.Text(item, "iconKey");
            items.Add(new StatisticItem(
                value ?? 0,
                label,
                PublishedValues.Text(item, "prefix"),
                PublishedValues.Text(item, "suffix"),
                PublishedValues.Text(item, "description"),
                MarketingValidation.IsSafeIconKey(icon) ? icon : null,
                DisplayText: display,
                SortOrder: order++,
                Appearance: _services.CardAppearance(settings, columns)));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<StatisticItem>(c, "itemsJson");
    }

    private IReadOnlyList<LogoItem> LogoItems(IPublishedElement c)
    {
        List<LogoItem> items = [];
        int order = 0;
        foreach (IPublishedElement item in PublishedValues.Elements(c, "items").Take(MaxItems))
        {
            string? alt = PublishedValues.Text(item, "altText");
            UmbfyImage? logo = _services.Media.Image(item, "logo", alt);
            string? brand = PublishedValues.Text(item, "brandName") ?? logo?.Alt;
            if (brand is null && logo is null)
            {
                continue;
            }

            items.Add(new LogoItem(
                brand ?? string.Empty,
                logo?.Url,
                alt ?? brand,
                BlockMappingServices.ItemLink(item),
                order++,
                logo?.Width,
                logo?.Height));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<LogoItem>(c, "itemsJson");
    }

    private IReadOnlyList<PricingPlan> PricingPlans(IPublishedElement c, int columns = 3)
    {
        List<PricingPlan> plans = [];
        int order = 0;
        foreach ((IPublishedElement plan, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "plans").Take(8))
        {
            string? name = PublishedValues.Text(plan, "name");
            if (name is null)
            {
                continue;
            }

            string currency = PublishedValues.Text(plan, "currencyCode")?.ToUpperInvariant() ?? "USD";
            plans.Add(new PricingPlan(
                name,
                PublishedValues.Decimal(plan, "price"),
                MarketingValidation.IsIsoCurrency(currency) ? currency : "USD",
                PublishedValues.Text(plan, "billingPeriod"),
                PublishedValues.Text(plan, "description"),
                PublishedValues.Text(plan, "displayPriceText"),
                PublishedValues.Bool(plan, "highlighted"),
                PublishedValues.Text(plan, "badge"),
                PricingFeatures(plan),
                _services.ButtonGroup(plan, appearance: ButtonGroupAppearance.CtaDefaults),
                order++,
                Appearance: _services.CardAppearance(settings, columns),
                YearlyPrice: PublishedValues.Decimal(plan, "yearlyPrice"),
                YearlyBillingPeriod: PublishedValues.Text(plan, "yearlyBillingPeriod")));
        }

        return plans.Count > 0 ? plans : BlockMappingServices.LegacyItems<PricingPlan>(c, "plansJson");
    }

    /// <summary>
    /// One feature per line. Lines starting with "-" or "x " are shown as not included.
    /// Falls back to the legacy JSON field.
    /// </summary>
    internal static IReadOnlyList<PricingFeature> PricingFeatures(IPublishedElement plan)
    {
        string? lines = PublishedValues.Text(plan, "features");
        if (lines is null)
        {
            return BlockMappingServices.LegacyItems<PricingFeature>(plan, "featuresJson");
        }

        List<PricingFeature> features = [];
        int order = 0;
        foreach (string raw in lines.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(30))
        {
            bool excluded = raw.StartsWith('-') || raw.StartsWith("x ", StringComparison.OrdinalIgnoreCase) || raw.StartsWith('✗');
            string text = excluded ? raw.TrimStart('-', 'x', 'X', '✗').Trim() : raw.TrimStart('+', '✓', '*').Trim();
            if (text.Length > 0)
            {
                features.Add(new PricingFeature(text, !excluded, order++));
            }
        }

        return features;
    }

    private IReadOnlyList<GalleryItem> GalleryItems(IPublishedElement c)
    {
        List<GalleryItem> items = [];
        int order = 0;
        foreach (IPublishedElement item in PublishedValues.Elements(c, "items").Take(60))
        {
            string? alt = PublishedValues.Text(item, "altText");
            UmbfyImage? image = _services.Media.Image(item, "image", alt);
            if (image is null)
            {
                continue;
            }

            items.Add(new GalleryItem(image.Url, image.Alt, PublishedValues.Text(item, "caption"), SortOrder: order++, Width: image.Width, Height: image.Height));
        }

        foreach (UmbfyImage image in _services.Media.Images(c, "images").Take(60 - items.Count))
        {
            items.Add(new GalleryItem(image.Url, image.Alt, SortOrder: order++, Width: image.Width, Height: image.Height));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<GalleryItem>(c, "itemsJson");
    }

    private InstagramFeedContent MapInstagramFeed(IPublishedElement c, UmbfyBlockContext context, string heading, int headingLevel)
    {
        int maxPosts = Math.Clamp(PublishedValues.Int(c, "maxPosts") ?? 9, 1, 24);
        Guid? connectionId = Guid.TryParse(PublishedValues.Text(c, "connectionId"), out Guid parsed) ? parsed : null;
        string? username = PublishedValues.Text(c, "instagramUsername");
        List<string> manual = [];
        string? manualRaw = PublishedValues.Text(c, "manualPostUrls");
        if (!string.IsNullOrWhiteSpace(manualRaw))
        {
            foreach (string line in manualRaw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                if (Instagram.InstagramUrlGuard.IsCuratedPostUrl(line))
                {
                    manual.Add(line);
                }
            }
        }

        List<InstagramFeedTile>? tiles = null;
        Guid? websiteId = context.Render.CurrentPage is { } page
            ? UmbfySiteSettingsService.HomeOf(page).Key
            : null;

        // No id on the block and no curated URLs: use the website's account when it has exactly one.
        if (connectionId is null && manual.Count == 0 && websiteId is Guid site && _instagramConnections is not null)
        {
            IReadOnlyList<Instagram.InstagramConnection> own = _instagramConnections.ListCached(site);
            connectionId = own.Count == 1 ? own[0].ConnectionId : null;
        }

        if (connectionId is Guid id && _instagram is not null && websiteId is Guid siteKey)
        {
            // Saved snapshot only: rendering never waits on Instagram (the background sync keeps it fresh).
            // GetCachedFeed also refuses a connection that belongs to another website.
            Instagram.InstagramFeedSnapshot? snapshot = _instagram.GetCachedFeed(id, siteKey, maxPosts);
            if (snapshot is not null)
            {
                username ??= snapshot.Username;
                tiles = snapshot.Items.Select(m => new InstagramFeedTile(
                    m.Id,
                    m.Permalink,
                    m.ThumbnailUrl ?? m.MediaUrl,
                    m.Caption,
                    m.MediaType is Instagram.InstagramMediaType.Reel or Instagram.InstagramMediaType.Video,
                    m.Timestamp)).ToList();
            }
        }

        if (connectionId is Guid other && websiteId is Guid checkKey &&
            _instagramConnections?.FindCached(other) is { } found && found.WebsiteId != checkKey)
        {
            // Cross-site guard: the connection belongs to another website.
            connectionId = null;
        }

        return new InstagramFeedContent(
            heading,
            connectionId,
            username,
            tiles,
            manual.Count > 0 ? manual : null,
            PublishedValues.Text(c, "description"),
            maxPosts,
            PublishedValues.Bool(c, "showCaptions", defaultValue: true),
            PublishedValues.Bool(c, "showInstagramIcon", defaultValue: true),
            PublishedValues.Bool(c, "showReels", defaultValue: true),
            PublishedValues.Bool(c, "showFollowButton", defaultValue: true),
            PublishedValues.Text(context.Settings, "imageShape") ?? "1-1",
            HeadingLevel: headingLevel,
            Buttons: _services.ButtonGroup(c));
    }

    private IReadOnlyList<TabItem> TabItems(IPublishedElement c)
    {
        List<TabItem> items = [];
        int order = 0;
        foreach (IPublishedElement item in PublishedValues.Elements(c, "items").Take(12))
        {
            string? label = PublishedValues.Text(item, "label");
            if (label is null)
            {
                continue;
            }

            string? alt = PublishedValues.Text(item, "mediaAlt");
            UmbfyImage? image = _services.Media.Image(item, "media", alt);
            items.Add(new TabItem(
                label,
                RichText.Sanitize(PublishedValues.Html(item, "content")),
                BlockAppearanceMapper.SanitizeAnchor(PublishedValues.Text(item, "anchorId")),
                order++,
                PublishedValues.Text(item, "iconKey"),
                image?.Url,
                alt ?? image?.Alt,
                _services.ButtonGroup(item)));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<TabItem>(c, "itemsJson");
    }

    private IReadOnlyList<TeamMember> TeamMembers(IPublishedElement c, int columns = 3)
    {
        List<TeamMember> members = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? name = PublishedValues.Text(item, "name");
            if (name is null)
            {
                continue;
            }

            string? alt = PublishedValues.Text(item, "photoAlt");
            UmbfyImage? photo = _services.Media.Image(item, "photo", alt);
            members.Add(new TeamMember(
                name,
                PublishedValues.Text(item, "role"),
                PublishedValues.Text(item, "bio"),
                photo?.Url,
                // 0.91: no alt of its own → empty (the name is right beside the photo), not the media name.
                alt,
                BlockMappingServices.ItemLink(item),
                order++,
                Appearance: _services.CardAppearance(settings, columns),
                SocialLinks: PublishedValues.Links(item, "socialLinks").Where(l => !string.IsNullOrWhiteSpace(l.Url)).Take(6).ToArray(),
                PhotoWidth: photo?.Width,
                PhotoHeight: photo?.Height));
        }

        return members.Count > 0 ? members : BlockMappingServices.LegacyItems<TeamMember>(c, "itemsJson");
    }

    private IReadOnlyList<StepItem> StepItems(IPublishedElement c)
    {
        List<StepItem> steps = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(12))
        {
            string? title = PublishedValues.Text(item, "title");
            if (title is null)
            {
                continue;
            }

            string? icon = PublishedValues.Text(item, "iconKey");
            steps.Add(new StepItem(
                title,
                PublishedValues.Text(item, "description"),
                MarketingValidation.IsSafeIconKey(icon) ? icon : null,
                PublishedValues.Text(item, "stepLabel"),
                order++,
                Appearance: _services.CardAppearance(settings, 4)));
        }

        return steps.Count > 0 ? steps : BlockMappingServices.LegacyItems<StepItem>(c, "itemsJson");
    }

    private IReadOnlyList<ScheduleSession> ScheduleSessions(IPublishedElement c)
    {
        List<ScheduleSession> sessions = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? title = PublishedValues.Text(item, "title");
            if (title is null)
            {
                continue;
            }

            sessions.Add(new ScheduleSession(
                title,
                PublishedValues.Text(item, "day"),
                PublishedValues.Text(item, "time"),
                PublishedValues.Text(item, "description"),
                PublishedValues.Text(item, "speaker"),
                _services.Media.Image(item, "speakerPhoto")?.Url,
                order++,
                Appearance: _services.CardAppearance(settings, 1),
                Location: PublishedValues.Text(item, "location"),
                Link: BlockMappingServices.ItemLink(item),
                Tag: PublishedValues.Text(item, "tag")));
        }

        return sessions.Count > 0 ? sessions : BlockMappingServices.LegacyItems<ScheduleSession>(c, "itemsJson");
    }

    private IReadOnlyList<CaseStudyItem> CaseStudyItems(IPublishedElement c, int columns = 3)
    {
        List<CaseStudyItem> items = [];
        int order = 0;
        foreach ((IPublishedElement item, IPublishedElement? settings) in PublishedValues.ElementsWithSettings(c, "items").Take(MaxItems))
        {
            string? title = PublishedValues.Text(item, "title");
            if (title is null)
            {
                continue;
            }

            string? alt = PublishedValues.Text(item, "imageAlt");
            UmbfyImage? image = _services.Media.Image(item, "image", alt);
            items.Add(new CaseStudyItem(
                title,
                PublishedValues.Text(item, "summary"),
                PublishedValues.Text(item, "category"),
                PublishedValues.Text(item, "client"),
                image?.Url,
                alt ?? image?.Alt,
                BlockMappingServices.ItemLink(item),
                order++,
                Appearance: _services.CardAppearance(settings, columns),
                Result: PublishedValues.Text(item, "result"),
                ImageWidth: image?.Width,
                ImageHeight: image?.Height));
        }

        return items.Count > 0 ? items : BlockMappingServices.LegacyItems<CaseStudyItem>(c, "itemsJson");
    }

    /// <summary>ISO-8601 or date-only target; invalid values fall back to tomorrow UTC so the block still renders.</summary>
    /// <summary>
    /// The countdown's moment in UTC, or <see cref="DateTimeOffset.MinValue"/> when there is none. The date, time and
    /// time zone picker (0.75) and the earlier typed ISO text both work. No date used to count to "tomorrow" on every
    /// render: a timer that never ends.
    /// </summary>
    internal static DateTimeOffset CountdownTarget(IPublishedElement content) =>
        PublishedValues.Raw(content, Components.Marketing.CountdownDate.PropertyAlias) switch
        {
            DateTimeOffset moment => moment.ToUniversalTime(),
            DateTime date => new DateTimeOffset(date.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(date, DateTimeKind.Utc) : date).ToUniversalTime(),
            // Umbraco's converter gives nothing for typed text (published before the upgrade, or a page with pending
            // changes that the upgrade only saved): the stored value is read directly.
            _ => ParseCountdownTarget(content.GetProperty(Components.Marketing.CountdownDate.PropertyAlias)?.GetSourceValue() switch
            {
                string text => text,
                null => null,
                object other => other.ToString(),
            }),
        };

    internal static DateTimeOffset ParseCountdownTarget(string? value) =>
        Components.Marketing.CountdownDate.Parse(value) ?? DateTimeOffset.MinValue;

    /// <summary>
    /// Related Content lists the published children of the picked page (in tree sort order), or the
    /// picked page itself when it has no children — a no-code "latest articles" listing.
    /// </summary>
    /// <summary>
    /// Page Listing (0.91): hand-picked pages in their picked order, else the visible pages below the chosen page
    /// (the page itself when it has none). The current page is never listed, so a listing on an article shows the
    /// others. Then the chosen order and the number of pages.
    /// </summary>
    private IReadOnlyList<CardItem> RelatedItems(IPublishedElement c, int max, string sort, Guid? currentPage)
    {
        List<IPublishedContent> pages = [];
        IReadOnlyList<IPublishedContent> picked = PublishedValues.ContentList(c, "pages");
        bool handPicked = picked.Count > 0;
        if (handPicked)
        {
            pages.AddRange(picked);
        }
        else
        {
            IReadOnlyList<IPublishedContent> sources = PublishedValues.ContentList(c, "content");
            if (sources.Count == 0)
            {
                return BlockMappingServices.LegacyItems<CardItem>(c, "itemsJson");
            }

            foreach (IPublishedContent source in sources)
            {
                IPublishedContent[] children;
                try
                {
                    children = source.Children()?.Where(p => p.IsVisible()).ToArray() ?? [];
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    children = [];
                }

                pages.AddRange(children.Length > 0 ? children : [source]);
            }
        }

        // 0.99: pages of a module outside the plan (articles without Blog & articles) are not listed.
        IPublishedContent[] distinct = pages.DistinctBy(p => p.Key)
            .Where(p => p.Key != currentPage && _entitlements?.Current.ShowsPage(p.ContentType.Alias) != false)
            .ToArray();
        IReadOnlyList<IPublishedContent> ordered = PageListingLayout.Order(
            distinct,
            handPicked && sort == "auto" ? "tree" : sort,
            p => PublishedValues.Date(p, SiteBuilderAliases.ArticleDate),
            PageTitle);

        List<CardItem> cards = [];
        int order = 0;
        foreach (IPublishedContent page in ordered)
        {
            if (cards.Count >= max)
            {
                break;
            }

            string? url = SafePageUrl(page);
            if (url is null)
            {
                continue;
            }

            string title = PageTitle(page);
            UmbfyImage? image = _services.Media.Image(page, SiteBuilderAliases.ArticleImage)
                ?? _services.Media.Image(page, SiteBuilderAliases.SocialImage);
            DateTime? published = PublishedValues.Date(page, SiteBuilderAliases.ArticleDate);
            cards.Add(new CardItem(
                title,
                PublishedValues.FirstText(page, SiteBuilderAliases.ArticleExcerpt, SiteBuilderAliases.MetaDescription),
                Eyebrow: published?.ToString("d MMM yyyy", System.Globalization.CultureInfo.CurrentCulture),
                ImageUrl: image?.Url,
                ImageAlt: image?.Alt,
                Link: new Components.Links.UmbfyLinkInput(title, Url: url),
                ContentKey: page.Key,
                SortOrder: order++,
                Date: published));
        }

        return cards;
    }

    private static string PageTitle(IPublishedContent page) =>
        PublishedValues.Text(page, SiteBuilderAliases.NavigationTitle) ?? PublishedContentCompat.DisplayName(page);

    private static string? SafePageUrl(IPublishedContent page)
    {
        try
        {
            string url = page.Url();
            return string.IsNullOrWhiteSpace(url) || url == "#" ? null : url;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
