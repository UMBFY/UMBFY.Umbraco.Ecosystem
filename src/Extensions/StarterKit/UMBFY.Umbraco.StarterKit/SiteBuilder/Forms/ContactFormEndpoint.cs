using System.Net;
using System.Text;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Mail;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.Email;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;

public static class ContactFormEndpointExtensions
{
    public static IEndpointRouteBuilder MapUmbfyContactForm(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
            ContactFormFields.Endpoint,
            (Delegate)((HttpContext http) => http.RequestServices.GetRequiredService<ContactFormSubmissionHandler>().HandleAsync(http)));
        return endpoints;
    }
}

/// <summary>
/// Handles contact form posts: antiforgery, honeypot, signed timing token, per-visitor rate limit,
/// validation, storage and email. The recipient is always read from published content on the
/// server — nothing posted by the browser can change where a submission is delivered.
/// </summary>
public sealed class ContactFormSubmissionHandler
{
    private readonly IAntiforgery _antiforgery;
    private readonly ContactFormTimingTokens _tokens;
    private readonly IMemoryCache _cache;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IPublishedContentCache _contentCache;
    private readonly IFormSubmissionStore _store;
    private readonly IEmailSender _email;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly IOptions<GlobalSettings> _global;
    private readonly IUmbfySiteSettingsService _siteSettings;
    private readonly ILogger<ContactFormSubmissionHandler> _logger;
    private readonly TimeProvider _time;
    private readonly Marketing.INewsletterService? _newsletter;
    private readonly IUmbfyFormTexts? _texts;

    public ContactFormSubmissionHandler(
        IAntiforgery antiforgery,
        ContactFormTimingTokens tokens,
        IMemoryCache cache,
        IUmbracoContextFactory umbracoContextFactory,
        IPublishedContentCache contentCache,
        IFormSubmissionStore store,
        IEmailSender email,
        IOptions<StarterKitOptions> options,
        IOptions<GlobalSettings> global,
        IUmbfySiteSettingsService siteSettings,
        ILogger<ContactFormSubmissionHandler> logger,
        TimeProvider? time = null,
        Marketing.INewsletterService? newsletter = null,
        IUmbfyFormTexts? texts = null)
    {
        _antiforgery = antiforgery;
        _tokens = tokens;
        _cache = cache;
        _umbracoContextFactory = umbracoContextFactory;
        _contentCache = contentCache;
        _store = store;
        _email = email;
        _options = options;
        _global = global;
        _siteSettings = siteSettings;
        _logger = logger;
        _time = time ?? TimeProvider.System;
        _newsletter = newsletter;
        _texts = texts;
    }

    public async Task<IResult> HandleAsync(HttpContext http)
    {
        bool wantsJson = WantsJson(http.Request);
        if (!http.Request.HasFormContentType)
        {
            return Fail(wantsJson, null, StatusCodes.Status415UnsupportedMediaType, "Unsupported request.");
        }

        IFormCollection form = await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false);
        // 0.90: messages in the language the form was rendered in.
        FormTexts texts = _texts?.For(UmbfyFormTexts.Culture(form[ContactFormFields.Language])) ?? FormTexts.Default;
        if (!await _antiforgery.IsRequestValidAsync(http).ConfigureAwait(false))
        {
            return Fail(wantsJson, null, StatusCodes.Status400BadRequest, texts[FormTexts.SessionExpired]);
        }

        if (!Guid.TryParseExact(form[ContactFormFields.Page], "N", out Guid pageKey) ||
            !Guid.TryParseExact(form[ContactFormFields.Block], "N", out Guid blockKey))
        {
            return Fail(wantsJson, null, StatusCodes.Status400BadRequest, texts[FormTexts.Unavailable]);
        }

        StarterKitFormOptions options = _options.Value.Forms;
        using UmbracoContextReference umbraco = _umbracoContextFactory.EnsureUmbracoContext();
        IPublishedContent? page = await _contentCache.GetByIdAsync(pageKey).ConfigureAwait(false);
        IPublishedElement? block = page is null ? null : FindBlock(page, blockKey);
        if (page is null || block is null)
        {
            return Fail(wantsJson, null, StatusCodes.Status404NotFound, texts[FormTexts.Unavailable]);
        }

        string returnUrl = ReturnUrl(page, blockKey);
        string? thankYou = ThankYouUrl(block);

        // Bots: honeypot filled or the form was submitted impossibly fast → pretend success, store nothing.
        if (!string.IsNullOrEmpty(form[ContactFormFields.Honeypot]))
        {
            return Success(wantsJson, returnUrl, block, texts, thankYou);
        }

