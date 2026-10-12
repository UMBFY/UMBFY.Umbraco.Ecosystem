using System.Collections;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;
using Umbraco.Cms.Core.Web;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>
/// Where a website's configuration values come from, most specific first: the site's <b>Site Settings</b> node,
/// then the <b>Home</b> node (settings stored there before 0.13). <b>Global Defaults</b> only takes part while an
/// installation upgraded from before 0.33 still has it (the upgrade copies its values into every website, then
/// removes it). An empty value falls through to the next source.
/// </summary>
public sealed class UmbfySettingsChain
{
    private readonly IPublishedElement[] _sources;

    public UmbfySettingsChain(IPublishedContent home, IPublishedContent? siteSettings, IPublishedContent? globalDefaults)
    {
        Home = home;
        SiteSettings = siteSettings;
        GlobalDefaults = globalDefaults;
        _sources = new IPublishedElement?[] { siteSettings, home, globalDefaults }.OfType<IPublishedElement>().ToArray();
    }

    private UmbfySettingsChain(IPublishedContent home, IPublishedElement[] sources)
    {
        Home = home;
        _sources = sources;
    }

    /// <summary>
    /// Values of one node only (a Header or Footer chosen for a page): what it leaves empty stays empty,
    /// it does not fall back to the site's own header or footer.
    /// </summary>
    public static UmbfySettingsChain Single(IPublishedContent home, IPublishedElement node) => new(home, [node]);

    public IPublishedContent Home { get; }

    public IPublishedContent? SiteSettings { get; }

    public IPublishedContent? GlobalDefaults { get; }

    /// <summary>The first source that has a non-empty value for the property (null when none has).</summary>
    public IPublishedElement? Source(string alias)
    {
        foreach (IPublishedElement source in _sources)
        {
            if (HasValue(PublishedValues.Raw(source, alias)))
            {
                return source;
            }
        }

        return null;
    }

    public string? Text(string alias) => PublishedValues.Text(Source(alias), alias);

    public IReadOnlyList<UmbfyLinkInput> Links(string alias) => PublishedValues.Links(Source(alias), alias);

    public UmbfyLinkInput? Link(string alias) => PublishedValues.Link(Source(alias), alias);

    public IReadOnlyList<IPublishedElement> Elements(string alias) => PublishedValues.Elements(Source(alias), alias);

    public IPublishedContent? Content(string alias) => PublishedValues.Content(Source(alias), alias);

    public T? Json<T>(string alias)
        where T : class => PublishedValues.Json<T>(Source(alias), alias);

    /// <summary>
    /// Switches are not inherited value by value: what the editor sees on the site's own settings is
    /// what applies. Global Defaults only decide for a site that has no settings of its own.
    /// </summary>
    public bool Bool(string alias, bool defaultValue = false)
    {
        foreach (IPublishedElement source in _sources)
        {
            if (HasProperty(source, alias))
            {
                return PublishedValues.Bool(source, alias, defaultValue);
            }
        }

        return defaultValue;
    }

    internal static bool HasValue(object? raw) => raw switch
    {
        null => false,
        string s => !string.IsNullOrWhiteSpace(s),
        IEnumerable items => items.Cast<object?>().Any(),
        _ => true,
    };

    private static bool HasProperty(IPublishedElement element, string alias)
    {
        try
        {
            return element.GetProperty(alias) is not null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return false;
        }
    }
}

/// <summary>Public contact details of a website (Site Settings › Contact).</summary>
public sealed record UmbfyContactDetails(string? Email, string? Phone, IReadOnlyList<string> Address, IReadOnlyList<string> OpeningHours)
{
    public static UmbfyContactDetails Empty { get; } = new(null, null, [], []);

    public bool IsEmpty => Email is null && Phone is null && Address.Count == 0 && OpeningHours.Count == 0;

