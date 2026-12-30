using UMBFY.Umbraco.StarterKit.Components;
using System.Net;
using System.Text;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;

/// <summary>Section / column layout model. Area HTML is already rendered (and sanitized per block).</summary>
public sealed record LayoutBlockRenderModel(
    string Kind,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string ThemeScope,
    string LayoutClasses,
    IReadOnlyList<string> AreasHtml)
{
    /// <summary>
    /// The registry variant this block shows: a Columns design (<c>two-equal</c>, <c>three-equal</c>, …) or the
    /// Section Container's <c>default</c>, written as <c>data-umbfy-variant</c> like every other component.
    /// </summary>
    public string? VariantId { get; init; }
}

public sealed record ImageBlockRenderModel(
    UmbfyImage Image,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string? Caption,
    UmbfyLink? Link,
    string AspectRatio,
    bool Rounded);

public sealed record SpacerBlockRenderModel(string Size, bool ShowDivider);

/// <summary>Deterministic markup for Site Builder layout/utility blocks (fallback when no Razor view exists).</summary>
public interface ISiteBuilderMarkupRenderer
{
    string RenderLayout(LayoutBlockRenderModel model);

    string RenderImage(ImageBlockRenderModel model);

    string RenderSpacer(SpacerBlockRenderModel model);

    string RenderContactForm(Forms.ContactFormRenderModel model);

    string RenderNewsletter(Marketing.NewsletterRenderModel model) => string.Empty;
}

public sealed class SiteBuilderMarkupRenderer : ISiteBuilderMarkupRenderer
{
    public string RenderLayout(LayoutBlockRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(model.CssClasses)).Append('"');
        AppendCommon(sb, model.AnchorId, model.InlineStyle);
        sb.Append(" data-umbfy-component=\"").Append(E(model.Kind)).Append('"');
        if (!string.IsNullOrWhiteSpace(model.VariantId))
        {
            sb.Append(" data-umbfy-variant=\"").Append(E(model.VariantId)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(model.ThemeScope))
        {
            sb.Append(" data-umbfy-theme=\"").Append(E(model.ThemeScope)).Append('"');
        }

        sb.Append("><div class=\"umbfy-container\">");
        if (model.Kind == "section")
        {
            sb.Append("<div class=\"umbfy-stack\">").Append(model.AreasHtml.FirstOrDefault() ?? string.Empty).Append("</div>");
        }
        else
        {
            sb.Append("<div class=\"").Append(E(model.LayoutClasses)).Append("\">");
            foreach (string area in model.AreasHtml)
            {
                sb.Append("<div class=\"umbfy-columns__col umbfy-stack\">").Append(area).Append("</div>");
            }

            sb.Append("</div>");
        }

        sb.Append("</div></section>");
        return sb.ToString();
    }

    public string RenderImage(ImageBlockRenderModel model)
    {
        StringBuilder sb = new();
        sb.Append("<figure class=\"").Append(E(model.CssClasses)).Append('"');
        AppendCommon(sb, model.AnchorId, model.InlineStyle);
        sb.Append(" data-umbfy-component=\"image\">");

        string img = "<img class=\"umbfy-image__img" + (model.Rounded ? " umbfy-rounded" : string.Empty) +
                     "\" src=\"" + E(model.Image.Url) + "\" alt=\"" + E(model.Image.Alt) + "\"" +
                     Components.Rendering.ResponsiveImages.Attributes(model.Image.Url, Components.Rendering.ResponsiveImages.Full, model.Image.Width) +
                     (model.Image.Width is int w && model.Image.Height is int h ? $" width=\"{w}\" height=\"{h}\"" : string.Empty) +
                     " loading=\"lazy\" decoding=\"async\" />";
        sb.Append("<div class=\"umbfy-image__frame umbfy-ratio-").Append(E(model.AspectRatio)).Append("\">");
        if (model.Link is { CanRender: true } link)
        {
            sb.Append("<a href=\"").Append(E(link.Href)).Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(E(link.Target)).Append('"');
            }

            if (!string.IsNullOrEmpty(link.Rel))
            {
                sb.Append(" rel=\"").Append(E(link.Rel)).Append('"');
            }

            sb.Append('>').Append(img).Append("</a>");
        }
        else
        {
            sb.Append(img);
        }

