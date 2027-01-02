using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Html;
using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

public interface IMarketingMarkupRenderer
{
    string RenderFeatureGrid(MarketingRenderModel<FeatureGridContent> model);
    string RenderCardGrid(MarketingRenderModel<CardGridContent> model);
    string RenderContentMedia(MarketingRenderModel<ContentMediaContent> model);
    string RenderCtaBanner(MarketingRenderModel<CtaBannerContent> model);
    string RenderFaq(MarketingRenderModel<FaqAccordionContent> model);
    string RenderTestimonials(MarketingRenderModel<TestimonialsContent> model);
    string RenderStatistics(MarketingRenderModel<StatisticsContent> model);
    string RenderLogoCloud(MarketingRenderModel<LogoCloudContent> model);
    string RenderPricing(MarketingRenderModel<PricingTableContent> model);
    string RenderGallery(MarketingRenderModel<ImageGalleryContent> model);

    /// <summary>Instagram Feed (0.100).</summary>
    string RenderInstagramFeed(MarketingRenderModel<InstagramFeedContent> model) => string.Empty;

    string RenderIconList(MarketingRenderModel<IconListContent> model);
    string RenderRelated(MarketingRenderModel<RelatedContentSection> model);
    string RenderVideo(MarketingRenderModel<VideoEmbedContent> model);
    string RenderTabs(MarketingRenderModel<TabsContent> model);
    string RenderTeam(MarketingRenderModel<TeamContent> model);
    string RenderProcess(MarketingRenderModel<ProcessContent> model);
    string RenderCountdown(MarketingRenderModel<CountdownContent> model);

    /// <summary>Map &amp; Location (0.96); the default keeps custom implementations of this interface compiling.</summary>
    string RenderMap(MarketingRenderModel<MapContent> model) => string.Empty;

    string RenderInqivoForm(MarketingRenderModel<InqivoFormContent> model, IHtmlContent form) => string.Empty;

    /// <summary>Safe Embed (0.97).</summary>
    string RenderEmbed(MarketingRenderModel<EmbedContent> model) => string.Empty;
    string RenderHtmlEmbed(MarketingRenderModel<HtmlEmbedContent> model) => string.Empty;

    string RenderSiteMap(MarketingRenderModel<SiteMapContent> model) => string.Empty;

    /// <summary>Code Block (0.97).</summary>
    string RenderCode(MarketingRenderModel<CodeContent> model) => string.Empty;
    string RenderSchedule(MarketingRenderModel<ScheduleContent> model);
    string RenderCaseStudy(MarketingRenderModel<CaseStudyContent> model);
    string RenderTabsScriptTag();
    string RenderCountdownScriptTag();
}

public sealed class MarketingMarkupRenderer : IMarketingMarkupRenderer
{
    private readonly IFoundationMarkupRenderer _foundation;
    private readonly IUmbfyLinkResolver _links;

    public MarketingMarkupRenderer(IFoundationMarkupRenderer foundation, IUmbfyLinkResolver links)
    {
        _foundation = foundation;
        _links = links;
    }

    public string RenderInqivoForm(MarketingRenderModel<InqivoFormContent> model, IHtmlContent form)
    {
        // The only HTML passed here comes from the existing Inqivo Razor ViewComponent.
        using StringWriter writer = new(CultureInfo.InvariantCulture);
        form.WriteTo(writer, HtmlEncoder.Default);
        string html = writer.ToString();
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        InqivoFormContent content = model.Content;
        StringBuilder sb = OpenSection(model, "inqivo-form", content.HeadingLevel,
            content.Heading, content.Eyebrow, content.Description);
        sb.Append("<div class=\"umbfy-inqivo-form__body\">").Append(html).Append("</div>");
        return Close(sb, model);
    }

    public string RenderFeatureGrid(MarketingRenderModel<FeatureGridContent> model)
    {
        FeatureGridContent c = model.Content;
        StringBuilder sb = OpenSection(model, "feature-grid", c.HeadingLevel, c.Heading, c.Eyebrow, c.Description);
        // Div grid (not ul/li): these are layout cards, not a semantic list — same pattern as pricing plans.
        sb.Append("<div class=\"umbfy-feature-grid__items\" style=\"--umbfy-cols:").Append(c.Columns).Append("\">");

        // 0.82 Featured First: the first feature leads (two columns wide; two rows tall when there are 3+ columns).
        string? featured = model.VariantId == "featured-first" && c.Items.Count > 1
            ? (c.DesktopColumns > 0 ? c.DesktopColumns : c.Columns) >= 3 && c.Items.Count > 2
                ? " umbfy-feature-grid__item--featured umbfy-feature-grid__item--featured-tall"
                : " umbfy-feature-grid__item--featured"
            : null;
        for (int i = 0; i < c.Items.Count; i++)
        {
            FeatureItem item = c.Items[i];

            // SK-08.13: a feature with its own settings carries classes/style; others match the grid as before.
            CardAppearance? look = item.Appearance;
            sb.Append("<div class=\"umbfy-feature-grid__item");
            if (i == 0 && featured is not null)
            {
                sb.Append(featured);
            }

            if (!string.IsNullOrWhiteSpace(look?.Classes))
            {
                sb.Append(' ').Append(E(look.Classes));
            }

            sb.Append('"');
            if (!string.IsNullOrWhiteSpace(look?.Style))
            {
                sb.Append(" style=\"").Append(E(look.Style)).Append('"');
            }

            sb.Append('>');
            if (!string.IsNullOrWhiteSpace(item.IconKey))
            {
                sb.Append("<span class=\"umbfy-feature-grid__icon\" data-icon=\"").Append(E(item.IconKey)).Append("\" aria-hidden=\"true\"></span>");
            }

            if (!string.IsNullOrWhiteSpace(item.Badge))
            {
                sb.Append("<span class=\"umbfy-badge\">").Append(E(item.Badge)).Append("</span>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h3");
            sb.Append(title.Open("umbfy-feature-grid__title"));
            AppendOptionalLink(sb, item.Title, item.Link);
            sb.Append(title.Close());
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open()).Append(E(item.Description)).Append(text.Close());
            }

            sb.Append("</div>");
        }

        sb.Append("</div>");
        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    public string RenderCardGrid(MarketingRenderModel<CardGridContent> model)
    {
        CardGridContent c = model.Content;
        StringBuilder sb = OpenSection(model, "card-grid", c.HeadingLevel, c.Heading, c.Eyebrow, c.Description);
        // Div + article (not ul/li): card grids are layout, not lists — matches pricing / HTML best practice.
        sb.Append("<div class=\"umbfy-card-grid__items\" style=\"--umbfy-cols:").Append(c.Columns).Append("\">");
        foreach (CardItem item in c.Items)
        {
            // SK-08.12: a card with its own settings carries its classes and style; others render exactly as before.
            CardAppearance? look = item.Appearance;
            sb.Append("<article class=\"umbfy-card");
            if (!string.IsNullOrWhiteSpace(look?.Classes))
            {
                sb.Append(' ').Append(E(look.Classes));
            }

            sb.Append('"');
            if (!string.IsNullOrWhiteSpace(look?.Style))
            {
                sb.Append(" style=\"").Append(E(look.Style)).Append('"');
            }

            sb.Append("><div class=\"umbfy-card__inner\">");
            // 0.76: the image leads (it sits on top, beside or behind the body depending on the card's width and
            // type); the text lives in a body. An Icon card shows its icon instead of the image, an Image card no icon.
            bool hasIcon = !string.IsNullOrWhiteSpace(item.IconKey) && look?.Type != "image";
            if (!string.IsNullOrWhiteSpace(item.ImageUrl) && !(hasIcon && look?.Type == "icon"))
            {
                sb.Append("<img class=\"umbfy-card__media\" src=\"").Append(E(item.ImageUrl))
                    .Append("\" alt=\"").Append(E(item.ImageAlt ?? string.Empty)).Append('"').Append(Rendering.ResponsiveImages.Attributes(item.ImageUrl, Rendering.ResponsiveImages.Card))
                    .Append(" loading=\"lazy\" decoding=\"async\" />");
            }

            sb.Append("<div class=\"umbfy-card__body\">");
            if (hasIcon)
            {
                sb.Append("<span class=\"umbfy-card__mark\"><span class=\"umbfy-card__icon\" data-icon=\"").Append(E(item.IconKey!)).Append("\" aria-hidden=\"true\"></span></span>");
            }

            if (!string.IsNullOrWhiteSpace(item.Badge))
            {
                sb.Append("<span class=\"umbfy-badge\">").Append(E(item.Badge)).Append("</span>");
            }

            if (!string.IsNullOrWhiteSpace(item.Eyebrow))
            {
                sb.Append("<p class=\"umbfy-eyebrow\">").Append(E(item.Eyebrow)).Append("</p>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h3");
            sb.Append(title.Open("umbfy-card__title"));
            if (item.Buttons is { Buttons.Count: > 0 } || item.Link is null)
            {
                sb.Append(E(item.Title));
            }
            else
            {
                AppendOptionalLink(sb, item.Title, item.Link);
            }

            sb.Append(title.Close());
            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open()).Append(E(item.Description)).Append(text.Close());
            }

            AppendButtons(sb, item.Buttons);
            sb.Append("</div></div></article>");
        }

        sb.Append("</div>");
        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    public string RenderContentMedia(MarketingRenderModel<ContentMediaContent> model)
    {
        ContentMediaContent c = model.Content;
        // Background shows a picture behind the copy (the image, or the video's poster); a video is never played there.
        bool background = ContentMediaLayout.Normalize(model.VariantId) == "background";
        ContentMediaLayout layout = ContentMediaLayout.For(
            model.VariantId,
            background ? !string.IsNullOrWhiteSpace(c.MediaUrl ?? c.PosterUrl) : c.HasMedia);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "content-media", layout.SectionClasses);