        TimingTokenResult timing = _tokens.Validate(form[ContactFormFields.Timing], pageKey, blockKey, options.MinimumFillSeconds);
        if (timing == TimingTokenResult.TooFast)
        {
            return Success(wantsJson, returnUrl, block, texts, thankYou);
        }

        if (timing != TimingTokenResult.Valid)
        {
            return Fail(wantsJson, returnUrl, StatusCodes.Status400BadRequest, texts[FormTexts.Expired]);
        }

        if (!TryConsumeRateLimit(http, options))
        {
            return Fail(wantsJson, returnUrl, StatusCodes.Status429TooManyRequests, texts[FormTexts.TooMany]);
        }

        IReadOnlyList<string> topics = ContactFormRules.ParseTopics(PublishedValues.Text(block, "topicOptions"));
        bool phoneRequired = PublishedValues.Bool(block, "phoneRequired");

        ContactFormInput input = new(
            Clean(form[ContactFormFields.Name]) ?? string.Empty,
            Clean(form[ContactFormFields.Email]) ?? string.Empty,
            PublishedValues.Bool(block, "showPhone") || phoneRequired ? Clean(form[ContactFormFields.Phone]) : null,
            PublishedValues.Bool(block, "showCompany") ? Clean(form[ContactFormFields.Company]) : null,
            PublishedValues.Bool(block, "showSubject") || topics.Count > 0 ? Clean(form[ContactFormFields.Subject]) : null,
            Clean(form[ContactFormFields.Message], keepNewLines: true) ?? string.Empty,
            string.Equals(form[ContactFormFields.Consent], "true", StringComparison.OrdinalIgnoreCase));

        ContactFormRules rules = new(PublishedValues.Text(block, "consentText") is not null, phoneRequired, topics);
        IReadOnlyDictionary<string, string> errors = ContactFormValidator.Validate(input, rules, texts);
        if (errors.Count > 0)
        {
            return wantsJson
                ? Results.Json(new { ok = false, errors }, statusCode: StatusCodes.Status422UnprocessableEntity)
                : Results.Redirect(returnUrl.Replace("umbfy-form=sent", "umbfy-form=error", StringComparison.Ordinal), permanent: false);
        }

        UmbfySiteSettings site = await _siteSettings.ForPageAsync(page).ConfigureAwait(false);
        IPublishedContent root = site.Home;
        FormSubmission submission = new(
            Guid.NewGuid(),
            _time.GetUtcNow().UtcDateTime,
            root.Key,
            page.Key,
            blockKey,
            FormName(page, block),
            input.Name,
            input.Email,
            input.Phone,
            input.Company,
            input.Subject,
            input.Message,
            input.Consent,
            FormSubmissionStatus.Pending);

        bool stored = false;
        if (options.StoreSubmissions)
        {
            try
            {
                await _store.SaveAsync(submission, http.RequestAborted).ConfigureAwait(false);
                stored = true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Could not store contact form submission {Key}", submission.Key);
            }
        }

        string status = await DeliverAsync(submission, block, site, options).ConfigureAwait(false);
        if (stored)
        {
            try
            {
                await _store.UpdateDeliveryStatusAsync(submission.Key, status).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Could not update delivery status for submission {Key}", submission.Key);
            }
        }

        await AlsoSubscribeAsync(http, form, page, block, blockKey, site, input).ConfigureAwait(false);

        if (!stored && status != FormSubmissionStatus.Sent)
        {
            // The enquiry is neither stored nor sent: tell the visitor rather than silently dropping it.
            return Fail(wantsJson, returnUrl, StatusCodes.Status503ServiceUnavailable, texts[FormTexts.EmailUs]);
        }