        sb.Append("</div>");
        if (!string.IsNullOrWhiteSpace(model.Caption))
        {
            sb.Append("<figcaption class=\"umbfy-image__caption\">").Append(E(model.Caption)).Append("</figcaption>");
        }

        sb.Append("</figure>");
        return sb.ToString();
    }

    public string RenderSpacer(SpacerBlockRenderModel model) =>
        "<div class=\"umbfy-block umbfy-spacer umbfy-spacer--" + E(model.Size) + "\" aria-hidden=\"true\">" +
        (model.ShowDivider ? "<hr class=\"umbfy-divider\" />" : string.Empty) + "</div>";

    public string RenderContactForm(Forms.ContactFormRenderModel m)
    {
        string id = m.InstanceId;
        Forms.FormTexts t = m.Texts ?? Forms.FormTexts.Default;
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(m.CssClasses)).Append('"');
        AppendCommon(sb, m.AnchorId, m.InlineStyle);
        sb.Append("><div class=\"umbfy-container\"><div class=\"umbfy-contact-form__layout\">");

        bool details = m.Details is { Any: true };
        if (!string.IsNullOrWhiteSpace(m.Heading) || !string.IsNullOrWhiteSpace(m.Description) || details)
        {
            sb.Append("<div class=\"umbfy-contact-form__intro\">");
            if (!string.IsNullOrWhiteSpace(m.Heading))
            {
                sb.Append(IntroHeading(m.Heading, m.HeadingChrome, m.HeadingStyle, "umbfy-contact-form__heading"));
            }

            if (!string.IsNullOrWhiteSpace(m.Description))
            {
                UmbfyTextStyle lead = m.LeadStyle ?? new UmbfyTextStyle("p");
                sb.Append(lead.Open("umbfy-contact-form__description")).Append(E(m.Description)).Append(lead.Close());
            }

            if (details)
            {
                AppendContactDetails(sb, m.Details!, t);
            }

            sb.Append("</div>");
        }

        sb.Append("<div class=\"umbfy-contact-form__panel\">");
        if (m.IsPreview && !m.DeliveryConfigured)
        {
            sb.Append("<div class=\"umbfy-preview-note\" role=\"note\">Email sending is not configured yet. Submissions are still saved — see UMBFY › Starter Kit › Form submissions. Configure Umbraco:CMS:Global:Smtp to receive them by email.</div>");
        }

        if (m.ShowSuccess)
        {
            sb.Append("<div class=\"umbfy-contact-form__status umbfy-contact-form__status--success\" role=\"status\">")
                .Append(E(m.SuccessMessage)).Append("</div></div></div></div></section>");
            return sb.ToString();
        }

        sb.Append("<div class=\"umbfy-contact-form__status").Append(m.ShowError ? " umbfy-contact-form__status--error" : string.Empty)
            .Append("\" role=\"status\" aria-live=\"polite\" tabindex=\"-1\"").Append(m.ShowError ? string.Empty : " hidden").Append('>')
            .Append(m.ShowError ? E(t[Forms.FormTexts.SendFailed]) : string.Empty)
            .Append("</div>");

        sb.Append("<form class=\"umbfy-contact-form__form\" method=\"post\" action=\"").Append(E(m.ActionUrl))
            .Append("\" data-umbfy-contact-form data-success=\"").Append(E(m.SuccessMessage)).Append('"');
        AppendMessages(sb, t);
        sb.Append('>');
        Hidden(sb, m.AntiforgeryFieldName, m.AntiforgeryToken);
        Hidden(sb, Forms.ContactFormFields.Timing, m.TimingToken);
        Hidden(sb, Forms.ContactFormFields.Page, m.PageKey.ToString("N"));
        Hidden(sb, Forms.ContactFormFields.Block, m.BlockKey.ToString("N"));
        if (!string.IsNullOrWhiteSpace(m.Culture))
        {
            Hidden(sb, Forms.ContactFormFields.Language, m.Culture);
        }

        // Honeypot: invisible to people, irresistible to bots.
        sb.Append("<div class=\"umbfy-hp\" aria-hidden=\"true\"><label>Leave this empty<input type=\"text\" name=\"")
            .Append(Forms.ContactFormFields.Honeypot).Append("\" tabindex=\"-1\" autocomplete=\"off\" /></label></div>");

        sb.Append("<div class=\"umbfy-form-grid\">");
        Field(sb, id, Forms.ContactFormFields.Name, t[Forms.FormTexts.Name], "text", "name", required: true, Forms.ContactFormValidator.MaxName);
        Field(sb, id, Forms.ContactFormFields.Email, t[Forms.FormTexts.Email], "email", "email", required: true, Forms.ContactFormValidator.MaxEmail);
        if (m.ShowPhone || m.PhoneRequired)
        {
            Field(sb, id, Forms.ContactFormFields.Phone, t[Forms.FormTexts.Phone], "tel", "tel", required: m.PhoneRequired, Forms.ContactFormValidator.MaxPhone);
        }

        if (m.ShowCompany)
        {
            Field(sb, id, Forms.ContactFormFields.Company, t[Forms.FormTexts.Company], "text", "organization", required: false, Forms.ContactFormValidator.MaxCompany);
        }

        if (m.Topics is { Count: > 0 } topics)
        {
            // Topic Options: a required choice; the server accepts only these values.
            string topicId = id + "-" + Forms.ContactFormFields.Subject;
            sb.Append("<div class=\"umbfy-field umbfy-field--wide\"><label for=\"").Append(topicId).Append("\">").Append(E(t[Forms.FormTexts.Topic]))
                .Append(" <span class=\"umbfy-field__required\" aria-hidden=\"true\">*</span></label><select id=\"").Append(topicId)
                .Append("\" name=\"").Append(Forms.ContactFormFields.Subject).Append("\" required aria-describedby=\"").Append(topicId)
                .Append("-error\"><option value=\"\">").Append(E(t[Forms.FormTexts.TopicPlaceholder])).Append("</option>");
            foreach (string topic in topics)
            {
                sb.Append("<option>").Append(E(topic)).Append("</option>");
            }

            sb.Append("</select><p class=\"umbfy-field__error\" id=\"").Append(topicId).Append("-error\" hidden></p></div>");
        }
        else if (m.ShowSubject)
        {
            Field(sb, id, Forms.ContactFormFields.Subject, t[Forms.FormTexts.Subject], "text", "off", required: false, Forms.ContactFormValidator.MaxSubject, wide: true);
        }

        string messageId = id + "-" + Forms.ContactFormFields.Message;
        sb.Append("<div class=\"umbfy-field umbfy-field--wide\"><label for=\"").Append(messageId).Append("\">").Append(E(t[Forms.FormTexts.Message]))
            .Append(" <span class=\"umbfy-field__required\" aria-hidden=\"true\">*</span></label>")
            .Append("<textarea id=\"").Append(messageId).Append("\" name=\"").Append(Forms.ContactFormFields.Message)
            .Append("\" rows=\"6\" required maxlength=\"").Append(Forms.ContactFormValidator.MaxMessage)
            .Append("\" aria-describedby=\"").Append(messageId).Append("-error\"></textarea>")
            .Append("<p class=\"umbfy-field__error\" id=\"").Append(messageId).Append("-error\" hidden></p></div>");

        if (!string.IsNullOrWhiteSpace(m.ConsentText))
        {
            string consentId = id + "-" + Forms.ContactFormFields.Consent;
            sb.Append("<div class=\"umbfy-field umbfy-field--wide umbfy-field--check\"><input type=\"checkbox\" id=\"").Append(consentId)
                .Append("\" name=\"").Append(Forms.ContactFormFields.Consent).Append("\" value=\"true\" required aria-describedby=\"")
                .Append(consentId).Append("-error\" /><label for=\"").Append(consentId).Append("\">").Append(E(m.ConsentText)).Append("</label>");
            if (!string.IsNullOrWhiteSpace(m.PrivacyUrl))
            {
                sb.Append(" <a href=\"").Append(E(m.PrivacyUrl)).Append("\">").Append(E(m.PrivacyLabel)).Append("</a>");
            }

            sb.Append("<p class=\"umbfy-field__error\" id=\"").Append(consentId).Append("-error\" hidden></p></div>");
        }

        if (!string.IsNullOrWhiteSpace(m.NewsletterOptIn))
        {
            string optInId = id + "-" + Marketing.NewsletterBlockFields.AlsoSubscribe;
            sb.Append("<div class=\"umbfy-field umbfy-field--wide umbfy-field--check\"><input type=\"checkbox\" id=\"").Append(optInId)
                .Append("\" name=\"").Append(Marketing.NewsletterBlockFields.AlsoSubscribe).Append("\" value=\"true\" /><label for=\"")
                .Append(optInId).Append("\">").Append(E(m.NewsletterOptIn)).Append("</label></div>");
        }

        sb.Append("</div><div class=\"umbfy-contact-form__actions\"><button class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" type=\"submit\">")
            .Append(E(m.SubmitLabel)).Append("</button></div></form></div></div></div></section>");
        return sb.ToString();
    }

    public string RenderNewsletter(Marketing.NewsletterRenderModel m)
    {
        string id = m.InstanceId;
        Forms.FormTexts t = m.Texts ?? Forms.FormTexts.Default;
        StringBuilder sb = new();
        sb.Append("<section class=\"").Append(E(m.CssClasses)).Append('"');
        AppendCommon(sb, m.AnchorId, m.InlineStyle);
        sb.Append("><div class=\"umbfy-container\"><div class=\"umbfy-newsletter__layout\">");
        if (!string.IsNullOrWhiteSpace(m.Heading) || !string.IsNullOrWhiteSpace(m.Description))
        {
            sb.Append("<div class=\"umbfy-newsletter__intro\">");
            if (!string.IsNullOrWhiteSpace(m.Heading))
            {
                sb.Append(IntroHeading(m.Heading, m.HeadingChrome, m.HeadingStyle, "umbfy-newsletter__heading"));
            }

            if (!string.IsNullOrWhiteSpace(m.Description))
            {
                UmbfyTextStyle lead = m.LeadStyle ?? new UmbfyTextStyle("p");
                sb.Append(lead.Open("umbfy-newsletter__description")).Append(E(m.Description)).Append(lead.Close());
            }

            sb.Append("</div>");
        }

        sb.Append("<div class=\"umbfy-newsletter__panel\">");
        if (m.IsPreview && m.PreviewProblem is not null)
        {
            sb.Append("<div class=\"umbfy-preview-note\" role=\"note\">").Append(E(m.PreviewProblem)).Append(" Visitors don't see this form until then.</div>");
        }

        if (m.Result == "sent")
        {
            sb.Append("<div class=\"umbfy-newsletter__status umbfy-newsletter__status--success\" role=\"status\">")
                .Append(E(m.SuccessMessage)).Append("</div></div></div></div></section>");
            return sb.ToString();
        }

        string? error = m.Result switch
        {
            "rejected" => t[Forms.FormTexts.NewsletterRejected],
            "error" => t[Forms.FormTexts.NewsletterError],
            _ => null,
        };
        sb.Append("<div class=\"umbfy-newsletter__status").Append(error is null ? string.Empty : " umbfy-newsletter__status--error")
            .Append("\" role=\"status\" aria-live=\"polite\" tabindex=\"-1\"").Append(error is null ? " hidden" : string.Empty).Append('>')
            .Append(E(error)).Append("</div>");

        sb.Append("<form class=\"umbfy-newsletter__form\" method=\"post\" action=\"").Append(E(m.ActionUrl))
            .Append("\" data-umbfy-newsletter data-success=\"").Append(E(m.SuccessMessage)).Append('"');
        AppendMessages(sb, t);
        sb.Append('>');
        Hidden(sb, Forms.ContactFormFields.Timing, m.TimingToken);
        Hidden(sb, Forms.ContactFormFields.Page, m.PageKey.ToString("N"));
        Hidden(sb, Forms.ContactFormFields.Block, m.BlockKey.ToString("N"));
        if (!string.IsNullOrWhiteSpace(m.Culture))
        {
            Hidden(sb, Forms.ContactFormFields.Language, m.Culture);
        }

        if (m.SourceKey is { } source)
        {
            Hidden(sb, Marketing.NewsletterBlockFields.Source, source.ToString("N"));
        }

        sb.Append("<div class=\"umbfy-hp\" aria-hidden=\"true\"><label>Leave this empty<input type=\"text\" name=\"")
            .Append(Forms.ContactFormFields.Honeypot).Append("\" tabindex=\"-1\" autocomplete=\"off\" /></label></div>");

        sb.Append("<div class=\"umbfy-newsletter__fields\">");
        if (m.NameFields is "first" or "full")
        {
            Field(sb, id, Marketing.NewsletterBlockFields.FirstName, t[Forms.FormTexts.FirstName], "text", "given-name", required: false, Forms.ContactFormValidator.MaxName);
        }

        if (m.NameFields == "full")
        {
            Field(sb, id, Marketing.NewsletterBlockFields.LastName, t[Forms.FormTexts.LastName], "text", "family-name", required: false, Forms.ContactFormValidator.MaxName);
        }

        Field(sb, id, Marketing.NewsletterBlockFields.Email, t[Forms.FormTexts.Email], "email", "email", required: true, Forms.ContactFormValidator.MaxEmail);
        sb.Append("<div class=\"umbfy-newsletter__actions\"><button class=\"" + StyleRegistry.ThemeDefaultButtonClasses + "\" type=\"submit\">")
            .Append(E(m.ButtonLabel)).Append("</button></div></div>");

        if (!string.IsNullOrWhiteSpace(m.ConsentText))
        {
            string consentId = id + "-" + Marketing.NewsletterBlockFields.Consent;
            sb.Append("<div class=\"umbfy-field umbfy-field--check\"><input type=\"checkbox\" id=\"").Append(consentId)
                .Append("\" name=\"").Append(Marketing.NewsletterBlockFields.Consent).Append("\" value=\"true\" required aria-describedby=\"")
                .Append(consentId).Append("-error\" /><label for=\"").Append(consentId).Append("\">").Append(E(m.ConsentText)).Append("</label>");
            if (!string.IsNullOrWhiteSpace(m.PrivacyUrl))
            {
                sb.Append(" <a href=\"").Append(E(m.PrivacyUrl)).Append("\">").Append(E(m.PrivacyLabel)).Append("</a>");
            }

            sb.Append("<p class=\"umbfy-field__error\" id=\"").Append(consentId).Append("-error\" hidden></p></div>");
        }

        sb.Append("</form></div></div></div></section>");
        return sb.ToString();
    }

    /// <summary>Form heading: the Heading editor's element and decoration, or the Heading Style when one is set.</summary>
    private static string IntroHeading(string? text, HeadingValue? chrome, UmbfyTextStyle? style, string headingClass)
    {
        if (chrome is not null)
        {
            return Components.Rendering.HeadingMarkup.RenderBlockHeading(chrome, style, headingClass);
        }

        UmbfyTextStyle tag = style ?? new UmbfyTextStyle("h2");
        return tag.Open(headingClass) + E(text) + tag.Close();
    }

    private static void Hidden(StringBuilder sb, string name, string value) =>
        sb.Append("<input type=\"hidden\" name=\"").Append(E(name)).Append("\" value=\"").Append(E(value)).Append("\" />");

    private static void Field(StringBuilder sb, string instance, string name, string label, string type, string autocomplete, bool required, int maxLength, bool wide = false)
    {
        string id = instance + "-" + name;
        sb.Append("<div class=\"umbfy-field").Append(wide ? " umbfy-field--wide" : string.Empty).Append("\"><label for=\"").Append(id).Append("\">").Append(E(label));
        if (required)
        {
            sb.Append(" <span class=\"umbfy-field__required\" aria-hidden=\"true\">*</span>");
        }

        sb.Append("</label><input id=\"").Append(id).Append("\" name=\"").Append(name).Append("\" type=\"").Append(type)
            .Append("\" autocomplete=\"").Append(autocomplete).Append("\" maxlength=\"").Append(maxLength).Append('"')
            .Append(required ? " required" : string.Empty)
            .Append(" aria-describedby=\"").Append(id).Append("-error\" />")
            .Append("<p class=\"umbfy-field__error\" id=\"").Append(id).Append("-error\" hidden></p></div>");
    }

    /// <summary>
    /// Messages umbfy-forms.js shows while validating and sending (0.90), in the page's language. Only the ones the
    /// site has translated are written; the script has the English defaults.
    /// </summary>
    private static void AppendMessages(StringBuilder sb, Forms.FormTexts t)
    {
        foreach ((string attribute, string key) in FormMessageAttributes)
        {
            if (t.Own(key) is { } text)
            {
                sb.Append(" data-msg-").Append(attribute).Append("=\"").Append(E(text)).Append('"');
            }
        }
    }

    private static readonly (string Attribute, string Key)[] FormMessageAttributes =
    [
        ("required", Forms.FormTexts.Required),
        ("email", Forms.FormTexts.InvalidEmail),
        ("long", Forms.FormTexts.TooLong),
        ("tick", Forms.FormTexts.TickBox),
        ("choose", Forms.FormTexts.ChooseTopic),
        ("error", Forms.FormTexts.GenericError),
        ("network", Forms.FormTexts.NetworkError),
    ];

    /// <summary>Contact details (0.90): email and phone as links, address and hours with their line breaks.</summary>
    private static void AppendContactDetails(StringBuilder sb, Forms.ContactDetails d, Forms.FormTexts t)
    {
        sb.Append("<ul class=\"umbfy-contact-form__details\" aria-label=\"").Append(E(t[Forms.FormTexts.ContactDetails])).Append("\">");
        if (!string.IsNullOrWhiteSpace(d.Email) && Forms.ContactFormValidator.IsEmail(d.Email.Trim()))
        {
            sb.Append("<li class=\"umbfy-contact-form__detail umbfy-contact-form__detail--email\"><span class=\"umbfy-contact-form__detail-icon\" data-icon=\"mail\" aria-hidden=\"true\"></span>")
                .Append("<a href=\"mailto:").Append(E(d.Email.Trim())).Append("\">").Append(E(d.Email.Trim())).Append("</a></li>");
        }

        if (!string.IsNullOrWhiteSpace(d.Phone))
        {
            sb.Append("<li class=\"umbfy-contact-form__detail umbfy-contact-form__detail--phone\"><span class=\"umbfy-contact-form__detail-icon\" data-icon=\"phone\" aria-hidden=\"true\"></span>");
            string? tel = Forms.ContactDetails.TelHref(d.Phone);
            if (tel is null)
            {
                sb.Append("<span>").Append(E(d.Phone.Trim())).Append("</span></li>");
            }
            else
            {
                sb.Append("<a href=\"").Append(E(tel)).Append("\">").Append(E(d.Phone.Trim())).Append("</a></li>");
            }
        }

        foreach ((string? value, string kind, string icon) in new[] { (d.Address, "address", "map-pin"), (d.Hours, "hours", "clock") })
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                sb.Append("<li class=\"umbfy-contact-form__detail umbfy-contact-form__detail--").Append(kind)
                    .Append("\"><span class=\"umbfy-contact-form__detail-icon\" data-icon=\"").Append(icon).Append("\" aria-hidden=\"true\"></span><span>")
                    .Append(E(value.Trim()).ReplaceLineEndings("<br>")).Append("</span></li>");
            }
        }

        sb.Append("</ul>");
    }

    private static void AppendCommon(StringBuilder sb, string? anchor, string? style)
    {
        if (!string.IsNullOrWhiteSpace(anchor))
        {
            sb.Append(" id=\"").Append(E(anchor)).Append('"');
        }

        if (!string.IsNullOrWhiteSpace(style))
        {
            sb.Append(" style=\"").Append(E(style)).Append('"');
        }
    }

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}