        // Background: the image covers the section behind the copy card (decorative: the copy carries the message).
        // Split Screen: the media fills half the section up to the screen edge, so it sits outside the container.
        if (layout.HasMedia && layout.Mode == ContentMediaMode.Background)
        {
            string backdrop = (c.MediaUrl ?? c.PosterUrl)!;
            sb.Append("<div class=\"umbfy-content-media__backdrop\" aria-hidden=\"true\"><img src=\"").Append(E(backdrop))
                .Append("\" alt=\"\"").Append(Rendering.ResponsiveImages.Attributes(backdrop, layout.Sizes))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"1600\" height=\"900\" /></div>");
        }
        else if (layout.HasMedia && layout.Mode == ContentMediaMode.SplitScreen)
        {
            AppendContentMedia(sb, c, layout);
        }

        sb.Append("<div class=\"umbfy-container\"><div class=\"umbfy-content-media__grid\">");
        bool mediaInGrid = layout.HasMedia && layout.Mode is not (ContentMediaMode.Background or ContentMediaMode.SplitScreen);
        if (mediaInGrid && layout.MediaFirst)
        {
            AppendContentMedia(sb, c, layout);
        }

        // A card on the theme's surface scheme where the copy sits over media, so it reads whatever the image.
        bool card = layout.HasMedia && layout.Mode is ContentMediaMode.Overlap or ContentMediaMode.Background;
        sb.Append(card
            ? "<div class=\"umbfy-content-media__copy umbfy-content-media__card umbfy-scheme umbfy-scheme--surface\">"
            : "<div class=\"umbfy-content-media__copy\">");
        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, null, null);
        if (!string.IsNullOrWhiteSpace(c.RichTextHtml))
        {
            // Answer/rich text must already be sanitized by caller; encode as text if looks unsafe.
            // Text Style (role, weight, colour…) applies to the body wrapper; always a div so TipTap blocks never nest in a p.
            UmbfyTextStyle body = (model.LeadStyle ?? new UmbfyTextStyle("div")) with { Tag = "div" };
            sb.Append(body.Open("umbfy-richtext")).Append(SanitizeBasicHtml(c.RichTextHtml)).Append(body.Close());
        }

        AppendButtons(sb, c.Buttons);
        sb.Append("</div>");
        if (mediaInGrid && !layout.MediaFirst)
        {
            AppendContentMedia(sb, c, layout);
        }

        sb.Append("</div>");
        return Close(sb, model);
    }

    /// <summary>
    /// The media of a Content + Media block: a video (file with controls; YouTube / Vimeo behind a click-to-play
    /// poster, so the player loads only when asked) or the image.
    /// </summary>
    private static void AppendContentMedia(StringBuilder sb, ContentMediaContent c, ContentMediaLayout layout)
    {
        string? poster = c.PosterUrl ?? c.MediaUrl;
        string title = !string.IsNullOrWhiteSpace(c.MediaAlt) ? c.MediaAlt!
            : !string.IsNullOrWhiteSpace(c.Heading) ? c.Heading : VisitorTexts.Current[FormTexts.Video];
        sb.Append("<div class=\"umbfy-content-media__media");
        if (c.HasVideo)
        {
            sb.Append(" umbfy-content-media__media--video");
        }

        sb.Append("\">");
        if (c.VideoKind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo && c.HasVideo)
        {
            sb.Append("<div class=\"umbfy-video\">");
            AppendVideoFrame(sb, c.EmbedUrl!, poster, title, c.WaitsForConsent);
            sb.Append("</div>");
        }
        else if (c.HasVideo)
        {
            AppendVideoFile(sb, c.VideoUrl!, poster, title);
        }
        else
        {
            sb.Append("<img src=\"").Append(E(c.MediaUrl!))
                .Append("\" alt=\"").Append(E(c.MediaAlt ?? string.Empty)).Append('"')
                .Append(Rendering.ResponsiveImages.Attributes(c.MediaUrl, layout.Sizes))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"800\" height=\"600\" />");
        }

        sb.Append("</div>");
    }

    public string RenderCtaBanner(MarketingRenderModel<CtaBannerContent> model)
    {
        CtaBannerContent c = model.Content;
        CtaBannerLayout layout = CtaBannerLayout.For(model.VariantId, c.MediaUrl, HeadingMarkup.SectionAlign(model.CssClasses));
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "cta-banner", layout.SectionClasses);

        // Full Background: the image is a decorative backdrop under an overlay (the copy carries the message).
        if (layout.Backdrop)
        {
            sb.Append("<div class=\"umbfy-cta-banner__backdrop\" aria-hidden=\"true\"><img src=\"").Append(E(c.MediaUrl!))
                .Append("\" alt=\"\"").Append(Rendering.ResponsiveImages.Attributes(c.MediaUrl, Rendering.ResponsiveImages.Full))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"1600\" height=\"900\" /></div>");
        }

        sb.Append("<div class=\"umbfy-container\"><div class=\"umbfy-cta-banner__inner umbfy-text-").Append(layout.Align)
            .Append("\"><div class=\"umbfy-cta-banner__content\">");
        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, layout.Align);
        if (c.Buttons is { Buttons.Count: > 0 })
        {
            sb.Append(_foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(
                c.Buttons, ButtonGroupAppearance.CtaDefaults with { Alignment = layout.ButtonAlign }, "umbfy-cta-banner__actions")));
        }

        sb.Append("</div>");
        if (layout.MediaColumn)
        {
            sb.Append("<div class=\"umbfy-cta-banner__media\"><img src=\"").Append(E(c.MediaUrl!))
                .Append("\" alt=\"").Append(E(c.MediaAlt ?? string.Empty)).Append('"')
                .Append(Rendering.ResponsiveImages.Attributes(c.MediaUrl, layout.Sizes))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"800\" height=\"600\" /></div>");
        }

        sb.Append("</div></div></section>");
        return sb.ToString();
    }

    public string RenderFaq(MarketingRenderModel<FaqAccordionContent> model)
    {
        FaqAccordionContent c = model.Content;
        string variant = AccordionLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "faq", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (AccordionLayout.IntroBeside(variant))
        {
            // Side by Side: heading, introduction and buttons in their own column beside the items.
            sb.Append("<div class=\"umbfy-faq__split\"><div class=\"umbfy-faq__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Introduction, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendAccordion(sb, model, c, variant);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Introduction, null);
            AppendAccordion(sb, model, c, variant);
            AppendButtons(sb, c.Buttons);
        }

        if (c.StructuredData && FaqStructuredData.Json(c.Items) is { } json)
        {
            sb.Append("<script type=\"application/ld+json\">").Append(json).Append("</script>");
        }

        return Close(sb, model);
    }

    /// <summary>
    /// The items as native disclosure widgets (0.86): keyboard, screen readers, find-in-page and printing work
    /// without script. One open at a time shares a <c>name</c> across the items.
    /// </summary>
    private static void AppendAccordion<T>(StringBuilder sb, MarketingRenderModel<T> model, FaqAccordionContent c, string variant)
    {
        sb.Append("<div class=\"umbfy-faq__list umbfy-faq__list--").Append(variant).Append("\">");
        // Two Columns: the first half in one column, the rest in the other, fixed on the server so opening an
        // item never moves questions between columns (CSS columns re-flowed them).
        int split = variant == "two-column" ? (c.Items.Count + 1) / 2 : -1;
        if (split >= 0)
        {
            sb.Append("<div class=\"umbfy-faq__column\">");
        }

        int number = 0;
        foreach (FaqItem item in c.Items)
        {
            if (number == split && number > 0)
            {
                sb.Append("</div><div class=\"umbfy-faq__column\">");
            }

            number++;
            sb.Append("<details class=\"umbfy-faq__item\"");
            if (!string.IsNullOrWhiteSpace(item.AnchorId))
            {
                sb.Append(" id=\"").Append(E(item.AnchorId)).Append('"');
            }

            if (!c.AllowMultipleOpen)
            {
                sb.Append(" name=\"umbfy-faq-").Append(E(InstanceToken(model))).Append('"');
            }

            if (item.InitiallyOpen)
            {
                sb.Append(" open");
            }

            sb.Append("><summary class=\"umbfy-faq__question\">");
            if (variant == "numbered")
            {
                sb.Append("<span class=\"umbfy-faq__number\" aria-hidden=\"true\">").Append(number.ToString("00", CultureInfo.InvariantCulture)).Append("</span>");
            }

            if (!string.IsNullOrWhiteSpace(item.IconKey))
            {
                sb.Append("<span class=\"umbfy-faq__icon\" data-icon=\"").Append(E(item.IconKey)).Append("\" aria-hidden=\"true\"></span>");
            }

            sb.Append("<span class=\"umbfy-faq__title\">").Append(E(item.Question)).Append("</span><span class=\"umbfy-faq__toggle\" aria-hidden=\"true\"></span></summary>");
            sb.Append("<div class=\"umbfy-faq__answer\">").Append(SanitizeBasicHtml(item.AnswerHtml)).Append("</div>");
            sb.Append("</details>");
        }

        if (split >= 0)
        {
            sb.Append("</div>");
        }

        sb.Append("</div>");
    }

    public string RenderTestimonials(MarketingRenderModel<TestimonialsContent> model)
    {
        TestimonialsContent c = model.Content;
        string variant = TestimonialsLayout.Normalize(model.VariantId);
        StringBuilder sb = OpenSection(model, "testimonials", c.HeadingLevel, c.Heading, null, c.Description);
        bool carousel = variant == "carousel" && c.Items.Count > 1;
        if (carousel)
        {
            // Progressive enhancement: the list scrolls sideways on its own; umbfy-carousel.js shows the buttons.
            sb.Append("<div class=\"umbfy-carousel\" data-umbfy-carousel>");
        }

        sb.Append("<ul class=\"umbfy-testimonials__list umbfy-testimonials__list--").Append(variant).Append('"')
            .Append(CarouselAttributes(model, FormTexts.Testimonials)).Append('>');
        foreach (TestimonialItem item in c.Items)
        {
            AppendTestimonial(sb, item, variant);
        }

        sb.Append("</ul>");
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel__controls\" hidden>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-prev aria-label=\"").Append(VisitorTexts.Html(FormTexts.PreviousItems, VisitorTexts.Current[FormTexts.Testimonials])).Append("\"><span aria-hidden=\"true\">&#8249;</span></button>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-next aria-label=\"").Append(VisitorTexts.Html(FormTexts.NextItems, VisitorTexts.Current[FormTexts.Testimonials])).Append("\"><span aria-hidden=\"true\">&#8250;</span></button>")
                .Append("</div></div>");
        }

        return Close(sb, model);
    }

    /// <summary>
    /// One testimonial (0.84): a figure with the rating, the quote in a blockquote (the quoted words only) and the
    /// attribution in a figcaption: avatar, name and role / organisation, logo.
    /// </summary>
    private static void AppendTestimonial(StringBuilder sb, TestimonialItem item, string variant)
    {
        CardAppearance? look = item.Appearance;
        bool hasAvatar = !string.IsNullOrWhiteSpace(item.AvatarUrl);
        sb.Append("<li class=\"umbfy-testimonial");
        if (variant == "split" && hasAvatar)
        {
            sb.Append(" umbfy-testimonial--photo");
        }

        AppendItemAppearance(sb, look);
        sb.Append("<figure class=\"umbfy-testimonial__figure\">");

        // Photo Spotlight: the person's photo, large, beside the quote (the name is in the caption, so alt is empty).
        if (variant == "split" && hasAvatar)
        {
            sb.Append("<div class=\"umbfy-testimonial__photo\"><img src=\"").Append(E(item.AvatarUrl!)).Append("\" alt=\"\"")
                .Append(Rendering.ResponsiveImages.Attributes(item.AvatarUrl, "(min-width: 48rem) 20rem, 100vw"))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"480\" height=\"600\" /></div>");
        }

        sb.Append("<div class=\"umbfy-testimonial__body\">");

        // The company logo leads the card (in the caption row it squeezed the name in narrow cards). The organisation
        // is named in the caption, so the logo is decorative.
        if (!string.IsNullOrWhiteSpace(item.LogoUrl))
        {
            sb.Append("<img class=\"umbfy-testimonial__logo\" src=\"").Append(E(item.LogoUrl))
                .Append("\" alt=\"\" loading=\"lazy\" decoding=\"async\" width=\"96\" height=\"32\" />");
        }

        if (item.Rating is int rating && rating > 0)
        {
            rating = Math.Min(rating, 5);
            sb.Append("<p class=\"umbfy-testimonial__rating\" role=\"img\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.Rating, rating)).Append("\">")
                .Append(new string('★', rating)).Append("<span aria-hidden=\"true\" class=\"umbfy-testimonial__rating-empty\">")
                .Append(new string('★', 5 - rating)).Append("</span></p>");
        }

        sb.Append("<blockquote class=\"umbfy-testimonial__quote\">");
        UmbfyTextStyle quoteStyle = look?.Text ?? new UmbfyTextStyle("p");
        sb.Append(quoteStyle.Open()).Append(E(item.Quote)).Append(quoteStyle.Close()).Append("</blockquote>");

        sb.Append("<figcaption class=\"umbfy-testimonial__author\">");
        if (hasAvatar && variant != "split")
        {
            sb.Append("<img class=\"umbfy-testimonial__avatar\" src=\"").Append(E(item.AvatarUrl!))
                .Append("\" alt=\"\" loading=\"lazy\" decoding=\"async\" width=\"48\" height=\"48\" />");
        }

        // A div: the name may use an editor's Title Style element (p, h4…), which a span cannot hold.
        sb.Append("<div class=\"umbfy-testimonial__who\">");
        UmbfyTextStyle nameStyle = look?.Title ?? new UmbfyTextStyle("cite");
        sb.Append(nameStyle.Open("umbfy-testimonial__name")).Append(E(item.AuthorName)).Append(nameStyle.Close());
        string role = string.Join(", ", new[] { item.Role, item.Organization }.Where(s => !string.IsNullOrWhiteSpace(s))!);
        if (role.Length > 0)
        {
            sb.Append("<span class=\"umbfy-testimonial__role\">").Append(E(role)).Append("</span>");
        }

        sb.Append("</div></figcaption></div></figure></li>");
    }

    public string RenderStatistics(MarketingRenderModel<StatisticsContent> model)
    {
        StatisticsContent c = model.Content;
        string variant = StatisticsLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "statistics", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (StatisticsLayout.IntroBeside(variant))
        {
            // Side by Side: heading, introduction and buttons in their own column beside the figures.
            sb.Append("<div class=\"umbfy-statistics__split\"><div class=\"umbfy-statistics__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendStatistics(sb, c, variant);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendStatistics(sb, c, variant);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    /// <summary>
    /// The figures (0.88). Numbers use the page language's format. With Count Up, a figure without Display Text
    /// carries its target, decimals, prefix and suffix; umbfy-stats.js counts up to it once in view and puts the
    /// server's text back at the end, so the final figure always matches the page without script.
    /// </summary>
    private static void AppendStatistics(StringBuilder sb, StatisticsContent c, string variant)
    {
        CultureInfo culture = CultureInfo.CurrentCulture;
        sb.Append("<ul class=\"umbfy-statistics__list umbfy-statistics__list--").Append(variant).Append("\">");
        foreach (StatisticItem item in c.Items)
        {
            CardAppearance? look = item.Appearance;
            string display = MarketingValidation.FormatStatistic(item, culture);
            sb.Append("<li class=\"umbfy-stat");
            AppendItemAppearance(sb, look);
            if (!string.IsNullOrWhiteSpace(item.IconKey))
            {
                sb.Append("<span class=\"umbfy-stat__icon\" data-icon=\"").Append(E(item.IconKey)).Append("\" aria-hidden=\"true\"></span>");
            }

            UmbfyTextStyle value = look?.Title ?? new UmbfyTextStyle("p");
            sb.Append('<').Append(E(value.Tag)).Append(" class=\"")
                .Append(E(string.Join(' ', new[] { "umbfy-stat__value", value.Classes }.Where(s => !string.IsNullOrWhiteSpace(s)))))
                .Append("\" data-umbfy-stat-value=\"")
                .Append(E(item.Value.ToString(CultureInfo.InvariantCulture))).Append('"');
            if (c.CountUp && string.IsNullOrWhiteSpace(item.DisplayText) && item.Value > 0)
            {
                sb.Append(" data-umbfy-count data-umbfy-decimals=\"")
                    .Append(StatisticsLayout.Decimals(item.Value).ToString(CultureInfo.InvariantCulture)).Append('"');
                if (!string.IsNullOrEmpty(item.Prefix))
                {
                    sb.Append(" data-umbfy-prefix=\"").Append(E(item.Prefix)).Append('"');
                }

                if (!string.IsNullOrEmpty(item.Suffix))
                {
                    sb.Append(" data-umbfy-suffix=\"").Append(E(item.Suffix)).Append('"');
                }
            }

            sb.Append('>').Append(E(display)).Append("</").Append(E(value.Tag)).Append('>');
            if (look?.Text is { } labelStyle)
            {
                sb.Append(labelStyle.Open("umbfy-stat__label")).Append(E(item.Label)).Append(labelStyle.Close());
            }
            else
            {
                sb.Append("<p class=\"umbfy-stat__label\">").Append(E(item.Label)).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                sb.Append("<p class=\"umbfy-stat__desc\">").Append(E(item.Description)).Append("</p>");
            }

            sb.Append("</li>");
        }

        sb.Append("</ul>");
    }

    public string RenderLogoCloud(MarketingRenderModel<LogoCloudContent> model)
    {
        LogoCloudContent c = model.Content;
        string variant = LogoCloudLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "logo-cloud", LogoCloudLayout.SectionClasses(LogoCloudLayout.Colour(c.LogoColour), LogoCloudLayout.Size(c.LogoSize)));
        sb.Append("<div class=\"umbfy-container\">");
        if (LogoCloudLayout.IntroBeside(variant))
        {
            // Side by Side: heading, introduction and buttons in their own column beside the logos.
            sb.Append("<div class=\"umbfy-logo-cloud__split\"><div class=\"umbfy-logo-cloud__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendLogos(sb, c, variant);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendLogos(sb, c, variant);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    /// <summary>
    /// The logos (0.89). Scrolling Row repeats the list once for a seamless loop; the copy is hidden from assistive
    /// technology and its links are out of the tab order. A Pause switch (a native checkbox, no script) stops it, and
    /// it never moves under reduced motion.
    /// </summary>
    private void AppendLogos(StringBuilder sb, LogoCloudContent c, string variant)
    {
        if (LogoCloudLayout.Scrolls(variant))
        {
            sb.Append("<div class=\"umbfy-logo-cloud__marquee\" style=\"--umbfy-marquee-duration:")
                .Append(LogoCloudLayout.LoopSeconds(c.Items.Count).ToString(CultureInfo.InvariantCulture)).Append("s\">")
                .Append("<label class=\"umbfy-logo-cloud__pause\"><input type=\"checkbox\" class=\"umbfy-logo-cloud__pause-input\"><span>").Append(VisitorTexts.Html(FormTexts.Pause)).Append("</span></label>")
                .Append("<div class=\"umbfy-logo-cloud__track\">");
            AppendLogoList(sb, c, variant, copy: false);
            AppendLogoList(sb, c, variant, copy: true);
            sb.Append("</div></div>");
            return;
        }

        AppendLogoList(sb, c, variant, copy: false);
    }

    private void AppendLogoList(StringBuilder sb, LogoCloudContent c, string variant, bool copy)
    {
        sb.Append("<ul class=\"umbfy-logo-cloud__list umbfy-logo-cloud__list--").Append(variant).Append('"');
        if (copy)
        {
            sb.Append(" aria-hidden=\"true\"");
        }
        else if (string.Equals(variant, "inline-row", StringComparison.OrdinalIgnoreCase))
        {
            // The inline row scrolls sideways on a phone, so it needs a tab stop of its own: a region that scrolls
            // and cannot be reached by keyboard strands its content (WCAG 2.1.1). The marquee copy is hidden from
            // assistive technology and never gets one.
            sb.Append(" tabindex=\"0\" aria-label=\"").Append(VisitorTexts.Html(FormTexts.ScrollSideways, VisitorTexts.Current[FormTexts.Logos])).Append("\"");
        }

        sb.Append('>');
        foreach (LogoItem item in c.Items)
        {
            sb.Append("<li class=\"umbfy-logo-cloud__item\">");
            string alt = string.IsNullOrWhiteSpace(item.AltText) ? item.BrandName : item.AltText!;
            StringBuilder mark = new();
            if (!string.IsNullOrWhiteSpace(item.LogoUrl))
            {
                // The media item's own size, so the browser reserves the right shape (no layout shift); none when unknown.
                mark.Append("<img src=\"").Append(E(item.LogoUrl)).Append("\" alt=\"").Append(copy ? string.Empty : E(alt)).Append('"');
                if (item.Width is > 0 && item.Height is > 0)
                {
                    mark.Append(" width=\"").Append(item.Width.Value.ToString(CultureInfo.InvariantCulture))
                        .Append("\" height=\"").Append(item.Height.Value.ToString(CultureInfo.InvariantCulture)).Append('"');
                }

                mark.Append(" loading=\"lazy\" decoding=\"async\" />");
            }
            else
            {
                mark.Append("<span class=\"umbfy-logo-cloud__text\">").Append(E(item.BrandName)).Append("</span>");
            }

            UmbfyLink? link = item.Link is null ? null : _links.Resolve(item.Link);
            if (link is not null)
            {
                sb.Append("<a href=\"").Append(E(link.Href)).Append('"');
                AppendTargetRel(sb, link);
                AppendAriaLabel(sb, link, item.AltText ?? item.BrandName);
                if (copy)
                {
                    sb.Append(" tabindex=\"-1\"");
                }

                sb.Append('>').Append(mark).Append("</a>");
            }
            else
            {
                sb.Append(mark);
            }

            sb.Append("</li>");
        }

        sb.Append("</ul>");
    }

    public string RenderPricing(MarketingRenderModel<PricingTableContent> model)
    {
        PricingTableContent c = model.Content;
        string variant = PricingLayout.Normalize(model.VariantId);
        StringBuilder sb = OpenSection(model, "pricing", c.HeadingLevel, c.Heading, null, c.Description);
        if (c.Plans.Any(p => p.HasYearlyPrice))
        {
            AppendBillingSwitch(sb, model, c.Billing ?? new PricingBilling());
        }

        if (PricingLayout.IsTable(variant))
        {
            AppendPricingTable(sb, c);
        }
        else
        {
            sb.Append("<ul class=\"umbfy-pricing__plans umbfy-pricing__plans--").Append(variant)
                .Append(" umbfy-pricing__plans--cols-").Append(PricingLayout.Columns(c.Plans.Count)).Append("\">");
            foreach (PricingPlan plan in c.Plans)
            {
                AppendPlan(sb, plan, variant);
            }

            sb.Append("</ul>");
        }

        AppendButtons(sb, c.Buttons); // 0.70: the section's own buttons (e.g. "Compare all plans") under the plans.
        return Close(sb, model);
    }

    /// <summary>
    /// Monthly / yearly switch (0.85): native radios, so it works with the keyboard and without JavaScript. The
    /// stylesheet shows the prices of the checked option (<c>:has()</c>); without it the monthly prices stay.
    /// </summary>
    private static void AppendBillingSwitch<T>(StringBuilder sb, MarketingRenderModel<T> model, PricingBilling billing)
    {
        string name = "umbfy-billing-" + InstanceToken(model);
        sb.Append("<fieldset class=\"umbfy-pricing__billing\"><legend class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.BillingPeriod)).Append("</legend>");
        foreach ((string value, string label, bool chosen) in new[]
                 {
                     ("monthly", billing.MonthlyLabel, !billing.StartOnYearly),
                     ("yearly", billing.YearlyLabel, billing.StartOnYearly),
                 })
        {
            sb.Append("<label class=\"umbfy-pricing__billing-option\"><input class=\"umbfy-pricing__billing-input\" type=\"radio\" name=\"")
                .Append(name).Append("\" value=\"").Append(value).Append('"').Append(chosen ? " checked" : string.Empty).Append("><span>")
                .Append(E(label)).Append("</span>");
            if (value == "yearly" && !string.IsNullOrWhiteSpace(billing.YearlyNote))
            {
                sb.Append("<span class=\"umbfy-pricing__save\">").Append(E(billing.YearlyNote)).Append("</span>");
            }

            sb.Append("</label>");
        }

        sb.Append("</fieldset>");
    }

    private void AppendPlan(StringBuilder sb, PricingPlan plan, string variant)
    {
        CardAppearance? look = plan.Appearance;
        sb.Append("<li class=\"umbfy-pricing__plan");
        if (plan.Highlighted)
        {
            sb.Append(" is-highlighted");
            bool ownColours = look?.Classes is { } own && (own.Contains("umbfy-scheme", StringComparison.Ordinal) || own.Contains("umbfy-cd--preset-", StringComparison.Ordinal));
            if (PricingLayout.BrandsHighlight(variant) && !ownColours)
            {
                sb.Append(" umbfy-scheme umbfy-scheme--brand");
            }
        }

        AppendItemAppearance(sb, look);
        sb.Append("<div class=\"umbfy-pricing__head\">");
        if (!string.IsNullOrWhiteSpace(plan.Badge))
        {
            sb.Append("<p class=\"umbfy-badge umbfy-pricing__badge\">").Append(E(plan.Badge)).Append("</p>");
        }

        UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h3");
        sb.Append(title.Open("umbfy-pricing__name")).Append(E(plan.Name)).Append(title.Close());
        if (!string.IsNullOrWhiteSpace(plan.Description))
        {
            UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
            sb.Append(text.Open("umbfy-pricing__desc")).Append(E(plan.Description)).Append(text.Close());
        }

        sb.Append("</div>");
        AppendPrice(sb, plan);
        if (plan.Features is { Count: > 0 })
        {
            sb.Append("<ul class=\"umbfy-pricing__features\">");
            foreach (PricingFeature feature in plan.Features)
            {
                sb.Append("<li data-included=\"").Append(feature.Included ? "true" : "false").Append("\">");
                if (!feature.Included)
                {
                    sb.Append("<span class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.NotIncluded)).Append(": </span>");
                }

                sb.Append(E(feature.Text)).Append("</li>");
            }

            sb.Append("</ul>");
        }

        AppendButtons(sb, plan.Buttons);
        sb.Append("</li>");
    }

    /// <summary>
    /// The amount large and the billing period beside it. With a yearly price both are written and the
    /// stylesheet shows the one the billing switch picks.
    /// </summary>
    private static void AppendPrice(StringBuilder sb, PricingPlan plan)
    {
        string amount = MarketingValidation.FormatPrice(plan);
        if (amount.Length == 0)
        {
            return;
        }

        sb.Append("<p class=\"umbfy-pricing__price\">");
        if (plan.HasYearlyPrice)
        {
            sb.Append("<span data-billing=\"monthly\">");
            AppendAmount(sb, amount, plan.BillingPeriod);
            sb.Append("</span><span data-billing=\"yearly\">");
            AppendAmount(sb, MarketingValidation.FormatAmount(plan.YearlyPrice!.Value, plan.CurrencyCode), plan.YearlyBillingPeriod ?? plan.BillingPeriod);
            sb.Append("</span>");
        }
        else
        {
            AppendAmount(sb, amount, plan.BillingPeriod);
        }

        sb.Append("</p>");
    }

    private static void AppendAmount(StringBuilder sb, string amount, string? period)
    {
        sb.Append("<span class=\"umbfy-pricing__amount\">").Append(E(amount)).Append("</span>");
        if (!string.IsNullOrWhiteSpace(period))
        {
            sb.Append("<span class=\"umbfy-pricing__period\">").Append(E(period)).Append("</span>");
        }
    }

    /// <summary>
    /// Comparison Table (0.85): plans as columns, every feature (in the order plans list them) as a row. A feature
    /// written "Storage: 10 GB" shows its value; others show included / not included (also for plans without it).
    /// </summary>
    private void AppendPricingTable(StringBuilder sb, PricingTableContent c)
    {
        IReadOnlyList<PricingComparison.Row> rows = PricingComparison.Rows(c.Plans);
        string label = string.IsNullOrWhiteSpace(c.Heading) ? VisitorTexts.Current[FormTexts.ComparePlans] : c.Heading;
        sb.Append("<div class=\"umbfy-pricing__compare\" role=\"region\" aria-label=\"").Append(E(label))
            .Append("\" tabindex=\"0\"><table class=\"umbfy-pricing__table\"><thead><tr><td class=\"umbfy-pricing__corner\"></td>");
        foreach (PricingPlan plan in c.Plans)
        {
            // A table header may not hold headings, so the plan name is a paragraph here.
            sb.Append("<th scope=\"col\" class=\"umbfy-pricing__col").Append(plan.Highlighted ? " is-highlighted" : string.Empty).Append("\">");
            if (!string.IsNullOrWhiteSpace(plan.Badge))
            {
                sb.Append("<p class=\"umbfy-badge umbfy-pricing__badge\">").Append(E(plan.Badge)).Append("</p>");
            }

            sb.Append("<p class=\"umbfy-pricing__name\">").Append(E(plan.Name)).Append("</p>");
            AppendPrice(sb, plan);
            if (!string.IsNullOrWhiteSpace(plan.Description))
            {
                sb.Append("<p class=\"umbfy-pricing__desc\">").Append(E(plan.Description)).Append("</p>");
            }

            AppendButtons(sb, plan.Buttons);
            sb.Append("</th>");
        }

        sb.Append("</tr></thead>");
        if (rows.Count > 0)
        {
            sb.Append("<tbody>");
            foreach (PricingComparison.Row row in rows)
            {
                sb.Append("<tr><th scope=\"row\">").Append(E(row.Label)).Append("</th>");
                for (int i = 0; i < c.Plans.Count; i++)
                {
                    sb.Append("<td").Append(c.Plans[i].Highlighted ? " class=\"is-highlighted\"" : string.Empty).Append('>');
                    PricingComparison.Cell cell = row.Cells[i];
                    if (cell.Value is { } value)
                    {
                        sb.Append(E(value));
                    }
                    else
                    {
                        sb.Append("<span class=\"umbfy-pricing__mark umbfy-pricing__mark--").Append(cell.Included ? "yes" : "no")
                            .Append("\" aria-hidden=\"true\"></span><span class=\"umbfy-visually-hidden\">")
                            .Append(VisitorTexts.Html(cell.Included ? FormTexts.Included : FormTexts.NotIncluded)).Append("</span>");
                    }

                    sb.Append("</td>");
                }

                sb.Append("</tr>");
            }

            sb.Append("</tbody>");
        }

        sb.Append("</table></div>");
    }

    /// <summary>
    /// Image Gallery (0.92). Grid, Featured First and Mosaic sit in columns (Grid Layout applies), Masonry keeps each
    /// image's own shape, Carousel scrolls sideways with previous / next buttons. With Open in Lightbox each image is a
    /// link to a large version: umbfy-lightbox.js shows it over the page; without JavaScript the link opens the image.
    /// </summary>
    public string RenderGallery(MarketingRenderModel<ImageGalleryContent> model)
    {
        ImageGalleryContent c = model.Content;
        string variant = GalleryLayout.Normalize(model.VariantId);
        string? ratio = GalleryLayout.Ratio(variant, c.ImageShape);
        bool carousel = variant == "carousel" && c.Items.Count > 1;
        StringBuilder sb = OpenSection(model, "image-gallery", c.HeadingLevel, c.Heading, null, c.Description);
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel\" data-umbfy-carousel>");
        }

        sb.Append("<ul class=\"umbfy-gallery__list umbfy-gallery__list--").Append(variant).Append('"');
        if (ratio is not null)
        {
            sb.Append(" style=\"--umbfy-gallery-ratio:").Append(ratio).Append('"');
        }

        if (c.EnableLightbox)
        {
            sb.Append(" data-umbfy-lightbox");
        }

        sb.Append(CarouselAttributes(model, FormTexts.Images)).Append('>');
        for (int i = 0; i < c.Items.Count; i++)
        {
            GalleryItem item = c.Items[i];
            bool lead = GalleryLayout.IsLead(variant, i);
            sb.Append("<li class=\"umbfy-gallery__item").Append(lead ? " umbfy-gallery__item--lead" : string.Empty).Append("\"><figure class=\"umbfy-gallery__figure\">");
            if (c.EnableLightbox)
            {
                // A large version (resized when the image can be), so the lightbox never loads a camera original.
                string large = Rendering.ResponsiveImages.SrcSet(item.ImageUrl) is null
                    ? item.ImageUrl
                    : Rendering.ResponsiveImages.WidthUrl(item.ImageUrl, 1920);
                sb.Append("<a class=\"umbfy-gallery__zoom\" href=\"").Append(E(large)).Append("\" data-umbfy-lightbox-item>");
            }

            string src = item.ThumbnailUrl ?? item.ImageUrl;
            sb.Append("<img src=\"").Append(E(src))
                .Append("\" alt=\"").Append(E(item.AltText ?? string.Empty)).Append('"')
                .Append(Rendering.ResponsiveImages.Attributes(src, lead ? Rendering.ResponsiveImages.Half : Rendering.ResponsiveImages.Card))
                .Append(" loading=\"lazy\" decoding=\"async\" width=\"").Append(item.Width ?? 1200)
                .Append("\" height=\"").Append(item.Height ?? 900).Append("\" />");
            if (c.EnableLightbox)
            {
                sb.Append("<span class=\"umbfy-visually-hidden\"> (").Append(VisitorTexts.Html(FormTexts.ViewLarger)).Append(")</span></a>");
            }

            if (!string.IsNullOrWhiteSpace(item.Caption))
            {
                sb.Append("<figcaption class=\"umbfy-gallery__caption\">").Append(E(item.Caption)).Append("</figcaption>");
            }

            sb.Append("</figure></li>");
        }

        sb.Append("</ul>");
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel__controls\" hidden>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-prev aria-label=\"").Append(VisitorTexts.Html(FormTexts.PreviousItems, VisitorTexts.Current[FormTexts.Images])).Append("\"><span aria-hidden=\"true\">&#8249;</span></button>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-next aria-label=\"").Append(VisitorTexts.Html(FormTexts.NextItems, VisitorTexts.Current[FormTexts.Images])).Append("\"><span aria-hidden=\"true\">&#8250;</span></button>")
                .Append("</div></div>");
        }

        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    /// <summary>
    /// Instagram Feed (0.100). Grid, carousel and masonry reuse gallery/carousel chrome. Tiles link to Instagram;
    /// captions are text-encoded. Empty feeds render a quiet placeholder (no Meta SDK).
    /// </summary>
    public string RenderInstagramFeed(MarketingRenderModel<InstagramFeedContent> model)
    {
        InstagramFeedContent c = model.Content;
        string variant = InstagramFeedLayout.Normalize(model.VariantId);
        IReadOnlyList<InstagramFeedTile> tiles = ResolveInstagramTiles(c);
        string? ratio = GalleryLayout.Ratio(variant == "masonry" ? "masonry" : "grid", c.ImageShape);
        bool carousel = variant == "carousel" && tiles.Count > 1;

        StringBuilder sb = OpenSection(model, "instagram-feed", c.HeadingLevel, c.Heading, null, c.Description);
        if (tiles.Count == 0)
        {
            // A Follow link alone is a valid call to action; the notice is only for previews with nothing at all.
            if (!AppendInstagramFollow(sb, c))
            {
                sb.Append("<p class=\"umbfy-instagram__empty\">No Instagram posts to show yet.</p>");
            }

            AppendButtons(sb, c.Buttons);
            return Close(sb, model);
        }

        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel\" data-umbfy-carousel>");
        }

        sb.Append("<ul class=\"umbfy-instagram__list umbfy-instagram__list--").Append(variant).Append('"');
        if (ratio is not null)
        {
            sb.Append(" style=\"--umbfy-instagram-ratio:").Append(ratio).Append('"');
        }

        sb.Append(CarouselAttributes(model, FormTexts.InstagramPosts)).Append('>');
        foreach (InstagramFeedTile tile in tiles)
        {
            if (!Instagram.InstagramUrlGuard.IsAllowedPermalink(tile.Permalink))
            {
                continue;
            }

            string label = string.IsNullOrWhiteSpace(tile.Caption)
                ? VisitorTexts.Current[FormTexts.InstagramView]
                : VisitorTexts.Current[FormTexts.InstagramView] + ": " + TruncateCaption(tile.Caption!, 80);
            sb.Append("<li class=\"umbfy-instagram__item");
            if (tile.IsReel)
            {
                sb.Append(" umbfy-instagram__item--reel");
            }

            sb.Append("\"><a class=\"umbfy-instagram__link\" href=\"").Append(E(tile.Permalink))
                .Append("\" target=\"_blank\" rel=\"noopener noreferrer\" aria-label=\"")
                .Append(E(label)).Append("\">");
            if (!string.IsNullOrWhiteSpace(tile.ImageUrl) && Instagram.InstagramUrlGuard.IsAllowedMediaUrl(tile.ImageUrl))
            {
                sb.Append("<img class=\"umbfy-instagram__media\" src=\"").Append(E(tile.ImageUrl))
                    .Append("\" alt=\"\" loading=\"lazy\" decoding=\"async\" width=\"640\" height=\"640\" />");
            }
            else
            {
                sb.Append("<span class=\"umbfy-instagram__media umbfy-instagram__media--placeholder\" aria-hidden=\"true\"></span>");
            }

            if (c.ShowInstagramIcon)
            {
                sb.Append("<span class=\"umbfy-instagram__badge\" aria-hidden=\"true\">IG</span>");
            }

            if (tile.IsReel && c.ShowReels)
            {
                sb.Append("<span class=\"umbfy-instagram__reel\" aria-hidden=\"true\">Reel</span>");
            }

            if (c.ShowCaptions && !string.IsNullOrWhiteSpace(tile.Caption))
            {
                sb.Append("<span class=\"umbfy-instagram__caption\">").Append(E(TruncateCaption(tile.Caption!, 140))).Append("</span>");
            }

            sb.Append("</a></li>");
        }

        sb.Append("</ul>");
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel__controls\" hidden>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-prev aria-label=\"").Append(VisitorTexts.Html(FormTexts.PreviousItems, VisitorTexts.Current[FormTexts.InstagramPosts])).Append("\"><span aria-hidden=\"true\">&#8249;</span></button>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-next aria-label=\"").Append(VisitorTexts.Html(FormTexts.NextItems, VisitorTexts.Current[FormTexts.InstagramPosts])).Append("\"><span aria-hidden=\"true\">&#8250;</span></button>")
                .Append("</div></div>");
        }

        AppendInstagramFollow(sb, c);
        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    private static IReadOnlyList<InstagramFeedTile> ResolveInstagramTiles(InstagramFeedContent c)
    {
        int take = Math.Clamp(c.MaxPosts, 1, 24);
        if (c.Items is { Count: > 0 })
        {
            return c.ShowReels ? c.Items.Take(take).ToArray() : c.Items.Where(i => !i.IsReel).Take(take).ToArray();
        }

        if (c.ManualPostUrls is not { Count: > 0 })
        {
            return [];
        }

        List<InstagramFeedTile> curated = [];
        int n = 0;
        foreach (string? url in c.ManualPostUrls)
        {
            if (n >= take || !Instagram.InstagramUrlGuard.IsCuratedPostUrl(url))
            {
                continue;
            }

            curated.Add(new InstagramFeedTile(
                Id: "manual-" + n,
                Permalink: url!,
                ImageUrl: null,
                Caption: null,
                IsReel: url!.Contains("/reel/", StringComparison.OrdinalIgnoreCase)));
            n++;
        }

        return curated;
    }

    private bool AppendInstagramFollow(StringBuilder sb, InstagramFeedContent c)
    {
        if (!c.ShowFollowButton || string.IsNullOrWhiteSpace(c.InstagramUsername))
        {
            return false;
        }

        string user = c.InstagramUsername.Trim().TrimStart('@');
        if (user.Length == 0)
        {
            return false;
        }

        string href = "https://www.instagram.com/" + Uri.EscapeDataString(user) + "/";
        sb.Append("<p class=\"umbfy-instagram__follow\"><a class=\"umbfy-btn umbfy-btn--outline\" href=\"")
            .Append(E(href)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">Follow @")
            .Append(E(user)).Append(" on Instagram</a></p>");
        return true;
    }

    private static string TruncateCaption(string value, int max) =>
        value.Length <= max ? value : value[..(max - 1)].TrimEnd() + "…";

    /// <summary>
    /// Icon List (0.93). List, Two Columns, Chips, Checklist, Icon Grid (icon above the text), Divided Rows and Side by
    /// Side (heading, introduction and buttons beside the items). Icon Style puts the icon in a tinted circle or square.
    /// </summary>
    public string RenderIconList(MarketingRenderModel<IconListContent> model)
    {
        IconListContent c = model.Content;
        string variant = IconListLayout.Normalize(model.VariantId);
        string iconStyle = IconListLayout.IconStyle(c.IconStyle, variant);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "icon-list", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (IconListLayout.IntroBeside(variant))
        {
            sb.Append("<div class=\"umbfy-icon-list__split\"><div class=\"umbfy-icon-list__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendIconListItems(sb, c, variant, iconStyle);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendIconListItems(sb, c, variant, iconStyle);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    private void AppendIconListItems(StringBuilder sb, IconListContent c, string variant, string iconStyle)
    {
        sb.Append("<ul class=\"").Append(IconListLayout.ListClasses(variant, iconStyle)).Append("\" style=\"--umbfy-cols:").Append(c.Columns).Append("\">");
        foreach (FeatureItem item in c.Items)
        {
            // 0.70: an item's own settings (background, title / text style, border, hover) apply like on Features.
            CardAppearance? look = item.Appearance;
            sb.Append("<li class=\"umbfy-icon-list__item");
            AppendItemAppearance(sb, look);
            if (!string.IsNullOrWhiteSpace(item.IconKey))
            {
                // The icon is a mask painted in currentColor, so Icon Style's circle / square sits on a wrapper.
                sb.Append("<span class=\"umbfy-icon-list__icon\" aria-hidden=\"true\"><span data-icon=\"").Append(E(item.IconKey)).Append("\"></span></span>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("strong");
            sb.Append("<div class=\"umbfy-icon-list__body\">").Append(title.Open("umbfy-icon-list__title"));
            AppendOptionalLink(sb, item.Title, item.Link);
            sb.Append(title.Close());
            if (!string.IsNullOrWhiteSpace(item.Badge))
            {
                sb.Append(" <span class=\"umbfy-badge\">").Append(E(item.Badge)).Append("</span>");
            }

            if (!string.IsNullOrWhiteSpace(item.Description))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open()).Append(E(item.Description)).Append(text.Close());
            }

            sb.Append("</div></li>");
        }

        sb.Append("</ul>");
    }

    /// <summary>
    /// Page Listing (0.91). Cards, Compact Cards and Featured First are cards in columns (Grid Layout applies); List
    /// is one page per row with a small image; Titles Only is a plain list of titles and dates. Each page's title
    /// is its link; on cards the whole card is clickable. Images, dates and excerpts can be hidden.
    /// </summary>
    public string RenderRelated(MarketingRenderModel<RelatedContentSection> model)
    {
        RelatedContentSection c = model.Content;
        string variant = PageListingLayout.Normalize(model.VariantId);
        bool images = !c.HideImages && PageListingLayout.ShowsImages(variant);
        StringBuilder sb = new();
        OpenSectionTag(sb, model with { CssClasses = model.CssClasses + " umbfy-related" }, "related-content", null);
        sb.Append("<div class=\"umbfy-container\">");
        AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
        IEnumerable<CardItem> pages = c.Items.Take(c.MaxItems);
        if (PageListingLayout.UsesCards(variant))
        {
            sb.Append("<div class=\"umbfy-card-grid__items umbfy-page-listing__items umbfy-page-listing__items--").Append(variant)
                .Append("\" style=\"--umbfy-cols:").Append(c.Columns).Append("\">");
            foreach (CardItem page in pages)
            {
                sb.Append("<article class=\"umbfy-card umbfy-page-listing__card\"><div class=\"umbfy-card__inner\">");
                if (images && !string.IsNullOrWhiteSpace(page.ImageUrl))
                {
                    AppendListingImage(sb, page, "umbfy-card__media", Rendering.ResponsiveImages.Card);
                }

                sb.Append("<div class=\"umbfy-card__body\">");
                AppendListingDate(sb, page, c.HideDates, "umbfy-eyebrow");
                sb.Append("<h3 class=\"umbfy-card__title\">");
                AppendOptionalLink(sb, page.Title, page.Link);
                sb.Append("</h3>");
                AppendListingExcerpt(sb, page, c.HideExcerpts, "umbfy-page-listing__excerpt");
                sb.Append("</div></div></article>");
            }

            sb.Append("</div>");
        }
        else if (variant == "list")
        {
            sb.Append("<ul class=\"umbfy-page-listing__list\">");
            foreach (CardItem page in pages)
            {
                bool image = images && !string.IsNullOrWhiteSpace(page.ImageUrl);
                sb.Append("<li class=\"umbfy-page-listing__row").Append(image ? " umbfy-page-listing__row--image" : string.Empty).Append("\">");
                if (image)
                {
                    AppendListingImage(sb, page, "umbfy-page-listing__thumb", Rendering.ResponsiveImages.Thumbnail);
                }

                sb.Append("<div class=\"umbfy-page-listing__body\">");
                AppendListingDate(sb, page, c.HideDates, "umbfy-page-listing__date");
                sb.Append("<h3 class=\"umbfy-page-listing__title\">");
                AppendOptionalLink(sb, page.Title, page.Link);
                sb.Append("</h3>");
                AppendListingExcerpt(sb, page, c.HideExcerpts, "umbfy-page-listing__excerpt");
                sb.Append("</div></li>");
            }

            sb.Append("</ul>");
        }
        else
        {
            sb.Append("<ul class=\"umbfy-page-listing__titles\">");
            foreach (CardItem page in pages)
            {
                sb.Append("<li class=\"umbfy-page-listing__entry\"><span class=\"umbfy-page-listing__title\">");
                AppendOptionalLink(sb, page.Title, page.Link);
                sb.Append("</span>");
                AppendListingDate(sb, page, c.HideDates, "umbfy-page-listing__date");
                sb.Append("</li>");
            }

            sb.Append("</ul>");
        }

        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    private static void AppendListingImage(StringBuilder sb, CardItem page, string cssClass, string sizes) =>
        // The title beside the image names the page, so an image without its own alt text is decorative.
        sb.Append("<img class=\"").Append(cssClass).Append("\" src=\"").Append(E(page.ImageUrl)).Append("\" alt=\"").Append(E(page.ImageAlt ?? string.Empty)).Append('"')
            .Append(Rendering.ResponsiveImages.Attributes(page.ImageUrl, sizes))
            .Append(" loading=\"lazy\" decoding=\"async\" />");

    private static void AppendListingDate(StringBuilder sb, CardItem page, bool hidden, string cssClass)
    {
        if (hidden || string.IsNullOrWhiteSpace(page.Eyebrow))
        {
            return;
        }

        sb.Append("<p class=\"").Append(cssClass).Append("\">");
        if (page.Date is { } date)
        {
            sb.Append("<time datetime=\"").Append(date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append("\">")
                .Append(E(page.Eyebrow)).Append("</time>");
        }
        else
        {
            sb.Append(E(page.Eyebrow));
        }

        sb.Append("</p>");
    }

    private static void AppendListingExcerpt(StringBuilder sb, CardItem page, bool hidden, string cssClass)
    {
        if (!hidden && !string.IsNullOrWhiteSpace(page.Description))
        {
            sb.Append("<p class=\"").Append(cssClass).Append("\">").Append(E(page.Description)).Append("</p>");
        }
    }

    /// <summary>
    /// Video Embed (0.92). Full Width and Centred put the player under the heading; Text Beside and Video First put the
    /// heading, description and buttons beside it (above it on phones). A file from Media plays in the native player;
    /// YouTube / Vimeo play in an allow-listed iframe that, with a poster, loads only when the visitor presses play.
    /// </summary>
    public string RenderVideo(MarketingRenderModel<VideoEmbedContent> model)
    {
        VideoEmbedContent c = model.Content;
        string variant = VideoLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "video-embed", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (VideoLayout.IntroBeside(variant))
        {
            sb.Append("<div class=\"umbfy-video-embed__split umbfy-video-embed__split--").Append(variant).Append("\"><div class=\"umbfy-video-embed__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendVideoPlayer(sb, c, variant);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, null, c.Description, null);
            AppendVideoPlayer(sb, c, variant);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    private static void AppendVideoPlayer(StringBuilder sb, VideoEmbedContent c, string variant)
    {
        sb.Append("<div class=\"umbfy-video-embed__media umbfy-video-embed__media--").Append(variant).Append("\">");
        if (!c.HasVideo)
        {
            // Only reached in preview: on the site a Video without a playable source is not rendered.
            sb.Append("<p class=\"umbfy-video__unavailable\">Video unavailable.</p></div>");
            return;
        }

        sb.Append("<div class=\"umbfy-video").Append(c.HasFile ? " umbfy-video--file" : string.Empty)
            .Append("\" style=\"aspect-ratio:").Append(SafeAspectRatio(c.AspectRatio)).Append("\">");
        if (c.HasFile)
        {
            AppendVideoFile(sb, c.VideoUrl!, c.PosterUrl, c.PlayerTitle);
        }
        else
        {
            AppendVideoFrame(sb, c.EmbedUrl!, c.PosterUrl, c.PlayerTitle, c.WaitsForConsent);
        }

        sb.Append("</div>");
        if (!string.IsNullOrWhiteSpace(c.Caption))
        {
            sb.Append("<p class=\"umbfy-video__caption\">").Append(E(c.Caption)).Append("</p>");
        }

        sb.Append("</div>");
    }

    /// <summary>
    /// YouTube / Vimeo in a sandboxed iframe. With a poster the player loads only when the visitor presses play
    /// (also without JavaScript): the iframe starts as a small poster page linking to the player. On a website that
    /// asks for cookie consent that is also so without a poster, on a dark background.
    /// </summary>
    private static void AppendVideoFrame(StringBuilder sb, string embedUrl, string? posterUrl, string title, bool waitsForConsent)
    {
        sb.Append("<iframe src=\"").Append(E(embedUrl)).Append('"');
        if (waitsForConsent || !string.IsNullOrWhiteSpace(posterUrl))
        {
            sb.Append(" srcdoc=\"").Append(E(PosterDocument(embedUrl, posterUrl, title))).Append('"');
        }

        sb.Append(" title=\"").Append(E(title))
            .Append("\" loading=\"lazy\" referrerpolicy=\"strict-origin-when-cross-origin\" allow=\"accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture\" allowfullscreen sandbox=\"allow-scripts allow-same-origin allow-presentation\"></iframe>");
    }

    /// <summary>A video file in the native player: nothing downloads until play when there is a poster.</summary>
    private static void AppendVideoFile(StringBuilder sb, string url, string? posterUrl, string title)
    {
        bool poster = !string.IsNullOrWhiteSpace(posterUrl);
        sb.Append("<video controls playsinline preload=\"").Append(poster ? "none" : "metadata").Append('"');
        if (poster)
        {
            sb.Append(" poster=\"").Append(E(posterUrl!)).Append('"');
        }

        sb.Append(" aria-label=\"").Append(E(title)).Append("\"><source src=\"").Append(E(url)).Append("\" type=\"")
            .Append(MediaSourceValue.VideoMimeType(url)).Append("\"></video>");
    }

    /// <summary>A carousel scrolls sideways, so keyboard users must be able to focus it (WCAG 2.1.1).</summary>
    private static string CarouselAttributes<T>(MarketingRenderModel<T> model, string key) =>
        string.Equals(model.VariantId, "carousel", StringComparison.OrdinalIgnoreCase)
            ? " tabindex=\"0\" aria-label=\"" + VisitorTexts.Html(FormTexts.ScrollSideways, VisitorTexts.Current[key]) + "\""
            : string.Empty;

    private static string PosterDocument(string embedUrl, string? posterUrl, string title)
    {
        string separator = embedUrl.Contains('?', StringComparison.Ordinal) ? "&" : "?";
        return "<style>*{margin:0;padding:0}html,body{height:100%;overflow:hidden;background:#000}"
            + "a,img{position:absolute;inset:0;width:100%;height:100%}img{object-fit:cover}"
            + "a{display:flex;align-items:center;justify-content:center;text-decoration:none}"
            // The button is positioned so it paints above the (positioned) poster image (0.83: it was hidden under it).
            + "span{position:relative;width:72px;height:72px;border-radius:50%;background:rgba(0,0,0,.65);color:#fff;font:32px/72px sans-serif;text-align:center}"
            + "a:focus-visible span,a:hover span{background:#000}</style>"
            + "<a href=\"" + E(embedUrl + separator + "autoplay=1") + "\" aria-label=\"" + VisitorTexts.Html(FormTexts.PlayVideoTitle, title) + "\">"
            + (string.IsNullOrWhiteSpace(posterUrl) ? string.Empty : "<img src=\"" + E(posterUrl) + "\" alt=\"\">")
            + "<span aria-hidden=\"true\">&#9654;</span></a>";
    }

    public string RenderTabs(MarketingRenderModel<TabsContent> model)
    {
        TabsContent c = model.Content;
        string variant = TabsLayout.Normalize(model.VariantId);
        StringBuilder sb = OpenSection(model, "tabs", c.HeadingLevel, c.Heading, null, c.Description);
        int active = Math.Clamp(c.DefaultActiveIndex, 0, Math.Max(0, c.Items.Count - 1));
        string prefix = "umbfy-" + InstanceToken(model);
        sb.Append("<div class=\"umbfy-tabs umbfy-tabs--").Append(variant).Append("\" data-umbfy-tabs>");
        sb.Append("<div role=\"tablist\" class=\"umbfy-tabs__list\"")
            .Append(TabsLayout.IsVertical(variant) ? " aria-orientation=\"vertical\"" : string.Empty)
            .Append(string.IsNullOrWhiteSpace(c.Heading) ? string.Empty : " aria-label=\"" + E(c.Heading) + "\"")
            .Append('>');
        for (int i = 0; i < c.Items.Count; i++)
        {
            TabItem tab = c.Items[i];
            bool selected = i == active;
            sb.Append("<button type=\"button\" role=\"tab\" id=\"").Append(prefix).Append("-tab-").Append(i)
                .Append("\" class=\"umbfy-tabs__tab\" aria-controls=\"").Append(E(PanelId(tab, prefix, i)))
                .Append("\" aria-selected=\"").Append(selected ? "true" : "false")
                .Append("\" tabindex=\"").Append(selected ? "0" : "-1")
                .Append("\" data-umbfy-tab>");
            if (!string.IsNullOrWhiteSpace(tab.IconKey))
            {
                sb.Append("<span class=\"umbfy-tabs__icon\" data-icon=\"").Append(E(tab.IconKey)).Append("\" aria-hidden=\"true\"></span>");
            }

            sb.Append("<span>").Append(E(tab.Label)).Append("</span></button>");
        }

        sb.Append("</div>");
        for (int i = 0; i < c.Items.Count; i++)
        {
            TabItem tab = c.Items[i];
            bool media = !string.IsNullOrWhiteSpace(tab.MediaUrl);
            // Inactive panels are hidden "until found": the browser's find-in-page still reaches them and
            // umbfy-tabs.js opens their tab. The panel is focusable so keyboard users reach plain-text content.
            sb.Append("<div role=\"tabpanel\" class=\"umbfy-tabs__panel").Append(media ? " umbfy-tabs__panel--media" : string.Empty)
                .Append("\" id=\"").Append(E(PanelId(tab, prefix, i)))
                .Append("\" aria-labelledby=\"").Append(prefix).Append("-tab-").Append(i).Append("\" tabindex=\"0\"");
            if (i != active)
            {
                sb.Append(" hidden=\"until-found\"");
            }

            sb.Append("><div class=\"umbfy-tabs__body umbfy-richtext\">").Append(SanitizeBasicHtml(tab.ContentHtml));
            AppendButtons(sb, tab.Buttons);
            sb.Append("</div>");
            if (media)
            {
                sb.Append("<div class=\"umbfy-tabs__media\"><img src=\"").Append(E(tab.MediaUrl)).Append("\" alt=\"").Append(E(tab.MediaAlt ?? string.Empty)).Append('"')
                    .Append(Rendering.ResponsiveImages.Attributes(tab.MediaUrl, Rendering.ResponsiveImages.Half))
                    .Append(" loading=\"lazy\" decoding=\"async\"></div>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div>");
        return Close(sb, model);
    }

    /// <summary>The tab's own anchor (so a link to #pricing-faq opens it), else a generated id.</summary>
    private static string PanelId(TabItem tab, string prefix, int index) =>
        string.IsNullOrWhiteSpace(tab.PanelId) ? $"{prefix}-panel-{index}" : tab.PanelId!;

    /// <summary>
    /// Team (0.91): members with photo, name (their link), role, bio and social links. Side by Side puts the
    /// heading, introduction and buttons beside the members. The list carries the style and photo shape.
    /// </summary>
    public string RenderTeam(MarketingRenderModel<TeamContent> model)
    {
        TeamContent c = model.Content;
        string variant = TeamLayout.Normalize(model.VariantId);
        string shape = TeamLayout.PhotoShape(c.PhotoShape, variant);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "team", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (TeamLayout.IntroBeside(variant))
        {
            sb.Append("<div class=\"umbfy-team__split\"><div class=\"umbfy-team__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendTeamMembers(sb, c, variant, shape);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendTeamMembers(sb, c, variant, shape);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    private void AppendTeamMembers(StringBuilder sb, TeamContent c, string variant, string shape)
    {
        sb.Append("<ul class=\"").Append(TeamLayout.ListClasses(variant, shape)).Append("\" style=\"--umbfy-cols:").Append(c.Columns).Append("\">");
        foreach (TeamMember member in c.Members)
        {
            CardAppearance? look = member.Appearance;
            sb.Append("<li class=\"umbfy-team__member");
            AppendItemAppearance(sb, look);
            if (!string.IsNullOrWhiteSpace(member.PhotoUrl))
            {
                // The name is right beside the photo, so a photo without its own alt text is decorative.
                sb.Append("<div class=\"umbfy-team__photo\"><img src=\"").Append(E(member.PhotoUrl))
                    .Append("\" alt=\"").Append(E(member.PhotoAlt ?? string.Empty)).Append('"')
                    .Append(Rendering.ResponsiveImages.Attributes(member.PhotoUrl, variant is "list" or "compact" ? Rendering.ResponsiveImages.Thumbnail : Rendering.ResponsiveImages.Card))
                    .Append(" loading=\"lazy\" decoding=\"async\" width=\"").Append(member.PhotoWidth ?? 320)
                    .Append("\" height=\"").Append(member.PhotoHeight ?? 320).Append("\" /></div>");
            }

            sb.Append("<div class=\"umbfy-team__body\">");
            UmbfyTextStyle name = look?.Title ?? new UmbfyTextStyle("h3");
            sb.Append(name.Open("umbfy-team__name"));
            AppendOptionalLink(sb, member.Name, member.Link);
            sb.Append(name.Close());
            if (!string.IsNullOrWhiteSpace(member.Role))
            {
                sb.Append("<p class=\"umbfy-team__role\">").Append(E(member.Role)).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(member.Bio))
            {
                UmbfyTextStyle bio = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(bio.Open("umbfy-team__bio")).Append(E(member.Bio)).Append(bio.Close());
            }

            AppendMemberLinks(sb, member);
            sb.Append("</div></li>");
        }

        sb.Append("</ul>");
    }

    /// <summary>
    /// A member's social links (0.91), named by platform (LinkedIn, X, GitHub…) or, for other links, by the link's
    /// own title. The accessible name says whose link it is.
    /// </summary>
    private void AppendMemberLinks(StringBuilder sb, TeamMember member)
    {
        List<(UmbfyLink Link, string Id, string Label)> links = [];
        foreach (UmbfyLinkInput input in member.SocialLinks ?? [])
        {
            UmbfyLink link = _links.Resolve(string.IsNullOrWhiteSpace(input.Label) ? input with { Label = input.Url } : input);
            if (!link.CanRender)
            {
                continue;
            }

            (string id, string label) = TeamLayout.SocialPlatform(link.Href);
            if (id is "website" or "email" or "phone" && !string.IsNullOrWhiteSpace(input.Label) &&
                !string.Equals(input.Label.Trim(), link.Href, StringComparison.OrdinalIgnoreCase))
            {
                label = input.Label.Trim();
            }

            links.Add((link, id, label));
        }

        if (links.Count == 0)
        {
            return;
        }

        sb.Append("<ul class=\"umbfy-team__links\">");
        foreach ((UmbfyLink link, string id, string label) in links)
        {
            sb.Append("<li><a class=\"umbfy-team__link umbfy-team__link--").Append(id).Append("\" href=\"").Append(E(link.Href)).Append('"');
            AppendTargetRel(sb, link);
            sb.Append(" aria-label=\"").Append(E(member.Name + ": " + label)).Append("\">").Append(E(label)).Append("</a></li>");
        }

        sb.Append("</ul>");
    }

    /// <summary>
    /// Process (0.91): an ordered list of steps, each with a marker (its icon, else its label or number). The list
    /// carries the style; Side by Side puts the heading, introduction and buttons beside the steps.
    /// </summary>
    public string RenderProcess(MarketingRenderModel<ProcessContent> model)
    {
        ProcessContent c = model.Content;
        string variant = ProcessLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "process", null);
        sb.Append("<div class=\"umbfy-container\">");
        if (ProcessLayout.IntroBeside(variant))
        {
            sb.Append("<div class=\"umbfy-process__split\"><div class=\"umbfy-process__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendSteps(sb, c, variant);
            sb.Append("</div>");
        }
        else
        {
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendSteps(sb, c, variant);
            AppendButtons(sb, c.Buttons);
        }

        return Close(sb, model);
    }

    private static void AppendSteps(StringBuilder sb, ProcessContent c, string variant)
    {
        sb.Append("<ol class=\"umbfy-process__list umbfy-process__list--").Append(variant).Append("\" style=\"--umbfy-steps:")
            .Append(Math.Clamp(c.Steps.Count, 1, 6).ToString(CultureInfo.InvariantCulture)).Append("\">");
        int index = 0;
        foreach (StepItem step in c.Steps)
        {
            index++;
            CardAppearance? look = step.Appearance;
            string label = string.IsNullOrWhiteSpace(step.StepLabel)
                ? index.ToString(CultureInfo.InvariantCulture)
                : step.StepLabel!;
            sb.Append("<li class=\"umbfy-process__step");
            AppendItemAppearance(sb, look);
            sb.Append("<span class=\"umbfy-process__marker\" aria-hidden=\"true\">");
            if (!string.IsNullOrWhiteSpace(step.IconKey))
            {
                sb.Append("<span class=\"umbfy-process__icon\" data-icon=\"").Append(E(step.IconKey)).Append("\"></span>");
            }
            else
            {
                sb.Append(E(label));
            }

            sb.Append("</span><div class=\"umbfy-process__body\">");
            if (!string.IsNullOrWhiteSpace(step.StepLabel) && !string.IsNullOrWhiteSpace(step.IconKey))
            {
                // A custom label (e.g. "Week 1") with an icon in the marker is shown above the title.
                sb.Append("<p class=\"umbfy-process__label\">").Append(E(step.StepLabel)).Append("</p>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h3");
            sb.Append(title.Open("umbfy-process__title")).Append(E(step.Title)).Append(title.Close());
            if (!string.IsNullOrWhiteSpace(step.Description))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open("umbfy-process__desc")).Append(E(step.Description)).Append(text.Close());
            }

            sb.Append("</div></li>");
        }

        sb.Append("</ol>");
    }

    /// <summary>
    /// Countdown (0.93). The timer counts to the target in the units chosen (umbfy-countdown.js ticks them; the server
    /// renders the values at request time). When it ends: the message, nothing (the block hides) or zeros. Banner and
    /// Side by Side put the heading, description and buttons beside the timer. Screen readers get the end date as
    /// text; the ticking numbers are a timer, not a live region.
    /// </summary>
    public string RenderCountdown(MarketingRenderModel<CountdownContent> model)
    {
        CountdownContent c = model.Content;
        string variant = CountdownLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "countdown", null);
        sb.Append("<div class=\"umbfy-container\">");
        bool beside = CountdownLayout.IntroBeside(variant);
        if (beside)
        {
            sb.Append("<div class=\"umbfy-countdown__split umbfy-countdown__split--").Append(variant).Append("\"><div class=\"umbfy-countdown__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendCountdownTimer(sb, c, variant);
            sb.Append("</div>");
        }
        else
        {
            // Centred like the timer (the stylesheet centres both) unless Start / End alignment is chosen.
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, "center");
            AppendCountdownTimer(sb, c, variant);
            AppendButtons(sb, c.Buttons, HeadingMarkup.SectionAlign(model.CssClasses) ?? "center");
        }

        return Close(sb, model);
    }

    public string RenderMap(MarketingRenderModel<MapContent> model)
    {
        MapContent c = model.Content;
        string variant = MapLayout.Normalize(model.VariantId);
        string provider = MapLayout.Provider(c.Provider);
        string zoom = MapLayout.Zoom(c.Zoom);
        string? address = MapLayout.AddressQuery(c.AddressLines);
        bool details = MapLayout.ShowsDetails(variant) && (c.HasDetails || c.Buttons is { Buttons.Count: > 0 });
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "map", "umbfy-map--" + variant + " umbfy-map--h-" + MapLayout.Height(c.Height));
        if (variant == "banner")
        {
            // The map runs across the whole page; the heading and details sit on a card in the page width.
            sb.Append("<div class=\"umbfy-map__layout umbfy-map__layout--banner\">");
            AppendMapCanvas(sb, c, provider, zoom, address, c.Heading);
            sb.Append("<div class=\"umbfy-container umbfy-map__over\"><div class=\"umbfy-map__card\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            if (details)
            {
                AppendMapDetails(sb, c, provider, address);
            }

            // No page-width container around the banner, so it closes its own section.
            return sb.Append("</div></div></div></section>").ToString();
        }

        sb.Append("<div class=\"umbfy-container\">");
        if (variant is "split" or "split-reverse")
        {
            sb.Append("<div class=\"umbfy-map__layout umbfy-map__layout--").Append(variant).Append("\"><div class=\"umbfy-map__card\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            if (details)
            {
                AppendMapDetails(sb, c, provider, address);
            }

            sb.Append("</div>");
            AppendMapCanvas(sb, c, provider, zoom, address, c.Heading);
            sb.Append("</div>");
            return Close(sb, model);
        }

        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
        sb.Append("<div class=\"umbfy-map__layout umbfy-map__layout--").Append(variant).Append("\">");
        AppendMapCanvas(sb, c, provider, zoom, address, c.Heading);
        if (details)
        {
            sb.Append("<div class=\"umbfy-map__card\">");
            AppendMapDetails(sb, c, provider, address);
            sb.Append("</div>");
        }
        else if (variant == "map-only")
        {
            AppendButtons(sb, c.Buttons);
        }

        sb.Append("</div>");
        return Close(sb, model);
    }

    /// <summary>
    /// The map: an allow-listed, sandboxed iframe. With "Click to load" (default) nothing loads from the provider until
    /// the visitor presses Show map (<c>umbfy-embed.js</c>); before that, and without scripts, a link opens the place in
    /// the provider's own site. No coordinates for OpenStreetMap (and no address for Google) means no map frame.
    /// </summary>
    private static void AppendMapCanvas(StringBuilder sb, MapContent c, string provider, string zoom, string? address, string? heading)
    {
        string? src = MapLayout.EmbedUrl(provider, c.Point, address, zoom, c.Language);
        if (src is null)
        {
            return;
        }

        string? open = MapLayout.OpenUrl(provider, c.Point, address, zoom);
        MapTexts texts = c.Texts ?? new MapTexts();
        string name = MapLayout.ProviderName(provider);
        string place = c.LocationName ?? (string.IsNullOrWhiteSpace(heading) ? address : heading) ?? name;
        string iframe = "<iframe class=\"umbfy-map__frame\" src=\"" + E(src) + "\" title=\"" + VisitorTexts.Html(FormTexts.MapTitle, place) + "\" loading=\"lazy\""
            + " referrerpolicy=\"strict-origin-when-cross-origin\" sandbox=\"allow-scripts allow-same-origin allow-popups allow-popups-to-escape-sandbox\""
            + " allowfullscreen></iframe>";
        sb.Append("<div class=\"umbfy-map__canvas\" data-umbfy-map-provider=\"").Append(provider).Append("\">");
        if (MapLayout.Load(c.Load) == "auto")
        {
            sb.Append(iframe).Append("</div>");
            return;
        }

        sb.Append("<div class=\"umbfy-map__placeholder umbfy-embed\" data-umbfy-embed>")
            .Append("<span class=\"umbfy-map__pin\" data-icon=\"map-pin\" aria-hidden=\"true\"></span>")
            .Append("<p class=\"umbfy-embed__notice\">").Append(E(Format(texts.Notice, name))).Append("</p>")
            .Append("<button type=\"button\" class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" data-umbfy-embed-load>").Append(E(texts.ShowMap)).Append("</button>");
        if (open is not null)
        {
            sb.Append("<a class=\"umbfy-embed__open\" href=\"").Append(E(open)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">")
                .Append(E(Format(texts.OpenIn, name))).Append("</a>");
        }

        sb.Append("<template data-umbfy-embed-template>").Append(iframe).Append("</template></div></div>");
    }

    /// <summary>A translated text with the provider name in it; a translation without (or with a broken) {0} is used as is.</summary>
    private static string Format(string text, string name)
    {
        try
        {
            return string.Format(CultureInfo.CurrentCulture, text, name);
        }
        catch (FormatException)
        {
            return text;
        }
    }

    private void AppendMapDetails(StringBuilder sb, MapContent c, string provider, string? address)
    {
        MapTexts texts = c.Texts ?? new MapTexts();
        int level = Math.Min(c.HeadingLevel + 1, 6);
        sb.Append("<div class=\"umbfy-map__details\">");
        if (c.LocationName is not null)
        {
            sb.Append("<h").Append(level).Append(" class=\"umbfy-map__name\">").Append(E(c.LocationName)).Append("</h").Append(level).Append('>');
        }

        bool email = c.Email is { } mail && mail.Contains('@', StringComparison.Ordinal) && !mail.Any(char.IsWhiteSpace);
        string? tel = c.Phone is { } phone ? TelephoneHref(phone) : null;
        if (c.AddressLines.Count > 0 || tel is not null || email)
        {
            sb.Append("<address class=\"umbfy-map__address\">");
            if (c.AddressLines.Count > 0)
            {
                sb.Append("<p class=\"umbfy-map__line\"><span data-icon=\"map-pin\" aria-hidden=\"true\"></span><span>")
                    .Append(string.Join("<br>", c.AddressLines.Select(E))).Append("</span></p>");
            }

            if (tel is not null)
            {
                sb.Append("<p class=\"umbfy-map__line\"><span data-icon=\"phone\" aria-hidden=\"true\"></span><a href=\"").Append(E(tel)).Append("\">")
                    .Append(E(c.Phone)).Append("</a></p>");
            }

            if (email)
            {
                sb.Append("<p class=\"umbfy-map__line\"><span data-icon=\"mail\" aria-hidden=\"true\"></span><a href=\"mailto:").Append(E(c.Email)).Append("\">")
                    .Append(E(c.Email)).Append("</a></p>");
            }

            sb.Append("</address>");
        }

        if (c.HoursLines.Count > 0)
        {
            sb.Append("<div class=\"umbfy-map__hours\"><p class=\"umbfy-map__label\"><span data-icon=\"clock\" aria-hidden=\"true\"></span>")
                .Append(E(texts.OpeningHours)).Append("</p><ul>");
            foreach (string line in c.HoursLines)
            {
                sb.Append("<li>").Append(E(line)).Append("</li>");
            }

            sb.Append("</ul></div>");
        }

        string? directions = c.Directions ? MapLayout.DirectionsUrl(provider, c.Point, address) : null;
        if (directions is not null || c.Buttons is { Buttons.Count: > 0 })
        {
            sb.Append("<div class=\"umbfy-map__actions\">");
            if (directions is not null)
            {
                sb.Append("<a class=\"umbfy-btn umbfy-btn--outline umbfy-map__directions\" href=\"").Append(E(directions))
                    .Append("\" target=\"_blank\" rel=\"noopener noreferrer\">").Append(E(texts.Directions))
                    .Append("<span data-icon=\"arrow-right\" aria-hidden=\"true\"></span></a>");
            }

            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
        }

        sb.Append("</div>");
    }

    private static string? TelephoneHref(string phone)
    {
        string digits = new(phone.Where(ch => char.IsDigit(ch) || ch == '+').ToArray());
        return digits.Count(char.IsDigit) >= 3 ? "tel:" + digits : null;
    }

    public string RenderEmbed(MarketingRenderModel<EmbedContent> model)
    {
        EmbedContent c = model.Content;
        if (!c.Source.Allowed)
        {
            // Never shown to visitors; editors see why in preview.
            return c.Preview
                ? "<div class=\"umbfy-container\"><p class=\"umbfy-embed__blocked\" role=\"note\">" + E("Safe Embed not shown: " + c.Source.Rejection) + "</p></div>"
                : string.Empty;
        }

        string variant = EmbedLayout.Normalize(model.VariantId);
        string size = EmbedLayout.Size(c.Size);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "embed", "umbfy-embed-block--" + variant);
        sb.Append("<div class=\"umbfy-container\">");
        if (variant == "split")
        {
            sb.Append("<div class=\"umbfy-embed-block__split\"><div class=\"umbfy-embed-block__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendEmbedFrame(sb, c, size);
            sb.Append("</div>");
            return Close(sb, model);
        }

        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, variant == "contained" ? "center" : null);
        AppendEmbedFrame(sb, c, size);
        AppendButtons(sb, c.Buttons, variant == "contained" ? HeadingMarkup.SectionAlign(model.CssClasses) ?? "center" : null);
        return Close(sb, model);
    }

    /// <summary>
    /// The approved address in a sandboxed frame. Click to load (default) keeps the frame in an inert template until the
    /// visitor presses the button (<c>umbfy-embed.js</c>); a link opens the content in a new tab without scripts.
    /// </summary>
    private static void AppendEmbedFrame(StringBuilder sb, EmbedContent c, string size)
    {
        EmbedTexts texts = c.Texts ?? new EmbedTexts();
        string? ratio = EmbedLayout.Ratio(size);
        string iframe = "<iframe class=\"umbfy-embed-frame__frame\" src=\"" + E(c.Source.Url) + "\" title=\"" + E(c.FrameTitle) + "\" loading=\"lazy\""
            + " referrerpolicy=\"strict-origin-when-cross-origin\""
            + " sandbox=\"allow-scripts allow-same-origin allow-forms allow-popups allow-popups-to-escape-sandbox allow-presentation\""
            + " allow=\"fullscreen; encrypted-media; picture-in-picture\" allowfullscreen></iframe>";
        sb.Append("<div class=\"umbfy-embed-frame umbfy-embed-frame--").Append(size).Append('"');
        if (ratio is not null)
        {
            sb.Append(" style=\"aspect-ratio: ").Append(ratio).Append('"');
        }

        sb.Append(" data-umbfy-embed-host=\"").Append(E(c.Source.Host)).Append("\">");
        if (EmbedLayout.Load(c.Load) == "auto")
        {
            sb.Append(iframe).Append("</div>");
            return;
        }

        sb.Append("<div class=\"umbfy-embed\" data-umbfy-embed>")
            .Append("<span class=\"umbfy-embed__icon\" data-icon=\"layout\" aria-hidden=\"true\"></span>")
            .Append("<p class=\"umbfy-embed__notice\">").Append(E(Format(texts.Notice, c.Source.Host ?? string.Empty))).Append("</p>")
            .Append("<button type=\"button\" class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" data-umbfy-embed-load>").Append(E(texts.Show)).Append("</button>")
            .Append("<a class=\"umbfy-embed__open\" href=\"").Append(E(c.Source.Url)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">")
            .Append(E(texts.OpenIn)).Append("</a>")
            .Append("<template data-umbfy-embed-template>").Append(iframe).Append("</template></div></div>");
    }

    /// <summary>
    /// HTML Embed (0.101): the editor's HTML and scripts in a <c>srcdoc</c> frame sandboxed without
    /// <c>allow-same-origin</c>. The code runs in an opaque origin of its own: it cannot read the site's cookies, storage,
    /// pages or backoffice, navigate the page, or open downloads (ADR-0017). Same styles, sizes and click-to-load as Safe Embed.
    /// </summary>
    public string RenderHtmlEmbed(MarketingRenderModel<HtmlEmbedContent> model)
    {
        HtmlEmbedContent c = model.Content;
        if (c.Blocked is not null || string.IsNullOrWhiteSpace(c.Html))
        {
            return c.Preview
                ? "<div class=\"umbfy-container\"><p class=\"umbfy-embed__blocked\" role=\"note\">" + E("HTML Embed not shown: " + (c.Blocked ?? "No HTML.")) + "</p></div>"
                : string.Empty;
        }

        string variant = EmbedLayout.Normalize(model.VariantId);
        string size = HtmlEmbedLayout.Size(c.Size);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "html-embed", "umbfy-embed-block--" + variant);
        sb.Append("<div class=\"umbfy-container\">");
        if (variant == "split")
        {
            sb.Append("<div class=\"umbfy-embed-block__split\"><div class=\"umbfy-embed-block__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendHtmlEmbedFrame(sb, c, size);
            sb.Append("</div>");
            return Close(sb, model);
        }

        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, variant == "contained" ? "center" : null);
        AppendHtmlEmbedFrame(sb, c, size);
        AppendButtons(sb, c.Buttons, variant == "contained" ? HeadingMarkup.SectionAlign(model.CssClasses) ?? "center" : null);
        return Close(sb, model);
    }

    private static void AppendHtmlEmbedFrame(StringBuilder sb, HtmlEmbedContent c, string size)
    {
        EmbedTexts texts = c.Texts ?? new EmbedTexts();
        string? ratio = EmbedLayout.Ratio(size);
        string iframe = "<iframe class=\"umbfy-embed-frame__frame\" data-umbfy-html-embed title=\"" + E(c.FrameTitle) + "\""
            + " srcdoc=\"" + E(HtmlEmbedLayout.Document(c.Html!)) + "\""
            + " sandbox=\"" + HtmlEmbedLayout.Sandbox + "\""
            + " referrerpolicy=\"strict-origin-when-cross-origin\" allow=\"fullscreen\"></iframe>";
        sb.Append("<div class=\"umbfy-embed-frame umbfy-embed-frame--").Append(size).Append('"');
        if (ratio is not null)
        {
            sb.Append(" style=\"aspect-ratio: ").Append(ratio).Append('"');
        }

        sb.Append('>');
        if (EmbedLayout.Load(c.Load) == "auto")
        {
            sb.Append(iframe).Append("</div>");
            return;
        }

        string from = c.Hosts.Count == 0 ? "an embedded widget" : string.Join(", ", c.Hosts.Take(3));
        sb.Append("<div class=\"umbfy-embed\" data-umbfy-embed>")
            .Append("<span class=\"umbfy-embed__icon\" data-icon=\"layout\" aria-hidden=\"true\"></span>")
            .Append("<p class=\"umbfy-embed__notice\">").Append(E(Format(texts.Notice, from))).Append("</p>")
            .Append("<button type=\"button\" class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" data-umbfy-embed-load>").Append(E(texts.Show)).Append("</button>")
            .Append("<template data-umbfy-embed-template>").Append(iframe).Append("</template></div></div>");
    }

    /// <summary>
    /// Site Map (0.102): nested lists of links inside a labelled <c>nav</c>, so screen readers can jump to it and
    /// read the depth of each page. Plain links only: it works without JavaScript and is cheap to crawl.
    /// </summary>
    public string RenderSiteMap(MarketingRenderModel<SiteMapContent> model)
    {
        SiteMapContent c = model.Content;
        string variant = SiteMapLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "site-map", "umbfy-site-map--" + variant);
        sb.Append("<div class=\"umbfy-container\">");
        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
        if (c.Pages.Count == 0)
        {
            sb.Append("<p class=\"umbfy-site-map__empty\" role=\"note\">")
              .Append(E("Site Map: no pages to list yet. Published pages appear here unless their SEO tab hides them from the site map page."))
              .Append("</p>");
        }
        else
        {
            sb.Append("<nav class=\"umbfy-site-map__nav\" aria-label=\"").Append(E(c.Heading.Length > 0 ? c.Heading : VisitorTexts.Current[FormTexts.SiteMap])).Append("\">");
            AppendSiteMapList(sb, c.Pages, 1, c.ShowDescriptions);
            sb.Append("</nav>");
        }

        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    private static void AppendSiteMapList(StringBuilder sb, IReadOnlyList<SiteMapLink> pages, int level, bool descriptions)
    {
        sb.Append("<ul class=\"umbfy-site-map__list umbfy-site-map__list--level-").Append(level).Append("\">");
        foreach (SiteMapLink page in pages)
        {
            sb.Append("<li class=\"umbfy-site-map__item\"><a class=\"umbfy-site-map__link\" href=\"").Append(E(page.Url)).Append("\">")
              .Append(E(page.Title)).Append("</a>");
            if (descriptions && !string.IsNullOrWhiteSpace(page.Description))
            {
                sb.Append("<p class=\"umbfy-site-map__description\">").Append(E(page.Description)).Append("</p>");
            }

            if (page.Children.Count > 0)
            {
                AppendSiteMapList(sb, page.Children, level + 1, descriptions);
            }

            sb.Append("</li>");
        }

        sb.Append("</ul>");
    }

    public string RenderCode(MarketingRenderModel<CodeContent> model)
    {
        CodeContent c = model.Content;
        string variant = CodeLayout.Normalize(model.VariantId);
        StringBuilder sb = new();
        OpenSectionTag(sb, model, "code", "umbfy-code-block--" + variant);
        sb.Append("<div class=\"umbfy-container\">");
        if (variant == "split")
        {
            sb.Append("<div class=\"umbfy-code-block__split\"><div class=\"umbfy-code-block__intro\">");
            AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
            AppendButtons(sb, c.Buttons);
            sb.Append("</div>");
            AppendCode(sb, c, "dark");
            sb.Append("</div>");
            return Close(sb, model);
        }

        AppendIntro(sb, model, c.HeadingLevel, c.Heading, c.Eyebrow, c.Description, null);
        AppendCode(sb, c, variant);
        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    /// <summary>
    /// The code as text: every line HTML-encoded in its own span (line numbers come from CSS), never parsed or run. The
    /// copy button (<c>umbfy-code.js</c>) copies the code's text exactly as written.
    /// </summary>
    private static void AppendCode(StringBuilder sb, CodeContent c, string theme)
    {
        if (c.Lines.Count == 0)
        {
            return;
        }

        string language = CodeLayout.Language(c.Language);
        string name = CodeLayout.LanguageName(language);
        CodeTexts texts = c.Texts ?? new CodeTexts();
        string label = string.IsNullOrWhiteSpace(c.FileName) ? name : c.FileName.Trim() + " (" + name + ")";
        sb.Append("<figure class=\"umbfy-code umbfy-code--").Append(theme);
        if (c.LineNumbers)
        {
            sb.Append(" umbfy-code--numbers");
        }

        if (c.Wrap)
        {
            sb.Append(" umbfy-code--wrap");
        }

        sb.Append("\"><figcaption class=\"umbfy-code__bar\"><span class=\"umbfy-code__label\">");
        if (!string.IsNullOrWhiteSpace(c.FileName))
        {
            sb.Append("<span class=\"umbfy-code__file\">").Append(E(c.FileName.Trim())).Append("</span>");
        }

        sb.Append("<span class=\"umbfy-code__language\">").Append(E(name)).Append("</span></span>")
            .Append("<button type=\"button\" class=\"umbfy-code__copy\" data-umbfy-copy data-umbfy-copied=\"").Append(E(texts.Copied)).Append("\">")
            .Append("<span data-icon=\"file\" aria-hidden=\"true\"></span><span class=\"umbfy-code__copy-label\">").Append(E(texts.Copy)).Append("</span></button>")
            .Append("<span class=\"umbfy-visually-hidden\" role=\"status\" data-umbfy-copy-status></span></figcaption>")
            .Append("<pre class=\"umbfy-code__pre\" role=\"group\" tabindex=\"0\" aria-label=\"").Append(E(label)).Append("\"><code class=\"language-").Append(language).Append("\">");
        for (int i = 0; i < c.Lines.Count; i++)
        {
            sb.Append("<span class=\"umbfy-code__line\">").Append(E(c.Lines[i])).Append("</span>");
            if (i < c.Lines.Count - 1)
            {
                sb.Append('\n');
            }
        }

        sb.Append("</code></pre></figure>");
    }

    private static void AppendCountdownTimer(StringBuilder sb, CountdownContent c, string variant)
    {
        if (c.TargetUtc == DateTimeOffset.MinValue)
        {
            // No (valid) target date: no timer rather than one that counts to an invented moment.
            return;
        }

        string units = CountdownLayout.Units(c.Units);
        string ended = CountdownLayout.WhenEnded(c.WhenEnded);
        TimeSpan remaining = c.TargetUtc - DateTimeOffset.UtcNow;
        bool expired = remaining <= TimeSpan.Zero;
        // "Show the message" without a message keeps the zeros (nothing else to show).
        bool message = ended == "message" && !string.IsNullOrWhiteSpace(c.ExpiredMessage);
        IReadOnlyDictionary<string, long> values = CountdownLayout.Split(expired ? TimeSpan.Zero : remaining, units);

        // role="timer" belongs on the countdown itself: on the <ul> it would replace the list role and leave the
        // unit <li> elements without a list parent (axe "listitem", WCAG 1.3.1).
        sb.Append("<div class=\"umbfy-countdown umbfy-countdown--").Append(variant).Append("\" role=\"timer\" data-umbfy-countdown=\"")
            .Append(E(c.TargetUtc.ToString("o", CultureInfo.InvariantCulture))).Append("\" data-umbfy-countdown-units=\"").Append(units).Append('"');
        if (message)
        {
            sb.Append(" data-umbfy-expired=\"").Append(E(c.ExpiredMessage)).Append('"');
        }

        if (ended == "hide")
        {
            sb.Append(" data-umbfy-countdown-hide");
        }

        sb.Append('>');
        // The end moment for screen readers (and for anyone reading the markup); visitors see the timer.
        sb.Append("<p class=\"umbfy-visually-hidden\">").Append(VisitorTexts.Html(FormTexts.CountdownEnds)).Append(" <time datetime=\"")
            .Append(c.TargetUtc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)).Append("\">")
            .Append(E(c.TargetUtc.ToString("f", CultureInfo.CurrentCulture))).Append(" UTC</time></p>");
        if (message)
        {
            sb.Append("<p class=\"umbfy-countdown__expired\" data-umbfy-countdown-expired").Append(expired ? string.Empty : " hidden").Append('>')
                .Append(E(c.ExpiredMessage)).Append("</p>");
        }

        sb.Append("<ul class=\"umbfy-countdown__units\" data-umbfy-countdown-list")
            .Append(expired && message ? " hidden" : string.Empty).Append('>');
        foreach ((string unit, long value) in values)
        {
            string label = unit switch { "days" => c.DaysLabel, "hours" => c.HoursLabel, "minutes" => c.MinutesLabel, _ => c.SecondsLabel };
            AppendCountdownUnit(sb, unit, value, label);
        }

        sb.Append("</ul></div>");
    }

    /// <summary>
    /// Schedule (0.93). List, Cards, Compact and Timeline show a heading per day when the sessions span more than
    /// one day; Day Tabs shows one day at a time (umbfy-tabs.js). A session has a time, title, optional track tag,
    /// location, description, speaker and link (on its title).
    /// </summary>
    public string RenderSchedule(MarketingRenderModel<ScheduleContent> model)
    {
        ScheduleContent c = model.Content;
        string variant = ScheduleLayout.Normalize(model.VariantId);
        StringBuilder sb = OpenSection(model, "schedule", c.HeadingLevel, c.Heading, c.Eyebrow, c.Description);
        IReadOnlyList<(string Day, IReadOnlyList<ScheduleSession> Sessions)> days = ScheduleLayout.Days(c.Sessions);
        if (variant == "days" && days.Count > 1)
        {
            (_, int sessionLevel) = ScheduleLayout.HeadingLevels(c.HeadingLevel, dayHeadings: false);
            string prefix = "umbfy-" + InstanceToken(model);
            sb.Append("<div class=\"umbfy-schedule umbfy-schedule--days\" data-umbfy-tabs>");
            sb.Append("<div role=\"tablist\" class=\"umbfy-schedule__days\"")
                .Append(string.IsNullOrWhiteSpace(c.Heading) ? string.Empty : " aria-label=\"" + E(c.Heading) + "\"").Append('>');
            for (int i = 0; i < days.Count; i++)
            {
                bool selected = i == 0;
                sb.Append("<button type=\"button\" role=\"tab\" id=\"").Append(prefix).Append("-day-").Append(i)
                    .Append("\" aria-controls=\"").Append(prefix).Append("-panel-").Append(i)
                    .Append("\" aria-selected=\"").Append(selected ? "true" : "false")
                    .Append("\" tabindex=\"").Append(selected ? "0" : "-1")
                    .Append("\" data-umbfy-tab>").Append(E(DayLabel(days[i].Day, i))).Append("</button>");
            }

            sb.Append("</div>");
            for (int i = 0; i < days.Count; i++)
            {
                sb.Append("<div role=\"tabpanel\" id=\"").Append(prefix).Append("-panel-").Append(i)
                    .Append("\" aria-labelledby=\"").Append(prefix).Append("-day-").Append(i).Append("\" tabindex=\"0\"")
                    .Append(i == 0 ? string.Empty : " hidden").Append('>');
                AppendScheduleList(sb, days[i].Sessions, variant, sessionLevel);
                sb.Append("</div>");
            }

            sb.Append("</div>");
        }
        else
        {
            // A single day needs no heading; several days get one each.
            bool dayHeadings = days.Count > 1;
            (int dayLevel, int sessionLevel) = ScheduleLayout.HeadingLevels(c.HeadingLevel, dayHeadings);
            sb.Append("<div class=\"umbfy-schedule umbfy-schedule--").Append(variant).Append("\">");
            for (int i = 0; i < days.Count; i++)
            {
                if (dayHeadings)
                {
                    sb.Append("<h").Append(dayLevel).Append(" class=\"umbfy-schedule__day\">").Append(E(DayLabel(days[i].Day, i)))
                        .Append("</h").Append(dayLevel).Append('>');
                }

                AppendScheduleList(sb, days[i].Sessions, variant, sessionLevel);
            }

            sb.Append("</div>");
        }

        AppendButtons(sb, c.Buttons);
        return Close(sb, model);

        static string DayLabel(string day, int index) => day.Length > 0 ? day : VisitorTexts.Current.Format(FormTexts.DayNumber, index + 1);
    }

    /// <summary>
    /// Case Studies (0.91): projects with image, category, title (their link), client, key result and summary.
    /// With a link the whole card is clickable. Carousel scrolls sideways with previous / next buttons.
    /// </summary>
    public string RenderCaseStudy(MarketingRenderModel<CaseStudyContent> model)
    {
        CaseStudyContent c = model.Content;
        string variant = CaseStudyLayout.Normalize(model.VariantId);
        StringBuilder sb = OpenSection(model, "case-study", c.HeadingLevel, c.Heading, c.Eyebrow, c.Description);
        bool carousel = variant == "carousel" && c.Items.Count > 1;
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel\" data-umbfy-carousel>");
        }

        sb.Append("<ul class=\"umbfy-case-study__list umbfy-case-study__list--").Append(variant).Append("\" style=\"--umbfy-cols:").Append(c.Columns).Append('"')
            .Append(CarouselAttributes(model, FormTexts.CaseStudies)).Append('>');
        foreach (CaseStudyItem item in c.Items)
        {
            CardAppearance? look = item.Appearance;
            UmbfyLink? link = item.Link is null ? null : _links.Resolve(string.IsNullOrWhiteSpace(item.Link.Label) ? item.Link with { Label = item.Title } : item.Link);
            link = link is { CanRender: true } ? link : null;
            sb.Append("<li class=\"umbfy-case-study__item").Append(link is null ? string.Empty : " umbfy-case-study__item--linked");
            AppendItemAppearance(sb, look);
            if (!string.IsNullOrWhiteSpace(item.ImageUrl))
            {
                sb.Append("<div class=\"umbfy-case-study__media\"><img src=\"").Append(E(item.ImageUrl))
                    .Append("\" alt=\"").Append(E(item.ImageAlt ?? string.Empty)).Append('"')
                    .Append(Rendering.ResponsiveImages.Attributes(item.ImageUrl, variant is "alternating" or "featured" ? Rendering.ResponsiveImages.Half : Rendering.ResponsiveImages.Card))
                    .Append(" loading=\"lazy\" decoding=\"async\" width=\"").Append(item.ImageWidth ?? 960)
                    .Append("\" height=\"").Append(item.ImageHeight ?? 640).Append("\" /></div>");
            }

            sb.Append("<div class=\"umbfy-case-study__body\">");
            if (!string.IsNullOrWhiteSpace(item.Category))
            {
                sb.Append("<p class=\"umbfy-case-study__category\">").Append(E(item.Category)).Append("</p>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h3");
            sb.Append(title.Open("umbfy-case-study__title"));
            if (link is null)
            {
                sb.Append(E(item.Title));
            }
            else
            {
                sb.Append("<a href=\"").Append(E(link.Href)).Append('"');
                AppendTargetRel(sb, link);
                AppendAriaLabel(sb, link, item.Title);
                sb.Append('>').Append(E(item.Title)).Append("</a>");
            }

            sb.Append(title.Close());
            if (!string.IsNullOrWhiteSpace(item.Client))
            {
                sb.Append("<p class=\"umbfy-case-study__client\">").Append(E(item.Client)).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(item.Result))
            {
                sb.Append("<p class=\"umbfy-case-study__result\">").Append(E(item.Result)).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(item.Summary))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open("umbfy-case-study__summary")).Append(E(item.Summary)).Append(text.Close());
            }

            sb.Append("</div></li>");
        }

        sb.Append("</ul>");
        if (carousel)
        {
            sb.Append("<div class=\"umbfy-carousel__controls\" hidden>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-prev aria-label=\"").Append(VisitorTexts.Html(FormTexts.PreviousItems, VisitorTexts.Current[FormTexts.CaseStudies])).Append("\"><span aria-hidden=\"true\">&#8249;</span></button>")
                .Append("<button type=\"button\" class=\"umbfy-carousel__button\" data-umbfy-carousel-next aria-label=\"").Append(VisitorTexts.Html(FormTexts.NextItems, VisitorTexts.Current[FormTexts.CaseStudies])).Append("\"><span aria-hidden=\"true\">&#8250;</span></button>")
                .Append("</div></div>");
        }

        AppendButtons(sb, c.Buttons);
        return Close(sb, model);
    }

    public string RenderTabsScriptTag() =>
        "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-tabs.js") + "\"></script>";

    public string RenderCountdownScriptTag() =>
        "<script type=\"module\" src=\"" + StarterKitAssets.Url("umbfy-countdown.js") + "\"></script>";

    private static void AppendCountdownUnit(StringBuilder sb, string unit, long value, string label)
    {
        sb.Append("<li class=\"umbfy-countdown__unit\" data-unit=\"").Append(unit).Append("\">")
            .Append("<span class=\"umbfy-countdown__value\" data-umbfy-countdown-value>")
            .Append(value.ToString("00", CultureInfo.InvariantCulture)).Append("</span>")
            .Append("<span class=\"umbfy-countdown__label\">").Append(E(label)).Append("</span></li>");
    }

    private void AppendScheduleList(StringBuilder sb, IEnumerable<ScheduleSession> sessions, string variant, int titleLevel)
    {
        sb.Append("<ol class=\"umbfy-schedule__list umbfy-schedule__list--").Append(variant).Append("\">");
        foreach (ScheduleSession session in sessions)
        {
            CardAppearance? look = session.Appearance;
            sb.Append("<li class=\"umbfy-schedule__session");
            AppendItemAppearance(sb, look);
            // Free text ("9:30 – 10:30"), so not a <time> element (that needs a machine-readable value).
            sb.Append("<div class=\"umbfy-schedule__time\">");
            if (!string.IsNullOrWhiteSpace(session.Time))
            {
                sb.Append(E(session.Time));
            }

            sb.Append("</div><div class=\"umbfy-schedule__body\">");
            if (!string.IsNullOrWhiteSpace(session.Tag))
            {
                sb.Append("<p class=\"umbfy-schedule__tag\"><span class=\"umbfy-badge\">").Append(E(session.Tag)).Append("</span></p>");
            }

            UmbfyTextStyle title = look?.Title ?? new UmbfyTextStyle("h" + titleLevel.ToString(CultureInfo.InvariantCulture));
            sb.Append(title.Open("umbfy-schedule__title"));
            AppendOptionalLink(sb, session.Title, session.Link);
            sb.Append(title.Close());
            if (!string.IsNullOrWhiteSpace(session.Location))
            {
                sb.Append("<p class=\"umbfy-schedule__location\">").Append(E(session.Location)).Append("</p>");
            }

            if (!string.IsNullOrWhiteSpace(session.Description))
            {
                UmbfyTextStyle text = look?.Text ?? new UmbfyTextStyle("p");
                sb.Append(text.Open("umbfy-schedule__desc")).Append(E(session.Description)).Append(text.Close());
            }

            if (!string.IsNullOrWhiteSpace(session.Speaker) || !string.IsNullOrWhiteSpace(session.SpeakerPhotoUrl))
            {
                sb.Append("<div class=\"umbfy-schedule__speaker\">");
                if (!string.IsNullOrWhiteSpace(session.SpeakerPhotoUrl))
                {
                    // The name is beside the photo, so the photo is decorative.
                    sb.Append("<img src=\"").Append(E(session.SpeakerPhotoUrl)).Append('"')
                        .Append(Rendering.ResponsiveImages.Attributes(session.SpeakerPhotoUrl, "48px", 480))
                        .Append(" alt=\"\" loading=\"lazy\" decoding=\"async\" width=\"48\" height=\"48\" />");
                }

                if (!string.IsNullOrWhiteSpace(session.Speaker))
                {
                    sb.Append("<span>").Append(E(session.Speaker)).Append("</span>");
                }

                sb.Append("</div>");
            }

            sb.Append("</div></li>");
        }

        sb.Append("</ol>");
    }

    private StringBuilder OpenSection<T>(
        MarketingRenderModel<T> model,
        string component,
        int headingLevel,
        string heading,
        string? eyebrow,
        string? description)
    {
        StringBuilder sb = new();
        OpenSectionTag(sb, model, component, null);
        sb.Append("<div class=\"umbfy-container\">");

        // A countdown is centred by its stylesheet.
        AppendIntro(sb, model, headingLevel, heading, eyebrow, description, component == "countdown" ? "center" : null);
        return sb;
    }

    private static void OpenSectionTag<T>(StringBuilder sb, MarketingRenderModel<T> model, string component, string? extraClasses)
    {
        string rtl = model.Rtl ? " rtl" : string.Empty;
        sb.Append("<section class=\"").Append(E(model.CssClasses)).Append(rtl);
        if (!string.IsNullOrEmpty(extraClasses))
        {
            sb.Append(' ').Append(extraClasses);
        }

        sb.Append('"');
        if (!string.IsNullOrWhiteSpace(model.AnchorId))
        {
            sb.Append(" id=\"").Append(E(model.AnchorId)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(model.InlineStyle))
        {
            sb.Append(" style=\"").Append(E(model.InlineStyle)).Append('"');
        }

        sb.Append(" data-umbfy-component=\"").Append(component)
            .Append("\" data-umbfy-variant=\"").Append(E(model.VariantId)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.ThemeScopeAttribute))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(model.ThemeScopeAttribute)).Append('"');
        }

        sb.Append('>');
    }

    /// <summary>Shared heading chrome (composition): eyebrow position/align, weight, line — one path for every block.</summary>
    private static void AppendIntro<T>(
        StringBuilder sb,
        MarketingRenderModel<T> model,
        int headingLevel,
        string heading,
        string? eyebrow,
        string? description,
        string? defaultAlign)
    {
        if (!model.ShowIntro)
        {
            // 0.104 (#435): the intro is off. The values stay stored; nothing is written, so no empty header or
            // spacing is left behind.
            return;
        }

        HeadingValue chrome = HeadingMarkup.FollowSection(
            model.Heading ?? HeadingMarkup.FromParts(heading, headingLevel, eyebrow),
            HeadingMarkup.SectionAlign(model.CssClasses) ?? defaultAlign);
        string? lead = string.IsNullOrWhiteSpace(description) ? null : E(description);
        sb.Append(HeadingMarkup.RenderIntro(
            chrome,
            new HeadingMarkup.Options(
                HeadingStyle: model.HeadingStyle,
                LeadStyle: model.LeadStyle,
                LeadHtml: lead,
                LeadIsEncoded: true)));
    }

    private static string Close(StringBuilder sb)
    {
        sb.Append("</div></section>");
        return sb.ToString();
    }

    /// <summary>
    /// Closes a section, writing the optional closing block (#435) first. A block without the Outro composition, or
    /// one whose outro is off or empty, closes exactly as before.
    /// </summary>
    private string Close<T>(StringBuilder sb, MarketingRenderModel<T> model)
    {
        AppendOutro(sb, model);
        sb.Append("</div></section>");
        return sb.ToString();
    }

    private void AppendOutro<T>(StringBuilder sb, MarketingRenderModel<T> model)
    {
        if (!OutroMarkup.TryOpen(sb, model.Outro, null, model.LeadStyle, HeadingMarkup.SectionAlign(model.CssClasses)))
        {
            return;
        }

        AppendButtons(sb, model.Outro!.Buttons);
        sb.Append(OutroMarkup.CloseTag);
    }

    /// <summary>Closes the opening tag after optional per-item classes/style (SK-08.13).</summary>
    private static void AppendItemAppearance(StringBuilder sb, CardAppearance? look)
    {
        if (!string.IsNullOrWhiteSpace(look?.Classes))
        {
            sb.Append(' ').Append(E(look.Classes));
        }

        sb.Append('"');
        if (!string.IsNullOrWhiteSpace(look?.Style))
        {
            sb.Append(" style=\"").Append(E(look.Style)).Append('"');
        }

        sb.Append('>');
    }

    private void AppendButtons(StringBuilder sb, UmbfyButtonGroup? group, string? align = null)
    {
        if (group is not { Buttons.Count: > 0 })
        {
            return;
        }

        ButtonGroupAppearance appearance = align is null ? ButtonGroupAppearance.SectionDefaults : ButtonGroupAppearance.SectionDefaults with { Alignment = align };
        sb.Append(_foundation.RenderButtonGroup(new UmbfyButtonGroupRenderModel(group, appearance, "umbfy-btn-group")));
    }

    private void AppendOptionalLink(StringBuilder sb, string text, UmbfyLinkInput? input)
    {
        if (input is null)
        {
            sb.Append(E(text));
            return;
        }

        // A link that cannot be resolved (unsafe scheme, no address) renders as plain text, never as href="".
        UmbfyLink link = _links.Resolve(string.IsNullOrWhiteSpace(input.Label) ? input with { Label = text } : input);
        if (!link.CanRender)
        {
            sb.Append(E(text));
            return;
        }

        sb.Append("<a href=\"").Append(E(link.Href)).Append('"');
        AppendTargetRel(sb, link);
        AppendAriaLabel(sb, link, text);
        sb.Append('>').Append(E(text)).Append("</a>");
    }

    /// <summary>
    /// 0.104 (#435): the accessible label an editor set on an item's link. Written only when it says something the
    /// visible text does not, so a label that merely repeats the link text adds no attribute. Callers that build
    /// their own aria-label (the team's social links) do not use this.
    /// </summary>
    private static void AppendAriaLabel(StringBuilder sb, UmbfyLink link, string? visibleText)
    {
        if (string.IsNullOrWhiteSpace(link.AriaLabel)
            || string.Equals(link.AriaLabel.Trim(), (visibleText ?? string.Empty).Trim(), StringComparison.Ordinal))
        {
            return;
        }

        sb.Append(" aria-label=\"").Append(E(link.AriaLabel.Trim())).Append('"');
    }

    private static void AppendTargetRel(StringBuilder sb, UmbfyLink link)
    {
        if (!string.IsNullOrWhiteSpace(link.Target))
        {
            sb.Append(" target=\"").Append(E(link.Target)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(link.Rel))
        {
            sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
        }
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);

    /// <summary>
    /// Very small allow-list sanitizer for trusted rich-text already validated upstream.
    /// Strips script/style/iframe and on* attributes; encodes unknown tags as text.
    /// </summary>
    internal static string SanitizeBasicHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        // Defensive: never allow script/iframe/object/embed, inline handlers, or script URLs.
        string stripped = Regexes.DangerousBlocks.Replace(html, string.Empty);
        stripped = Regexes.Dangerous.Replace(stripped, string.Empty);
        stripped = Regexes.OnAttr.Replace(stripped, string.Empty);
        stripped = Regexes.ScriptUrl.Replace(stripped, "$1=\"#\"");
        return stripped;
    }

    private static string InstanceToken<T>(MarketingRenderModel<T> model)
    {
        string source = string.IsNullOrWhiteSpace(model.InstanceId) ? "block" : model.InstanceId!;
        char[] buffer = new char[Math.Min(source.Length, 40)];
        int n = 0;
        foreach (char ch in source)
        {
            if (n == buffer.Length)
            {
                break;
            }

            if (char.IsAsciiLetterOrDigit(ch) || ch == '-')
            {
                buffer[n++] = char.ToLowerInvariant(ch);
            }
        }

        return n == 0 ? "block" : new string(buffer, 0, n);
    }

    /// <summary>Accepts "16/9", "16:9", "4 / 3" or a positive decimal; anything else falls back to 16/9.</summary>
    internal static string SafeAspectRatio(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "16/9";
        }

        string[] parts = value.Replace(':', '/').Replace('-', '/').Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 2 &&
            int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int w) &&
            int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int h) &&
            w is > 0 and <= 100 && h is > 0 and <= 100)
        {
            return w.ToString(CultureInfo.InvariantCulture) + "/" + h.ToString(CultureInfo.InvariantCulture);
        }

        return parts.Length == 1 &&
               decimal.TryParse(parts[0], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal ratio) &&
               ratio is > 0.1m and < 10m
            ? ratio.ToString("0.###", CultureInfo.InvariantCulture)
            : "16/9";
    }

    private static class Regexes
    {
        public static readonly System.Text.RegularExpressions.Regex DangerousBlocks = new(
            @"<(script|style|iframe|object|embed)\b[^>]*>.*?</\1\s*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.Compiled);

        public static readonly System.Text.RegularExpressions.Regex ScriptUrl = new(
            @"\b(href|src|action|formaction|xlink:href)\s*=\s*(""\s*(?:javascript|vbscript|data):[^""]*""|'\s*(?:javascript|vbscript|data):[^']*'|(?:javascript|vbscript|data):[^\s>]*)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        public static readonly System.Text.RegularExpressions.Regex Dangerous = new(
            @"</?(script|style|iframe|object|embed|link|meta|form|base)\b[^>]*>",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);

        public static readonly System.Text.RegularExpressions.Regex OnAttr = new(
            @"\son[a-z]+\s*=\s*(""[^""]*""|'[^']*'|[^\s>]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.Compiled);
    }
}
