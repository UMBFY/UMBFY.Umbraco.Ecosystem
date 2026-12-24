using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;

public enum AnalyticsProvider
{
    None = 0,
    GoogleAnalytics = 1,
    GoogleTagManager = 2,
    Plausible = 3,
    Matomo = 4,
}

/// <summary>Editor-facing analytics choices (stored as the dropdown value) and their parsing.</summary>
public static class AnalyticsProviders
{
    public const string NoneLabel = "None";
    public const string GoogleAnalyticsLabel = "Google Analytics 4";
    public const string GoogleTagManagerLabel = "Google Tag Manager";
    public const string PlausibleLabel = "Plausible (cookieless)";
    public const string MatomoLabel = "Matomo";

    /// <summary>Selectable providers in the editor (no explicit "None" — empty value means off).</summary>
    public static IReadOnlyList<string> Options { get; } =
        [GoogleAnalyticsLabel, GoogleTagManagerLabel, PlausibleLabel, MatomoLabel];

    public static AnalyticsProvider Parse(string? value)
    {
        string v = (value ?? string.Empty).Trim();
        // DropDown.Flexible may store a JSON array; take the first label.
        if (v.StartsWith('[') && v.EndsWith(']'))
        {
            try
            {
                string[]? labels = JsonSerializer.Deserialize<string[]>(v);
                v = labels is { Length: > 0 } ? (labels[0] ?? string.Empty).Trim() : string.Empty;
            }
            catch (JsonException)
            {
                v = string.Empty;
            }
        }

        if (v.Length == 0 || v.Equals(NoneLabel, StringComparison.OrdinalIgnoreCase))
        {
            return AnalyticsProvider.None;
        }

        // Accept the labels and short ids (ga4, gtm, plausible, matomo) for code-first sites.
        if (v.StartsWith("Google Analytics", StringComparison.OrdinalIgnoreCase) || v.Equals("ga4", StringComparison.OrdinalIgnoreCase))
        {
            return AnalyticsProvider.GoogleAnalytics;
        }

        if (v.StartsWith("Google Tag", StringComparison.OrdinalIgnoreCase) || v.Equals("gtm", StringComparison.OrdinalIgnoreCase))
        {
            return AnalyticsProvider.GoogleTagManager;
        }

        if (v.StartsWith("Plausible", StringComparison.OrdinalIgnoreCase))
        {
            return AnalyticsProvider.Plausible;
        }

        return v.StartsWith("Matomo", StringComparison.OrdinalIgnoreCase) ? AnalyticsProvider.Matomo : AnalyticsProvider.None;
    }

    /// <summary>Providers that set cookies or identifiers and therefore only load after consent.</summary>
    public static bool RequiresConsent(AnalyticsProvider provider) =>
        provider is AnalyticsProvider.GoogleAnalytics or AnalyticsProvider.GoogleTagManager or AnalyticsProvider.Matomo;
}

/// <summary>Validated privacy and analytics settings of a site (Home › Privacy &amp; Analytics).</summary>
public sealed record UmbfyConsentSettings(
    AnalyticsProvider Provider,
    string? AnalyticsId,
    string? AnalyticsHost,
    bool ShowBanner,
    string BannerText,
    UmbfyLink? PolicyLink,
    string? Problem)
{
    public const string DefaultBannerText =
        "We use cookies to understand how our website is used and to improve it. " +
        "You can accept or reject them — the website works either way.";

    public static UmbfyConsentSettings Disabled { get; } =
        new(AnalyticsProvider.None, null, null, false, DefaultBannerText, null, null);

    /// <summary>Marketing and behaviour-analytics tags (Site Settings › Marketing).</summary>
    public UmbfyMarketingPixels Pixels { get; init; } = UmbfyMarketingPixels.None;

    /// <summary>Anything to render at all (banner, or a cookieless analytics script).</summary>
    public bool IsActive => ShowBanner || Provider != AnalyticsProvider.None;
}

public static partial class UmbfyConsentSettingsFactory
{
    private const string PlausibleCloud = "https://plausible.io/";

    public static UmbfyConsentSettings Create(UmbfySettingsChain? values, IUmbfyLinkResolver links)
    {
        if (values is null)
        {
            return UmbfyConsentSettings.Disabled;
        }

        AnalyticsProvider provider = AnalyticsProviders.Parse(values.Text(SiteBuilderAliases.AnalyticsProvider));
        (provider, string? id, string? host, string? problem) = Validate(
            provider,
            values.Text(SiteBuilderAliases.AnalyticsId),
            values.Text(SiteBuilderAliases.AnalyticsHost));

        UmbfyLink? policy = null;
        if (values.Link(SiteBuilderAliases.CookiePolicyLink) is { } input)
        {
            UmbfyLink resolved = links.Resolve(input);
            policy = resolved.CanRender ? resolved : null;
        }

        string? text = values.Text(SiteBuilderAliases.CookieBannerText);
        UmbfyMarketingPixels pixels = UmbfyMarketingPixelsFactory.Create(values);
        bool banner = values.Bool(SiteBuilderAliases.CookieBanner) || AnalyticsProviders.RequiresConsent(provider) || pixels.Any;
        string? problems = string.Join(" ", new[] { problem }.Concat(pixels.Problems).Where(p => p is not null));
        return new UmbfyConsentSettings(
            provider,
            id,
            host,
            banner,
            string.IsNullOrWhiteSpace(text) ? UmbfyConsentSettings.DefaultBannerText : text.Trim(),
            policy,
            problems.Length == 0 ? null : problems)
        {
            Pixels = pixels,
        };
    }