/// <summary>Section, Two Columns and Three Columns layout blocks (Block Grid areas).</summary>
public sealed class LayoutBlockMapper : IUmbfyBlockMapper
{
    /// <summary>
    /// The Two Columns block's stored ratios and the Columns component variant each one is (#265). The registry
    /// describes designs; the block stores the ratio. The showcase writes the same pairs the other way round.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> RatioVariants = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["50-50"] = "two-equal",
        ["33-67"] = "thirty-seventy",
        ["67-33"] = "seventy-thirty",
        ["25-75"] = "twenty-five-seventy-five",
        ["75-25"] = "seventy-five-twenty-five",
    };

    /// <summary>The Three Columns block is the Columns component's <c>three-equal</c> variant.</summary>
    internal const string ThreeColumnsVariant = "three-equal";

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;

    public LayoutBlockMapper(BlockMappingServices services, ISiteBuilderMarkupRenderer markup)
    {
        _services = services;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } =
    [
        SiteBuilderAliases.SectionBlock,
        SiteBuilderAliases.TwoColumnsBlock,
        SiteBuilderAliases.ThreeColumnsBlock,
    ];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden)
        {
            return null;
        }

        IPublishedElement? s = context.Settings;
        (string kind, string folder, string[] areas) = context.ContentTypeAlias switch
        {
            SiteBuilderAliases.TwoColumnsBlock => ("two-columns", "TwoColumns", new[] { SiteBuilderAliases.AreaLeft, SiteBuilderAliases.AreaRight }),
            SiteBuilderAliases.ThreeColumnsBlock => ("three-columns", "ThreeColumns", new[] { SiteBuilderAliases.AreaFirst, SiteBuilderAliases.AreaSecond, SiteBuilderAliases.AreaThird }),
            _ => ("section", "Section", new[] { SiteBuilderAliases.AreaContent }),
        };

        string[] html = areas.Select(context.Area).ToArray();
        if (html.All(string.IsNullOrWhiteSpace) && !context.Render.IsPreview)
        {
            return null;
        }

        List<string> layout = ["umbfy-columns", "umbfy-columns--" + areas.Length];
        string variant = kind == "three-columns" ? ThreeColumnsVariant : "default";
        if (kind == "two-columns")
        {
            string ratio = PublishedValues.Text(s, "ratio") ?? "50-50";
            ratio = RatioVariants.ContainsKey(ratio) ? ratio : "50-50";
            layout.Add("umbfy-columns--" + ratio);
            variant = RatioVariants[ratio];
        }

        string valign = PublishedValues.Text(s, "verticalAlign")?.ToLowerInvariant() ?? "start";
        layout.Add("umbfy-valign-" + (valign is "start" or "center" or "end" or "stretch" ? valign : "start"));
        if (PublishedValues.Bool(s, "reverseOnMobile"))
        {
            layout.Add("umbfy-columns--reverse-mobile");
        }

        // The variant class names the design, as on every other component (it was always "default" here, so the
        // browser acceptance pass could not tell the Columns designs apart).
        BlockAppearance classes = look with { VariantId = variant };
        LayoutBlockRenderModel model = new(
            kind,
            BlockMappingServices.CssClasses(kind, classes, "umbfy-layout"),
            look.InlineStyle,
            look.AnchorId,
            context.Render.ThemeScope,
            string.Join(' ', layout),
            html)
        {
            VariantId = variant,
        };

        return new UmbfyBlockView(null, folder, "default", model, () => _markup.RenderLayout(model));
    }
}

