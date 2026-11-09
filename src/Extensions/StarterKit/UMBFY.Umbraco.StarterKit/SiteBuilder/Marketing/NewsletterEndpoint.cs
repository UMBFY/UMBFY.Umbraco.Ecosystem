using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

public static class NewsletterEndpointExtensions
{
    public static IEndpointRouteBuilder MapUmbfyNewsletter(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
            NewsletterBlockFields.Endpoint,
            (Delegate)((HttpContext http) => http.RequestServices.GetRequiredService<NewsletterSubmissionHandler>().HandleAsync(http)));
        return endpoints;
    }
}

/// <summary>
/// Handles Newsletter Signup posts: honeypot, signed timing token, per-visitor rate limit, validation,
/// then <see cref="INewsletterService"/>. The connection and list always come from published content
/// (the block, then the website's settings), never from the post.
/// </summary>
public sealed class NewsletterSubmissionHandler
{
    private readonly ContactFormTimingTokens _tokens;
    private readonly IMemoryCache _cache;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IPublishedContentCache _contentCache;
    private readonly IUmbfySiteSettingsService _sites;
    private readonly INewsletterService _newsletter;
    private readonly IOptions<StarterKitOptions> _options;
    private readonly IUmbfyFormTexts? _texts;

    public NewsletterSubmissionHandler(
        ContactFormTimingTokens tokens,
        IMemoryCache cache,
        IUmbracoContextFactory umbracoContextFactory,
        IPublishedContentCache contentCache,
        IUmbfySiteSettingsService sites,
        INewsletterService newsletter,
        IOptions<StarterKitOptions> options,
        IUmbfyFormTexts? texts = null)
    {
        _tokens = tokens;
        _cache = cache;
        _umbracoContextFactory = umbracoContextFactory;
        _contentCache = contentCache;
        _sites = sites;
        _newsletter = newsletter;
        _options = options;
        _texts = texts;
    }

    public async Task<IResult> HandleAsync(HttpContext http)
    {
        bool json = http.Request.Headers.Accept.Any(a => a?.Contains("application/json", StringComparison.OrdinalIgnoreCase) == true);
        if (!http.Request.HasFormContentType)
        {
            return Fail(json, null, StatusCodes.Status415UnsupportedMediaType, "Unsupported request.");
        }

        IFormCollection form = await http.Request.ReadFormAsync(http.RequestAborted).ConfigureAwait(false);
        // 0.90: messages in the language the form was rendered in.
        FormTexts texts = _texts?.For(UmbfyFormTexts.Culture(form[ContactFormFields.Language])) ?? FormTexts.Default;
        if (!Guid.TryParseExact(form[ContactFormFields.Page], "N", out Guid pageKey) ||
            !Guid.TryParseExact(form[ContactFormFields.Block], "N", out Guid blockKey))
        {
            return Fail(json, null, StatusCodes.Status400BadRequest, texts[FormTexts.Unavailable]);
        }

        using UmbracoContextReference umbraco = _umbracoContextFactory.EnsureUmbracoContext();
        IPublishedContent? page = await _contentCache.GetByIdAsync(pageKey).ConfigureAwait(false);
        IPublishedElement? block = page is null ? null : ContactFormSubmissionHandler.FindBlock(page, blockKey);
        UmbfySiteSettings? site = page is null ? null : await _sites.ForPageAsync(page).ConfigureAwait(false);
        if (block is null && site is not null && Guid.TryParseExact(form[NewsletterBlockFields.Source], "N", out Guid sourceKey))
        {
            block = await FooterBlockAsync(site, sourceKey, blockKey).ConfigureAwait(false);
        }

        if (page is null || site is null || block is null || !string.Equals(block.ContentType.Alias, SiteBuilderAliases.NewsletterBlock, StringComparison.Ordinal))
        {
            return Fail(json, null, StatusCodes.Status404NotFound, texts[FormTexts.Unavailable]);
        }

        NewsletterTargetValue? target = NewsletterTargetValue.Resolve(block, site.Values);
        string returnUrl = ReturnUrl(page, blockKey);
        string? thankYou = ContactFormSubmissionHandler.ThankYouUrl(block);
        string success = target?.DoubleOptIn == true
            ? PublishedValues.Text(block, "confirmMessage") ?? texts[FormTexts.NewsletterConfirm]
            : PublishedValues.Text(block, "successMessage") ?? texts[FormTexts.NewsletterThanks];

        // Bots: honeypot filled or posted impossibly fast → pretend success, do nothing.
        if (!string.IsNullOrEmpty(form[ContactFormFields.Honeypot]) ||
            _tokens.Validate(form[ContactFormFields.Timing], pageKey, blockKey, _options.Value.Forms.MinimumFillSeconds) == TimingTokenResult.TooFast)
        {
            return Success(json, returnUrl, success, thankYou);
        }

        if (_tokens.Validate(form[ContactFormFields.Timing], pageKey, blockKey, 0) != TimingTokenResult.Valid)
        {
            return Fail(json, returnUrl, StatusCodes.Status400BadRequest, texts[FormTexts.Expired]);
        }

        if (target is null)
        {
            return Fail(json, returnUrl, StatusCodes.Status503ServiceUnavailable, texts[FormTexts.NewsletterUnavailable]);
        }

        string? email = ContactFormSubmissionHandler.Clean(form[NewsletterBlockFields.Email]);
        string? first = ContactFormSubmissionHandler.Clean(form[NewsletterBlockFields.FirstName]);
        string? last = ContactFormSubmissionHandler.Clean(form[NewsletterBlockFields.LastName]);
        string? consentText = PublishedValues.Text(block, "consentText");
        Dictionary<string, string> errors = new(StringComparer.Ordinal);
        if (!ContactFormValidator.IsEmail(email))
        {
            errors[NewsletterBlockFields.Email] = texts[FormTexts.InvalidEmail];
        }

        if (first is { Length: > ContactFormValidator.MaxName } || last is { Length: > ContactFormValidator.MaxName })
        {
            errors[NewsletterBlockFields.FirstName] = texts[FormTexts.TooLong];
        }

        if (consentText is not null && !string.Equals(form[NewsletterBlockFields.Consent], "true", StringComparison.OrdinalIgnoreCase))
        {
            errors[NewsletterBlockFields.Consent] = texts[FormTexts.TickBox];
        }

        if (errors.Count > 0)
        {
            return json
                ? Results.Json(new { ok = false, errors }, statusCode: StatusCodes.Status422UnprocessableEntity)
                : Results.Redirect(Result(returnUrl, "error"), permanent: false);
        }

        StarterKitMarketingOptions marketing = _options.Value.Marketing;
        if (!TryConsumeRateLimit(http, marketing))
        {
            return Fail(json, returnUrl, StatusCodes.Status429TooManyRequests, texts[FormTexts.TooMany]);
        }

        NewsletterSubmitOutcome outcome = await _newsletter.SubscribeAsync(
                new NewsletterRequest(
                    target.ToTarget(),
                    email!,
                    first,
                    last,
                    consentText,
                    AbsoluteUrl(page),
                    PublishedContentCompat.DisplayName(page),
                    NewsletterBlockFields.Attribution(form),
                    site.Home.Key,
                    page.Key,
                    blockKey,
                    NewsletterSignupSource.Newsletter,
                    http.Connection.RemoteIpAddress?.ToString(),
                    http.Request.Cookies["hubspotutk"]),
                http.RequestAborted)
            .ConfigureAwait(false);

        return outcome switch
        {
            NewsletterSubmitOutcome.Accepted => Success(json, returnUrl, success, thankYou),
            NewsletterSubmitOutcome.Rejected => json
                ? Results.Json(new { ok = false, errors = new Dictionary<string, string> { [NewsletterBlockFields.Email] = texts[FormTexts.NewsletterRejected] } }, statusCode: StatusCodes.Status422UnprocessableEntity)
                : Results.Redirect(Result(returnUrl, "rejected"), permanent: false),
            _ => Fail(json, returnUrl, StatusCodes.Status503ServiceUnavailable, texts[FormTexts.NewsletterUnavailable]),
        };
    }