    /// <summary>
    /// Checks the ID and server for the provider. Invalid values switch analytics off (and report why)
    /// rather than emitting a broken or injected script URL.
    /// </summary>
    internal static (AnalyticsProvider Provider, string? Id, string? Host, string? Problem) Validate(
        AnalyticsProvider provider,
        string? rawId,
        string? rawHost)
    {
        string id = (rawId ?? string.Empty).Trim();
        switch (provider)
        {
            case AnalyticsProvider.None:
                return (provider, null, null, null);
            case AnalyticsProvider.GoogleAnalytics:
                id = id.ToUpperInvariant();
                return Ga4Id().IsMatch(id)
                    ? (provider, id, null, null)
                    : Off("Google Analytics needs a measurement ID like G-ABC123XYZ.");
            case AnalyticsProvider.GoogleTagManager:
                id = id.ToUpperInvariant();
                return GtmId().IsMatch(id)
                    ? (provider, id, null, null)
                    : Off("Google Tag Manager needs a container ID like GTM-ABC1234.");
            case AnalyticsProvider.Plausible:
            {
                id = id.ToLowerInvariant().Replace(" ", string.Empty, StringComparison.Ordinal);
                if (!PlausibleDomains().IsMatch(id))
                {
                    return Off("Plausible needs your site's domain, e.g. example.com.");
                }

                string? host = string.IsNullOrWhiteSpace(rawHost) ? PlausibleCloud : NormalizeHost(rawHost);
                return host is null
                    ? Off("The Plausible server must be an https:// address.")
                    : (provider, id, host, null);
            }

            case AnalyticsProvider.Matomo:
            {
                if (!MatomoSiteId().IsMatch(id))
                {
                    return Off("Matomo needs the numeric site ID, e.g. 1.");
                }

                string? host = NormalizeHost(rawHost);
                return host is null
                    ? Off("Matomo needs your Matomo server address, e.g. https://analytics.example.com/.")
                    : (provider, id, host, null);
            }

            default:
                return Off(null);
        }

        static (AnalyticsProvider, string?, string?, string?) Off(string? problem) =>
            (AnalyticsProvider.None, null, null, problem);
    }

    /// <summary>An absolute https URL (http only for localhost) without credentials, query or fragment, ending in '/'.</summary>
    internal static string? NormalizeHost(string? raw)
    {
        string value = (raw ?? string.Empty).Trim();
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            return null;
        }

        bool secure = uri.Scheme == Uri.UriSchemeHttps;
        bool localHttp = uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
        if (!secure && !localHttp)
        {
            return null;
        }