/// <summary>Image and Spacer utility blocks.</summary>
public sealed class UtilityBlockMapper : IUmbfyBlockMapper
{
    private static readonly HashSet<string> AspectRatios = new(StringComparer.OrdinalIgnoreCase)
    {
        "auto", "1-1", "4-3", "3-2", "16-9", "21-9", "3-4",
    };

    private static readonly HashSet<string> SpacerSizes = new(StringComparer.OrdinalIgnoreCase)
    {
        "small", "medium", "large", "extra-large",
    };

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;

    public UtilityBlockMapper(BlockMappingServices services, ISiteBuilderMarkupRenderer markup)
    {
        _services = services;
        _markup = markup;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } =
    [
        SiteBuilderAliases.ImageBlock,
        SiteBuilderAliases.SpacerBlock,
    ];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        IPublishedElement c = context.Content;
        if (context.ContentTypeAlias == SiteBuilderAliases.SpacerBlock)
        {
            string size = PublishedValues.Text(c, "size")?.ToLowerInvariant() ?? "medium";
            SpacerBlockRenderModel spacer = new(SpacerSizes.Contains(size) ? size : "medium", PublishedValues.Bool(c, "showDivider"));
            return new UmbfyBlockView(null, "Spacer", "default", spacer, () => _markup.RenderSpacer(spacer));
        }

        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        UmbfyImage? image = _services.Media.Image(c, "image", PublishedValues.Text(c, "altText"));
        if (look.Hidden || image is null)
        {
            return null;
        }

        UmbfyLinkInput? linkInput = PublishedValues.Link(c, "link");
        UmbfyLink? link = linkInput is null ? null : _services.Links.Resolve(linkInput);
        string ratio = PublishedValues.Text(c, "aspectRatio")?.ToLowerInvariant().Replace(':', '-').Replace('/', '-') ?? "auto";

        ImageBlockRenderModel model = new(
            image,
            BlockMappingServices.CssClasses("image", look, "umbfy-image"),
            look.InlineStyle,
            look.AnchorId,
            PublishedValues.Text(c, "caption"),
            link,
            AspectRatios.Contains(ratio) ? ratio : "auto",
            PublishedValues.Bool(c, "rounded"));

        return new UmbfyBlockView(null, "Image", "default", model, () => _markup.RenderImage(model));
    }
}