        return Success(wantsJson, returnUrl, block, texts, thankYou);
    }

    /// <summary>
    /// "Also send me the newsletter": only when the block offers it, the visitor ticked it and the
    /// website has a newsletter list. The enquiry itself never depends on this succeeding.
    /// </summary>
    private async Task AlsoSubscribeAsync(
        HttpContext http,
        IFormCollection form,
        IPublishedContent page,
        IPublishedElement block,
        Guid blockKey,
        UmbfySiteSettings site,
        ContactFormInput input)
    {
        string? optIn = PublishedValues.Text(block, SiteBuilderAliases.ContactNewsletterOptIn);
        if (_newsletter is null || optIn is null ||
            !string.Equals(form[Marketing.NewsletterBlockFields.AlsoSubscribe], "true", StringComparison.OrdinalIgnoreCase) ||
            Marketing.NewsletterTargetValue.Resolve(null, site.Values) is not { } target)
        {
            return;
        }

        string[] names = input.Name.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        try
        {
            await _newsletter.SubscribeAsync(
                    new Marketing.NewsletterRequest(
                        target.ToTarget(["contact-form"]),
                        input.Email,
                        names.ElementAtOrDefault(0),
                        names.ElementAtOrDefault(1),
                        optIn,
                        null,
                        PublishedContentCompat.DisplayName(page),
                        Marketing.NewsletterBlockFields.Attribution(form),
                        site.Home.Key,
                        page.Key,
                        blockKey,
                        Marketing.NewsletterSignupSource.ContactForm,
                        http.Connection.RemoteIpAddress?.ToString(),
                        http.Request.Cookies["hubspotutk"]),
                    http.RequestAborted)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Contact form newsletter signup failed for submission on {Page}", page.Key);
        }
    }

    private async Task<string> DeliverAsync(FormSubmission s, IPublishedElement block, UmbfySiteSettings site, StarterKitFormOptions options)
    {
        string siteName = site.SiteName;
        string[] to = ContactFormValidator.Recipients(PublishedValues.Text(block, "recipientEmail"));
        if (to.Length == 0)
        {
            to = ContactFormValidator.Recipients(site.NotificationEmail);
        }

        if (to.Length == 0)
        {
            to = ContactFormValidator.Recipients(options.DefaultRecipient);
        }

        if (to.Length == 0)
        {
            return FormSubmissionStatus.NoRecipient;
        }

        string? from = options.FromAddress ?? _global.Value.Smtp?.From;
        if (!_email.CanSendRequiredEmail() || !ContactFormValidator.IsEmail(from))
        {
            return FormSubmissionStatus.NotConfigured;
        }

        string subject = $"New enquiry from {siteName}: {s.Subject ?? s.Name}";
        if (subject.Length > 200)
        {
            subject = subject[..200];
        }

        try
        {
            EmailMessage message = new(from!, to, null, null, [s.Email], subject.ReplaceLineEndings(" "), BuildBody(s, siteName), isBodyHtml: true, attachments: null);
            await EmailSenderCompat.SendAsync(_email, message, "UmbfyContactForm").ConfigureAwait(false);
            return FormSubmissionStatus.Sent;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Contact form email for submission {Key} could not be sent", s.Key);
            return FormSubmissionStatus.Failed;
        }
    }

    internal static string BuildBody(FormSubmission s, string siteName)
    {
        static string E(string? v) => WebUtility.HtmlEncode(v ?? string.Empty);
        StringBuilder sb = new();
        sb.Append("<h2 style=\"font-family:sans-serif\">New enquiry from ").Append(E(siteName)).Append("</h2><table style=\"font-family:sans-serif;border-collapse:collapse\">");
        void Row(string label, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                sb.Append("<tr><th style=\"text-align:left;padding:4px 12px 4px 0;vertical-align:top\">").Append(E(label)).Append("</th><td style=\"padding:4px 0\">")
                    .Append(E(value).ReplaceLineEndings("<br>")).Append("</td></tr>");
            }
        }

        Row("Form", s.FormName);
        Row("Name", s.Name);
        Row("Email", s.Email);
        Row("Phone", s.Phone);
        Row("Company", s.Company);
        Row("Subject", s.Subject);
        Row("Message", s.Message);
        Row("Consent", s.Consent ? "Yes" : null);
        sb.Append("</table><p style=\"font-family:sans-serif;color:#666\">Reply to this email to answer ").Append(E(s.Name)).Append(".</p>");
        return sb.ToString();
    }

    private bool TryConsumeRateLimit(HttpContext http, StarterKitFormOptions options)
    {
        string ip = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        string key = "umbfy:form-rate:" + ip;
        int max = Math.Max(1, options.MaxSubmissionsPerWindow);
        lock (_cache)
        {
            int count = _cache.TryGetValue(key, out int existing) ? existing : 0;
            if (count >= max)
            {
                return false;
            }

            _cache.Set(key, count + 1, TimeSpan.FromMinutes(Math.Max(1, options.RateLimitWindowMinutes)));
            return true;
        }
    }

    /// <summary>Finds a block element by key in a page's Block Grid (including areas) or Block List.</summary>
    internal static IPublishedElement? FindBlock(IPublishedContent page, Guid blockKey)
    {
        object? raw = PublishedValues.Raw(page, SiteBuilderAliases.BlocksProperty);
        return raw switch
        {
            BlockGridModel grid => FindInGrid(grid, blockKey),
            BlockListModel list => list.FirstOrDefault(i => i.Content.Key == blockKey)?.Content
                                   ?? list.Select(i => EmbeddedBlocks.Find(i.Content, blockKey)).FirstOrDefault(f => f is not null),
            _ => null,
        };
    }

    internal static IPublishedElement? FindInGrid(IEnumerable<BlockGridItem> items, Guid key)
    {
        foreach (BlockGridItem item in items)
        {
            if (item.Content.Key == key)
            {
                return item.Content;
            }

            // A form inside a block (Hero › Split with Form) posts its own key.
            if (EmbeddedBlocks.Find(item.Content, key) is { } embedded)
            {
                return embedded;
            }

            foreach (BlockGridArea area in item.Areas)
            {
                if (FindInGrid(area, key) is { } found)
                {
                    return found;
                }
            }
        }

        return null;
    }

    private static string FormName(IPublishedContent page, IPublishedElement block)
    {
        string name = PublishedContentCompat.DisplayName(page);
        string heading = HeadingValue.Read(block, "heading").Text;
        return heading.Length == 0 ? name : name + " — " + heading;
    }

    private static string ReturnUrl(IPublishedContent page, Guid blockKey)
    {
        string url;
        try
        {
            url = page.Url();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            url = "/";
        }

        if (string.IsNullOrWhiteSpace(url) || url == "#" || !url.StartsWith('/'))
        {
            url = "/";
        }

        string instance = "b" + blockKey.ToString("N")[..10];
        return url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") +
               ContactFormFields.ResultQuery + "=sent&b=" + blockKey.ToString("N") + "#umbfy-form-" + instance;
    }

    /// <summary>
    /// Success: the Thank-you Page when the block has one (0.90; script and no-script alike), else the form's own
    /// thank-you message.
    /// </summary>
    private static IResult Success(bool json, string returnUrl, IPublishedElement block, FormTexts texts, string? thankYou) =>
        json
            ? Results.Json(new { ok = true, message = PublishedValues.Text(block, "successMessage") ?? texts[FormTexts.ContactSent], redirect = thankYou })
            : Results.Redirect(thankYou ?? returnUrl, permanent: false);

    /// <summary>The block's Thank-you Page as a safe local or http(s) URL, or null.</summary>
    internal static string? ThankYouUrl(IPublishedElement block) =>
        Rendering.BlockAppearanceMapper.SafeUrl(PublishedValues.Link(block, SiteBuilderAliases.ThankYouPage)?.Url);

    private static IResult Fail(bool json, string? returnUrl, int status, string message) =>
        json || returnUrl is null
            ? Results.Json(new { ok = false, message }, statusCode: status)
            : Results.Redirect(returnUrl.Replace("umbfy-form=sent", "umbfy-form=error", StringComparison.Ordinal), permanent: false);

    private static bool WantsJson(HttpRequest request) =>
        request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);

    internal static string? Clean(string? value, bool keepNewLines = false)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        StringBuilder sb = new(value.Length);
        foreach (char ch in value.Trim())
        {
            if (char.IsControl(ch) && !(keepNewLines && ch is '\n' or '\r' or '\t'))
            {
                continue;
            }

            sb.Append(ch);
        }

        string cleaned = sb.ToString().Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }
}