        string url = uri.GetLeftPart(UriPartial.Path);
        return url.EndsWith('/') ? url : url + "/";
    }

    [GeneratedRegex("^G-[A-Z0-9]{4,20}$", RegexOptions.CultureInvariant)]
    private static partial Regex Ga4Id();

    [GeneratedRegex("^GTM-[A-Z0-9]{4,12}$", RegexOptions.CultureInvariant)]
    private static partial Regex GtmId();

    [GeneratedRegex("^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+(,[a-z0-9]([a-z0-9-]*[a-z0-9])?(\\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex PlausibleDomains();

    [GeneratedRegex("^[0-9]{1,9}$", RegexOptions.CultureInvariant)]
    private static partial Regex MatomoSiteId();
}

/// <summary>
/// Markup for the consent banner and the client configuration. The output depends only on published
/// content (never on the visitor's choice), so pages stay cacheable; <c>umbfy-consent.js</c> reads the
/// visitor's decision and loads scripts in the browser.
/// </summary>
public static class UmbfyConsentMarkup
{
    public const string ScriptPath = StarterKitConstants.StaticAssetsPath + "umbfy-consent.js";
    public const string CookieName = "umbfy_consent";

    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static string Render(UmbfyConsentSettings settings, bool isPreview)
    {
        if (!settings.IsActive)
        {
            return isPreview && settings.Problem is { } problem ? PreviewNote(problem) : string.Empty;
        }

        StringBuilder sb = new();
        if (isPreview && settings.Problem is { } note)
        {
            sb.Append(PreviewNote(note));
        }

        System.Text.Json.Nodes.JsonObject configNode = JsonSerializer.SerializeToNode(
            new
            {
                v = 1,
                cookie = CookieName,
                banner = settings.ShowBanner,
                // Never track editors previewing content.
                provider = isPreview ? "none" : ProviderId(settings.Provider),
                id = isPreview ? null : settings.AnalyticsId,
                host = isPreview ? null : settings.AnalyticsHost,
            },
            Json)!.AsObject();

        // Only present when the site uses marketing pixels, so sites without them render exactly as before.
        if (!isPreview && settings.Pixels.Any)
        {
            configNode["pixels"] = JsonSerializer.SerializeToNode(
                new
                {
                    meta = settings.Pixels.Meta,
                    googleAds = settings.Pixels.GoogleAds,
                    linkedIn = settings.Pixels.LinkedIn,
                    tikTok = settings.Pixels.TikTok,
                    clarity = settings.Pixels.Clarity,
                    hotjar = settings.Pixels.Hotjar,
                },
                Json);
        }

        string config = configNode.ToJsonString(Json);

        // JSON in a non-executable script element; "<" is escaped so "</script>" can never close it.
        sb.Append("<script type=\"application/json\" id=\"umbfy-consent-config\">")
          .Append(config.Replace("<", "\\u003c", StringComparison.Ordinal))
          .Append("</script>\n");

        if (settings.ShowBanner)
        {
            sb.Append(Banner(settings));
        }

        sb.Append("<script type=\"module\" src=\"").Append(StarterKitAssets.Url("umbfy-consent.js")).Append("\"></script>\n");
        return sb.ToString();
    }

    internal static string ProviderId(AnalyticsProvider provider) => provider switch
    {
        AnalyticsProvider.GoogleAnalytics => "ga4",
        AnalyticsProvider.GoogleTagManager => "gtm",
        AnalyticsProvider.Plausible => "plausible",
        AnalyticsProvider.Matomo => "matomo",
        _ => "none",
    };

    private static string Banner(UmbfyConsentSettings settings)
    {
        StringBuilder sb = new();
        sb.Append("<section class=\"umbfy-consent\" id=\"umbfy-consent\" role=\"dialog\" aria-modal=\"false\" aria-labelledby=\"umbfy-consent-title\" aria-describedby=\"umbfy-consent-text\" hidden>\n")
          .Append("<div class=\"umbfy-consent__inner\">\n")
          .Append("<h2 class=\"umbfy-consent__title\" id=\"umbfy-consent-title\">Cookies</h2>\n")
          .Append("<p class=\"umbfy-consent__text\" id=\"umbfy-consent-text\">").Append(E(settings.BannerText));
        if (settings.PolicyLink is { } link)
        {
            sb.Append(" <a class=\"umbfy-consent__policy\" href=\"").Append(E(link.Href)).Append('"');
            if (!string.IsNullOrEmpty(link.Target))
            {
                sb.Append(" target=\"").Append(E(link.Target)).Append("\" rel=\"noopener\"");
            }

            sb.Append('>').Append(E(string.IsNullOrWhiteSpace(link.Label) ? "Cookie policy" : link.Label)).Append("</a>");
        }

        sb.Append("</p>\n")
          .Append("<form class=\"umbfy-consent__choices\" id=\"umbfy-consent-choices\" hidden>\n")
          .Append("<fieldset><legend class=\"umbfy-visually-hidden\">Cookie categories</legend>\n")
          .Append("<label class=\"umbfy-consent__choice\"><input type=\"checkbox\" checked disabled /> <span><strong>Necessary</strong> — keeps the website working and secure. Always on.</span></label>\n")
          .Append("<label class=\"umbfy-consent__choice\"><input type=\"checkbox\" name=\"analytics\" /> <span><strong>Analytics</strong> — anonymous statistics that help us improve the website.</span></label>\n")
          .Append("<label class=\"umbfy-consent__choice\"><input type=\"checkbox\" name=\"marketing\" /> <span><strong>Marketing</strong> — personalised advertising and embedded third-party content.</span></label>\n")
          .Append("</fieldset>\n")
          .Append("</form>\n")
          .Append("<div class=\"umbfy-consent__actions\">\n")
          // Accept and reject are equally prominent (same style, same size, same level).
          .Append("<button type=\"button\" class=\"umbfy-btn umbfy-btn--primary umbfy-consent__button\" data-umbfy-consent=\"reject\">Reject all</button>\n")
          .Append("<button type=\"button\" class=\"umbfy-btn umbfy-btn--primary umbfy-consent__button\" data-umbfy-consent=\"accept\">Accept all</button>\n")
          .Append("<button type=\"button\" class=\"umbfy-btn umbfy-btn--outline umbfy-consent__button\" data-umbfy-consent=\"customise\" aria-controls=\"umbfy-consent-choices\" aria-expanded=\"false\">Customise</button>\n")
          .Append("<button type=\"button\" class=\"umbfy-btn umbfy-btn--outline umbfy-consent__button\" data-umbfy-consent=\"save\" hidden>Save choices</button>\n")
          .Append("</div>\n</div>\n</section>\n");
        return sb.ToString();
    }

    private static string PreviewNote(string problem) =>
        "<div class=\"umbfy-preview-note\" role=\"note\">Tracking settings need attention: " + E(problem) +
        " (Global Configuration › Settings › Privacy &amp; Analytics and Marketing — only visible in preview)</div>\n";

    private static string E(string? value) => WebUtility.HtmlEncode(value ?? string.Empty);
}