    internal static IReadOnlyList<string> Lines(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? []
            : value.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
}

/// <summary>Domain rules of a website (Site Settings › Domains plus the hosts assigned to its Home).</summary>
public sealed record UmbfySiteDomains(
    string? PrimaryOrigin,
    bool RedirectToPrimary,
    IReadOnlyList<string> StagingPatterns,
    IReadOnlyList<string> SiteHosts)
{
    public static UmbfySiteDomains None { get; } = new(null, false, [], []);

    public string? PrimaryHost => PrimaryOrigin is null ? null : new Uri(PrimaryOrigin).Host;

    /// <summary>True for test/staging hosts (site patterns or <c>UMBFY:StarterKit:Hosting:NonProductionHosts</c>).</summary>
    public bool IsStaging(string host, IEnumerable<string> globalPatterns) =>
        StagingPatterns.Concat(globalPatterns).Any(p => HostMatches(p, host));

    /// <summary>
    /// Makes a URL absolute on the primary domain. Relative URLs get the primary origin (or the request
    /// origin when no primary domain is set); absolute URLs on one of the site's own hosts are moved to
    /// the primary domain; anything else (other sites, campaign domains, CDNs) is left alone.
    /// </summary>
    public string Absolute(string url, string requestOrigin)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return url;
        }

