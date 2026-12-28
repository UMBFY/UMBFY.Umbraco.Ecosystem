using UMBFY.Umbraco.StarterKit.Components;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

/// <summary>Maps the <c>umbfyContactForm</c> block to a render model with antiforgery + timing tokens.</summary>
public sealed class ContactFormBlockMapper : IUmbfyBlockMapper
{
    private static readonly HashSet<string> Variants = new(StringComparer.OrdinalIgnoreCase) { "stacked", "split", "card" };

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;
    private readonly IHttpContextAccessor _http;
    private readonly IAntiforgery _antiforgery;
    private readonly ContactFormTimingTokens _tokens;
    private readonly IEmailSender _email;
    private readonly IUmbfyFormTexts? _texts;

    public ContactFormBlockMapper(
        BlockMappingServices services,
        ISiteBuilderMarkupRenderer markup,
        IHttpContextAccessor http,
        IAntiforgery antiforgery,
        ContactFormTimingTokens tokens,
        IEmailSender email,
        IUmbfyFormTexts? texts = null)
    {
        _services = services;
        _markup = markup;
        _http = http;
        _antiforgery = antiforgery;
        _tokens = tokens;
        _email = email;
        _texts = texts;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [SiteBuilderAliases.ContactFormBlock];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        if (look.Hidden)
        {
            return null;
        }

        IPublishedElement c = context.Content;
        IPublishedContent? page = context.Render.CurrentPage;
        HttpContext? http = _http.HttpContext;
        if (page is null || http is null)
        {
            return null;
        }

        string variant = PublishedValues.Text(context.Settings, "variant")?.ToLowerInvariant() ?? "stacked";
        if (!Variants.Contains(variant))
        {
            variant = "stacked";
        }

        // Antiforgery tokens are per visitor: a page with a form must never be served from the output cache.
        Web.UmbfyOutputCachePolicy.DoNotStore(http);
        AntiforgeryTokenSet antiforgery = _antiforgery.GetAndStoreTokens(http);
        UmbfyLinkInput? privacy = PublishedValues.Link(c, "privacyLink");
        string? privacyUrl = BlockAppearanceMapper.SafeUrl(privacy?.Url);

        string instance = context.InstanceId;
        string blockToken = context.BlockKey.ToString("N");
        bool isThisForm = string.Equals(http.Request.Query["b"], blockToken, StringComparison.Ordinal);
        string? result = http.Request.Query[ContactFormFields.ResultQuery];

        HeadingValue heading = HeadingValue.Read(c, "heading");
        FormTexts texts = _texts?.For() ?? FormTexts.Default;
        ContactFormRenderModel model = new(
            heading.Text,
            PublishedValues.Text(c, "description"),
            PublishedValues.Bool(c, "showPhone"),
            PublishedValues.Bool(c, "showCompany"),
            PublishedValues.Bool(c, "showSubject"),
            PublishedValues.Text(c, "consentText"),
            privacyUrl,
            privacy?.Label ?? texts[FormTexts.PrivacyPolicy],
            PublishedValues.Text(c, "submitLabel") ?? texts[FormTexts.Send],
            PublishedValues.Text(c, "successMessage") ?? texts[FormTexts.ContactSent],
            ContactFormFields.Endpoint,
            page.Key,
            context.BlockKey,
            antiforgery.FormFieldName,
            antiforgery.RequestToken ?? string.Empty,
            _tokens.Issue(page.Key, context.BlockKey),
            variant,
            BlockMappingServices.CssClasses("contact-form", look, "umbfy-contact-form--" + variant),
            look.InlineStyle,
            look.AnchorId ?? "umbfy-form-" + instance,
            instance,
            ShowSuccess: isThisForm && result == "sent",
            ShowError: isThisForm && result == "error",
            context.Render.IsPreview,
            DeliveryConfigured: SafeCanSend(),
            NewsletterOptIn: PublishedValues.Text(c, SiteBuilderAliases.ContactNewsletterOptIn),
            HeadingStyle: Rendering.BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.HeadingStyle, heading.Element, UmbfyTextStyle.HeadingElements),
            HeadingChrome: heading,
            LeadStyle: Rendering.BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements),
            Texts: texts,
            Culture: System.Globalization.CultureInfo.CurrentUICulture.Name,
            PhoneRequired: PublishedValues.Bool(c, "phoneRequired"),
            Topics: ContactFormRules.ParseTopics(PublishedValues.Text(c, "topicOptions")),
            Details: new ContactDetails(
                PublishedValues.Text(c, "contactEmail"),
                PublishedValues.Text(c, "contactPhone"),
                PublishedValues.Text(c, "contactAddress"),
                PublishedValues.Text(c, "openingHours")));

        return new UmbfyBlockView(null, "ContactForm", variant, model, () => _markup.RenderContactForm(model));
    }

    private bool SafeCanSend()
    {
        try
        {
            return _email.CanSendRequiredEmail();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }
}
