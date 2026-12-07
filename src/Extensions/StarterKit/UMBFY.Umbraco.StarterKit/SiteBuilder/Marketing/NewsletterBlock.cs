using UMBFY.Umbraco.StarterKit.Components;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Http;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core.Models.PublishedContent;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>
/// Stored value of the Newsletter editor (Website Settings › Marketing, or a block's own override):
/// provider credentials (or a legacy named appsettings connection), list, double opt-in, and tags.
/// </summary>
public sealed record NewsletterTargetValue
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Legacy named connection in <c>UMBFY:StarterKit:Marketing:Connections</c>, or the provider id when credentials are inline.</summary>
    [JsonPropertyName("connection")]
    public string? Connection { get; init; }

    /// <summary>Provider id when credentials are stored on this content (<c>mailchimp</c>, <c>brevo</c>, …).</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    [JsonPropertyName("apiKey")]
    public string? ApiKey { get; init; }

    [JsonPropertyName("url")]
    public string? Url { get; init; }

    [JsonPropertyName("portalId")]
    public string? PortalId { get; init; }

    [JsonPropertyName("secret")]
    public string? Secret { get; init; }

    [JsonPropertyName("doubleOptInTemplateId")]
    public string? DoubleOptInTemplateId { get; init; }

    [JsonPropertyName("listId")]
    public string? ListId { get; init; }

    [JsonPropertyName("listName")]
    public string? ListName { get; init; }

    [JsonPropertyName("doubleOptIn")]
    public bool DoubleOptIn { get; init; } = true;

    [JsonPropertyName("tags")]
    public IReadOnlyList<string>? Tags { get; init; }

    public bool HasInlineCredentials =>
        !string.IsNullOrWhiteSpace(Provider) &&
        (!string.IsNullOrWhiteSpace(ApiKey) || !string.IsNullOrWhiteSpace(Url) || !string.IsNullOrWhiteSpace(PortalId));

    public bool IsSet =>
        !string.IsNullOrWhiteSpace(ListId) &&
        (HasInlineCredentials || !string.IsNullOrWhiteSpace(Connection));

    /// <summary>Name stored on signups / used for appsettings lookup.</summary>
    public string ConnectionKey =>
        !string.IsNullOrWhiteSpace(Connection)
            ? Connection.Trim()
            : (Provider ?? string.Empty).Trim();

    public MarketingConnectionOptions ToConnectionOptions() => new()
    {
        Provider = (Provider ?? Connection ?? string.Empty).Trim(),
        ApiKey = ApiKey,
        Url = Url,
        PortalId = PortalId,
        Secret = Secret,
        DoubleOptInTemplateId = DoubleOptInTemplateId,
        DisplayName = MarketingProviderCatalog.Find(Provider)?.Name,
    };

    public NewsletterTarget ToTarget(IEnumerable<string>? extraTags = null) => new(
        ConnectionKey,
        ListId!.Trim(),
        DoubleOptIn,
        NewsletterBlockFields.CleanTags((Tags ?? []).Concat(extraTags ?? [])),
        HasInlineCredentials ? ToConnectionOptions() : null);

    public static NewsletterTargetValue? Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            NewsletterTargetValue? value = JsonSerializer.Deserialize<NewsletterTargetValue>(json, Json);
            return value is { IsSet: true } ? value : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The block's own list when set, otherwise the website's (Site Settings, then Global Defaults).</summary>
    public static NewsletterTargetValue? Resolve(IPublishedElement? block, UmbfySettingsChain? site) =>
        Parse(PublishedValues.JsonText(block, SiteBuilderAliases.NewsletterTarget)) ??
        Parse(site is null ? null : PublishedValues.JsonText(site.Source(SiteBuilderAliases.NewsletterTarget), SiteBuilderAliases.NewsletterTarget));
}

public static class NewsletterBlockFields
{
    public const string Endpoint = "/umbraco/umbfy/forms/newsletter";
    public const string Email = "email";
    public const string FirstName = "firstName";
    public const string LastName = "lastName";
    public const string Consent = "consent";
    public const string AlsoSubscribe = "newsletter";
    public const string ResultQuery = "umbfy-newsletter";

    /// <summary>A signup in a footer (SK-08.4.5): the key of the Footer or Website Settings node holding the block.</summary>
    public const string Source = "_source";