    private bool TryConsumeRateLimit(HttpContext http, StarterKitMarketingOptions options)
    {
        string key = "umbfy:newsletter-rate:" + (http.Connection.RemoteIpAddress?.ToString() ?? "unknown");
        int max = Math.Max(1, options.MaxSignupsPerWindow);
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

    /// <summary>
    /// A footer signup (SK-08.4.5) lives on a Footer node or the Website Settings of the page's own site
    /// (or its Global Defaults). Anything else is refused, so a post can't borrow another site's list.
    /// </summary>
    private async Task<IPublishedElement?> FooterBlockAsync(UmbfySiteSettings site, Guid sourceKey, Guid blockKey)
    {
        IPublishedContent? source = await _contentCache.GetByIdAsync(sourceKey).ConfigureAwait(false);
        if (source is null)
        {
            return null;
        }

        IPublishedContent?[] owners = [site.Values.SiteSettings, site.Values.GlobalDefaults];
        bool isFooter = string.Equals(source.ContentType.Alias, SiteBuilderAliases.FooterDocumentType, StringComparison.Ordinal);
        bool belongs = owners.OfType<IPublishedContent>().Any(owner =>
            PublishedContentCompat.SameAs(source, owner) ||
            (isFooter && source.AncestorsOrSelf().Any(a => PublishedContentCompat.SameAs(a, owner))));
        if (!belongs)
        {
            return null;
        }

        if (PublishedValues.Raw(source, SiteBuilderAliases.FooterNewsletter) is global::Umbraco.Cms.Core.Models.Blocks.BlockListModel list &&
            list.FirstOrDefault(i => i.Content.Key == blockKey)?.Content is { } signup)
        {
            return signup;
        }

        // A Newsletter block placed in a custom footer (Footer Layout, SK-08.6).
        return PublishedValues.Raw(source, Footers.FooterBuilderAliases.FooterLayout) is global::Umbraco.Cms.Core.Models.Blocks.BlockGridModel grid
            ? ContactFormSubmissionHandler.FindInGrid(grid, blockKey)
            : null;
    }

    private static string? AbsoluteUrl(IPublishedContent page)
    {
        try
        {
            return page.Url(mode: global::Umbraco.Cms.Core.Models.PublishedContent.UrlMode.Absolute);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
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

        return url + (url.Contains('?', StringComparison.Ordinal) ? "&" : "?") +
               NewsletterBlockFields.ResultQuery + "=sent&b=" + blockKey.ToString("N") + "#umbfy-newsletter-b" + blockKey.ToString("N")[..10];
    }

    private static string Result(string returnUrl, string result) =>
        returnUrl.Replace(NewsletterBlockFields.ResultQuery + "=sent", NewsletterBlockFields.ResultQuery + "=" + result, StringComparison.Ordinal);

    /// <summary>Success: the Thank-you Page when the block has one (0.90), else the signup's own message.</summary>
    private static IResult Success(bool json, string returnUrl, string message, string? thankYou) =>
        json ? Results.Json(new { ok = true, message, redirect = thankYou }) : Results.Redirect(thankYou ?? returnUrl, permanent: false);

    private static IResult Fail(bool json, string? returnUrl, int status, string message) =>
        json || returnUrl is null
            ? Results.Json(new { ok = false, message }, statusCode: status)
            : Results.Redirect(Result(returnUrl, "error"), permanent: false);
}