        if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? absolute) || absolute.Scheme is not ("http" or "https"))
        {
            string origin = (PrimaryOrigin ?? requestOrigin).TrimEnd('/');
            return url.StartsWith('/') ? origin + url : origin + "/" + url;
        }

        if (PrimaryOrigin is null || !SiteHosts.Contains(absolute.Host, StringComparer.OrdinalIgnoreCase))
        {
            return url;
        }

        return PrimaryOrigin.TrimEnd('/') + absolute.PathAndQuery + absolute.Fragment;
    }

    /// <summary>
    /// The URL to redirect to, or null. Only redirects GET/HEAD requests that arrived on one of the
    /// site's own domains (never campaign domains, test/staging hosts or preview) and not already on
    /// the primary domain.
    /// </summary>
    public string? RedirectTarget(HttpRequest request, bool onSiteDomain, bool isStaging, bool isPreview)
    {
        if (!RedirectToPrimary || PrimaryOrigin is null || !onSiteDomain || isStaging || isPreview ||
            !(HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method)))
        {
            return null;
        }

        Uri primary = new(PrimaryOrigin);
        if (string.Equals(request.Host.Host, primary.Host, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return PrimaryOrigin.TrimEnd('/') + request.PathBase + request.Path + request.QueryString;
    }

    /// <summary>
    /// Accepts "www.example.com", "https://www.example.com/" or "http://localhost:5000"; returns the origin
    /// ("https://www.example.com") or null when the value is not a plain domain.
    /// </summary>
    public static string? NormalizeOrigin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string candidate = value.Trim();
        if (!candidate.Contains("://", StringComparison.Ordinal))
        {
            candidate = "https://" + candidate;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) || uri.Scheme is not ("http" or "https") ||
            uri.AbsolutePath is not ("/" or "") || !string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment) ||
            !string.IsNullOrEmpty(uri.UserInfo) || uri.HostNameType is not (UriHostNameType.Dns or UriHostNameType.IPv4))
        {
            return null;
        }

        return uri.GetLeftPart(UriPartial.Authority).ToLowerInvariant();
    }

    /// <summary>"example.com" matches exactly; "*.example.com" matches any sub-domain (not example.com itself).</summary>
    public static bool HostMatches(string pattern, string host)
    {
        string p = HostOf(pattern);
        if (p.Length == 0 || string.IsNullOrEmpty(host))
        {
            return false;
        }

        if (p.StartsWith("*.", StringComparison.Ordinal))
        {
            return host.EndsWith(p[1..], StringComparison.OrdinalIgnoreCase) && host.Length > p.Length - 1;
        }

        return string.Equals(p, host, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Host part of a domain entry ("https://www.example.com:8080/en" → "www.example.com").</summary>
    public static string HostOf(string value)
    {
        string v = (value ?? string.Empty).Trim();
        if (v.Length == 0)
        {
            return string.Empty;
        }

        bool wildcard = v.StartsWith("*.", StringComparison.Ordinal);
        string rest = wildcard ? v[2..] : v;
        if (!rest.Contains("://", StringComparison.Ordinal))
        {
            rest = "http://" + rest.TrimStart('/');
        }

        string host = Uri.TryCreate(rest, UriKind.Absolute, out Uri? uri) ? uri.Host : string.Empty;
        return host.Length == 0 ? string.Empty : (wildcard ? "*." + host : host).ToLowerInvariant();
    }

    internal static IReadOnlyList<string> Patterns(string? value) =>
        UmbfyContactDetails.Lines(value)
            .Select(HostOf)
            .Where(h => h.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
}

/// <summary>Resolved configuration of one website.</summary>
public sealed record UmbfySiteSettings(
    IPublishedContent Home,
    UmbfySettingsChain Values,
    string SiteName,
    string? NotificationEmail,
    UmbfyContactDetails Contact,
    UmbfySiteDomains Domains)
{
    /// <summary>The Site Settings node (null for sites still configured on their Home node).</summary>
    public IPublishedContent? SettingsNode => Values.SiteSettings;

    public IPublishedContent? NotFoundPage => Values.Content(SiteBuilderAliases.NotFoundPage);
}

/// <summary>Resolves the configuration of the website a page belongs to.</summary>
public interface IUmbfySiteSettingsService
{
    /// <summary>Settings of the site that contains <paramref name="page"/> (cached per request).</summary>
    Task<UmbfySiteSettings> ForPageAsync(IPublishedContent page);

    /// <summary>Settings of a site, given its Home node (cached per request).</summary>
    Task<UmbfySiteSettings> ForHomeAsync(IPublishedContent home);

    /// <summary>True when the host is a test/staging host for this site or the whole installation.</summary>
    bool IsStagingHost(UmbfySiteSettings settings, string host);

    /// <summary>The Global Defaults node of an installation not yet upgraded to 0.33 (null afterwards).</summary>
    Task<IPublishedContent?> GlobalDefaultsAsync();
}

public sealed class UmbfySiteSettingsService : IUmbfySiteSettingsService
{
    private const string CacheKey = "__umbfy_site_settings";

    private readonly IPublishedContentCache _content;
    private readonly IDocumentNavigationQueryService _navigation;
    private readonly IUmbracoContextAccessor _umbraco;
    private readonly IHttpContextAccessor _http;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<UmbfySiteSettingsService> _logger;

    public UmbfySiteSettingsService(
        IPublishedContentCache content,
        IDocumentNavigationQueryService navigation,
        IUmbracoContextAccessor umbraco,
        IHttpContextAccessor http,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<UmbfySiteSettingsService> logger)
    {
        _content = content;
        _navigation = navigation;
        _umbraco = umbraco;
        _http = http;
        _options = options;
        _logger = logger;
    }

    public Task<UmbfySiteSettings> ForPageAsync(IPublishedContent page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return ForHomeAsync(HomeOf(page));
    }

    public async Task<UmbfySiteSettings> ForHomeAsync(IPublishedContent home)
    {
        ArgumentNullException.ThrowIfNull(home);
        Dictionary<Guid, UmbfySiteSettings>? cache = RequestCache();
        if (cache is not null && cache.TryGetValue(home.Key, out UmbfySiteSettings? cached))
        {
            return cached;
        }

        UmbfySiteSettings settings = Build(home, PublishedValues.Content(home, SiteBuilderAliases.SiteSettings), await GlobalDefaultsAsync().ConfigureAwait(false));
        if (cache is not null)
        {
            cache[home.Key] = settings;
        }

        return settings;
    }

    public bool IsStagingHost(UmbfySiteSettings settings, string host) =>
        settings.Domains.IsStaging(host, _options.CurrentValue.Hosting.EffectiveNonProductionHosts);

    public async Task<IPublishedContent?> GlobalDefaultsAsync()
    {
        try
        {
            if (await _content.GetByIdAsync(SiteBuilderAliases.GlobalDefaultsContentKey).ConfigureAwait(false) is { } known &&
                IsType(known, SiteBuilderAliases.GlobalSettingsDocumentType))
            {
                return known;
            }

            // Recreated by an editor: find it under the Website Settings root.
            if (!_navigation.TryGetRootKeys(out IEnumerable<Guid> roots))
            {
                return null;
            }

            foreach (Guid key in roots)
            {
                if (await _content.GetByIdAsync(key).ConfigureAwait(false) is { } root &&
                    IsType(root, SiteBuilderAliases.SettingsRootDocumentType))
                {
                    return root.Children()?.FirstOrDefault(c => IsType(c, SiteBuilderAliases.GlobalSettingsDocumentType));
                }
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Global Defaults could not be resolved");
        }

        return null;
    }

    /// <summary>Builds typed settings from the chain (pure; used by tests).</summary>
    internal UmbfySiteSettings Build(IPublishedContent home, IPublishedContent? siteSettings, IPublishedContent? globalDefaults)
    {
        UmbfySettingsChain chain = new(home, siteSettings, globalDefaults);
        return Create(chain, SiteHosts(home));
    }

    internal static UmbfySiteSettings Create(UmbfySettingsChain chain, IReadOnlyList<string> siteHosts)
    {
        string siteName = chain.Text(SiteBuilderAliases.SiteName) ?? NullIfEmpty(PublishedContentCompat.DisplayName(chain.Home)) ?? "Website";
        UmbfyContactDetails contact = new(
            chain.Text(SiteBuilderAliases.PublicEmail),
            chain.Text(SiteBuilderAliases.Phone),
            UmbfyContactDetails.Lines(chain.Text(SiteBuilderAliases.Address)),
            UmbfyContactDetails.Lines(chain.Text(SiteBuilderAliases.OpeningHours)));

        // Domains are a property of one website: never inherited from Global Defaults.
        IPublishedElement? own = (IPublishedElement?)chain.SiteSettings ?? chain.Home;
        UmbfySiteDomains domains = new(
            UmbfySiteDomains.NormalizeOrigin(PublishedValues.Text(own, SiteBuilderAliases.PrimaryDomain)),
            PublishedValues.Bool(own, SiteBuilderAliases.RedirectToPrimaryDomain, defaultValue: true),
            UmbfySiteDomains.Patterns(PublishedValues.Text(own, SiteBuilderAliases.StagingDomains)),
            siteHosts);

        return new UmbfySiteSettings(chain.Home, chain, siteName, chain.Text(SiteBuilderAliases.ContactEmail), contact, domains);
    }

    /// <summary>The nearest UMBFY Home ancestor; falls back to the content root so any document type works.</summary>
    internal static IPublishedContent HomeOf(IPublishedContent page)
    {
        try
        {
            return page.AncestorsOrSelf().FirstOrDefault(p => IsType(p, SiteBuilderAliases.HomeDocumentType))
                   ?? page.Root()
                   ?? page;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return page;
        }
    }

    private IReadOnlyList<string> SiteHosts(IPublishedContent home)
    {
        try
        {
            if (_umbraco.TryGetUmbracoContext(out IUmbracoContext? umbraco) && umbraco.Domains is { } domains)
            {
                return domains.GetAssigned(PublishedContentCompat.Id(home), includeWildcards: false)
                    .Select(d => UmbfySiteDomains.HostOf(d.Name))
                    .Where(h => h.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToArray();
            }
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogDebug(ex, "Domains of {Home} could not be read", home.Key);
        }

        return [];
    }

    private Dictionary<Guid, UmbfySiteSettings>? RequestCache()
    {
        HttpContext? http = _http.HttpContext;
        if (http is null)
        {
            return null;
        }

        if (http.Items.TryGetValue(CacheKey, out object? existing) && existing is Dictionary<Guid, UmbfySiteSettings> cache)
        {
            return cache;
        }

        cache = [];
        http.Items[CacheKey] = cache;
        return cache;
    }

    private static bool IsType(IPublishedContent content, string alias) =>
        string.Equals(content.ContentType.Alias, alias, StringComparison.Ordinal);

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