    /// <summary>Campaign fields (UTM) attached by umbfy-forms.js; anything else is ignored.</summary>
    public static readonly IReadOnlyList<string> AttributionFields =
        ["utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content", "gclid", "fbclid", "msclkid", "landing_page", "referrer"];

    public const int MaxTags = 10;

    internal static IReadOnlyList<string> CleanTags(IEnumerable<string> tags) =>
        tags.Select(t => t.Trim())
            .Where(t => t.Length is > 0 and <= 100)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(MaxTags)
            .ToArray();

    /// <summary>Reads the attribution fields from a post (short, printable values only).</summary>
    public static IReadOnlyDictionary<string, string> Attribution(IFormCollection form)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        foreach (string name in AttributionFields)
        {
            string? value = ContactFormSubmissionHandler.Clean(form["_" + name]);
            if (value is { Length: > 0 and <= 500 })
            {
                values[name] = value;
            }
        }

        return values;
    }
}

/// <summary>Render model for the Newsletter Signup block.</summary>
public sealed record NewsletterRenderModel(
    string? Heading,
    string? Description,
    string NameFields,
    string? ConsentText,
    string? PrivacyUrl,
    string? PrivacyLabel,
    string ButtonLabel,
    string SuccessMessage,
    string ActionUrl,
    Guid PageKey,
    Guid BlockKey,
    string TimingToken,
    string VariantId,
    string CssClasses,
    string? InlineStyle,
    string? AnchorId,
    string InstanceId,
    string? Result,
    bool IsPreview,
    string? PreviewProblem,
    Guid? SourceKey = null,
    UmbfyTextStyle? HeadingStyle = null,
    HeadingValue? HeadingChrome = null,
    UmbfyTextStyle? LeadStyle = null,
    FormTexts? Texts = null,
    string? Culture = null);

/// <summary>
/// Maps <c>umbfyNewsletterSignup</c>. Unlike the contact form it carries no antiforgery token, so pages
/// with a signup (often every page, in a footer band) stay output-cacheable. Abuse protection is the
/// signed timing token, honeypot, rate limit and the tool's double opt-in.
/// </summary>
public sealed class NewsletterBlockMapper : IUmbfyBlockMapper
{
    private static readonly HashSet<string> Variants = new(StringComparer.OrdinalIgnoreCase) { "inline", "stacked", "card", "banner" };

    private readonly BlockMappingServices _services;
    private readonly ISiteBuilderMarkupRenderer _markup;
    private readonly IHttpContextAccessor _http;
    private readonly ContactFormTimingTokens _tokens;
    private readonly IUmbfySiteSettingsService _sites;
    private readonly IMarketingConnections _connections;
    private readonly IUmbfyFormTexts? _texts;

    public NewsletterBlockMapper(
        BlockMappingServices services,
        ISiteBuilderMarkupRenderer markup,
        IHttpContextAccessor http,
        ContactFormTimingTokens tokens,
        IUmbfySiteSettingsService sites,
        IMarketingConnections connections,
        IUmbfyFormTexts? texts = null)
    {
        _services = services;
        _markup = markup;
        _http = http;
        _tokens = tokens;
        _sites = sites;
        _connections = connections;
        _texts = texts;
    }

    public IReadOnlyCollection<string> ContentTypeAliases { get; } = [SiteBuilderAliases.NewsletterBlock];