/// <summary>
/// <see cref="IEmailSender.SendAsync(EmailMessage, string)"/> has different overloads on Umbraco 17
/// (2 and 3 parameters) and 18 (4 parameters), so the call is bound at runtime to whichever exists.
/// </summary>
internal static class EmailSenderCompat
{
    private static readonly System.Reflection.MethodInfo? Send = typeof(IEmailSender).GetMethods()
        .Where(m => m.Name == nameof(IEmailSender.SendAsync))
        .Where(m =>
        {
            System.Reflection.ParameterInfo[] p = m.GetParameters();
            return p.Length >= 2 && p[0].ParameterType == typeof(EmailMessage) && p[1].ParameterType == typeof(string);
        })
        .OrderByDescending(m => m.GetParameters().Length)
        .FirstOrDefault();

    public static Task SendAsync(IEmailSender sender, EmailMessage message, string emailType)
    {
        if (Send is null)
        {
            throw new InvalidOperationException("No compatible IEmailSender.SendAsync overload was found.");
        }

        object?[] args = Send.GetParameters()
            .Select((p, i) => i switch
            {
                0 => message,
                1 => emailType,
                _ => p.ParameterType == typeof(bool) ? false : p.HasDefaultValue ? p.DefaultValue : null,
            })
            .ToArray();
        return (Task)Send.Invoke(sender, args)!;
    }
}