    public UmbfyBlockView? Map(UmbfyBlockContext context)
    {
        BlockAppearance look = _services.Appearance.Map(null, context.Settings);
        IPublishedContent? page = context.Render.CurrentPage;
        if (look.Hidden || page is null)
        {
            return null;
        }

        IPublishedElement c = context.Content;
        string variant = PublishedValues.Text(context.Settings, "variant")?.ToLowerInvariant() ?? "stacked";
        if (!Variants.Contains(variant))
        {
            variant = "stacked";
        }

        UmbfySettingsChain? site = SiteOf(page);
        NewsletterTargetValue? target = NewsletterTargetValue.Resolve(c, site);
        string? problem = Problem(target);
        if (problem is not null && !context.Render.IsPreview)
        {
            // Never show visitors a form that cannot work; editors see why in preview.
            return null;
        }

        UmbfyLinkInput? privacy = PublishedValues.Link(c, "privacyLink");
        HttpContext? http = _http.HttpContext;
        bool isThisForm = string.Equals(http?.Request.Query["b"], context.BlockKey.ToString("N"), StringComparison.Ordinal);
        string? result = isThisForm ? http?.Request.Query[NewsletterBlockFields.ResultQuery].ToString() : null;
        FormTexts texts = _texts?.For() ?? FormTexts.Default;
        string success = target?.DoubleOptIn == true
            ? PublishedValues.Text(c, "confirmMessage") ?? texts[FormTexts.NewsletterConfirm]
            : PublishedValues.Text(c, "successMessage") ?? texts[FormTexts.NewsletterThanks];

        HeadingValue heading = HeadingValue.Read(c, "heading");
        NewsletterRenderModel model = new(
            heading.Text,
            PublishedValues.Text(c, "description"),
            NameFields(PublishedValues.Text(c, "nameFields")),
            PublishedValues.Text(c, "consentText"),
            BlockAppearanceMapper.SafeUrl(privacy?.Url),
            privacy?.Label ?? texts[FormTexts.PrivacyPolicy],
            PublishedValues.Text(c, "buttonLabel") ?? texts[FormTexts.Subscribe],
            success,
            NewsletterBlockFields.Endpoint,
            page.Key,
            context.BlockKey,
            _tokens.Issue(page.Key, context.BlockKey),
            variant,
            BlockMappingServices.CssClasses("newsletter", look, "umbfy-newsletter--" + variant),
            look.InlineStyle,
            look.AnchorId ?? "umbfy-newsletter-" + context.InstanceId,
            context.InstanceId,
            string.IsNullOrEmpty(result) ? null : result,
            context.Render.IsPreview,
            problem,
            HeadingStyle: Rendering.BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.HeadingStyle, heading.Element, UmbfyTextStyle.HeadingElements),
            HeadingChrome: heading,
            LeadStyle: Rendering.BlockMappingServices.TextStyle(context.Settings, SiteBuilderAliases.TextStyle, "p", UmbfyTextStyle.TextElements),
            Texts: texts,
            Culture: System.Globalization.CultureInfo.CurrentUICulture.Name);

        if (context.Render.Footer is not null)
        {
            // Inside a custom footer (SK-08.6): the compact footer form, posted back with the node that holds it.
            model = model with
            {
                SourceKey = context.Render.FooterSourceKey,
                CssClasses = model.CssClasses + " umbfy-newsletter--footer",
            };
        }

        return new UmbfyBlockView(null, "Newsletter", variant, model, () => _markup.RenderNewsletter(model));
    }

    /// <summary>
    /// Renders a Newsletter Signup kept on a footer (Footer node or Website Settings) for the current page.
    /// Visitors only get it when the newsletter list works; editors see why not in preview.
    /// </summary>
    public string? RenderInFooter(IPublishedElement block, IPublishedElement? settings, Guid sourceKey, UmbfyRenderContext render)
    {
        if (Map(new UmbfyBlockContext(block, settings, block.Key, render, new Dictionary<string, string>())) is not { Model: NewsletterRenderModel model })
        {
            return null;
        }

        return _markup.RenderNewsletter(model with
        {
            SourceKey = sourceKey,
            CssClasses = model.CssClasses + " umbfy-newsletter--footer",
        });
    }

    internal static string NameFields(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "first name" or "first" => "first",
        "first and last name" or "full" => "full",
        _ => "none",
    };

    private string? Problem(NewsletterTargetValue? target)
    {
        if (target is null)
        {
            return "Choose a newsletter tool and list in Settings › Marketing (or on this block) before this form appears on the website.";
        }

        MarketingConnection? connection = _connections.Resolve(target);
        if (connection is null)
        {
            return $"The marketing connection \"{target.ConnectionKey}\" is not configured. Pick a tool and API key under Settings › Marketing.";
        }

        return connection.Problem is null ? null : $"The \"{connection.DisplayName}\" connection needs attention: {connection.Problem}";
    }

    private UmbfySettingsChain? SiteOf(IPublishedContent page)
    {
        try
        {
            // Cached for the request: the page's settings were resolved before any block rendered.
            return _sites.ForPageAsync(page).GetAwaiter().GetResult().Values;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }
}
