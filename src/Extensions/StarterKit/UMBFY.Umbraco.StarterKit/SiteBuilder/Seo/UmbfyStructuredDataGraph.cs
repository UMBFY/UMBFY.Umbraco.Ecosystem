using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Seo;

/// <summary>
/// The page being described: its canonical absolute URL, title, description, absolute image URL, schema.org type
/// (from <see cref="UmbfyStructuredDataGraph.PageTypes"/>), language and dates.
/// </summary>
public sealed record UmbfyStructuredPage(
    string Url,
    string Name,
    string? Description,
    string? ImageUrl,
    string Type,
    string Language,
    DateTime? Published,
    DateTime? Modified,
    bool IsHome);

/// <summary>An article page's own details (headline, author, dates, image).</summary>
public sealed record UmbfyStructuredArticle(
    string Headline,
    string? Description,
    string? Author,
    DateTime? Published,
    DateTime? Modified,
    string? ImageUrl);

/// <summary>
/// Everything one page's structured data is built from. <c>Origin</c> is the site on its primary domain (e.g.
/// <c>https://www.example.com</c>); <c>Breadcrumbs</c> the absolute trail from Home to the page (empty when the site
/// shows none); <c>SearchUrl</c> the absolute search results page (adds a <c>SearchAction</c>); <c>Extra</c> the
/// validated objects from the page's "Extra Structured Data" field.
/// </summary>
public sealed record UmbfyStructuredSite(
    string Origin,
    string SiteName,
    string? LogoUrl,
    UmbfyContactDetails Contact,
    IReadOnlyList<string> Profiles,
    UmbfyStructuredPage Page,
    IReadOnlyList<(string Name, string Url)> Breadcrumbs,
    string? SearchUrl = null,
    UmbfyStructuredArticle? Article = null,
    IReadOnlyList<JsonObject>? Extra = null);

/// <summary>
/// One linked schema.org <c>@graph</c> per page (0.102): Organization (or LocalBusiness), WebSite (with a site search
/// action), the WebPage, its BreadcrumbList and, on article pages, the Article. Nodes reference each other by
/// <c>@id</c>, so search engines read them as one description of the site instead of unrelated fragments.
/// </summary>
public static class UmbfyStructuredDataGraph
{
    public const string DefaultPageType = "WebPage";

    /// <summary>
    /// The page types editors can choose ("Page Type for Search Engines"). FAQPage is not offered: the FAQ block marks
    /// its own questions up, and two FAQPage items on one page are reported as an error.
    /// </summary>
    public static readonly IReadOnlyList<(string Id, string Label)> PageTypes =
    [
        ("auto", "Automatic"),
        ("WebPage", "Web page"),
        ("AboutPage", "About page"),
        ("ContactPage", "Contact page"),
        ("CollectionPage", "Collection or listing"),
        ("ItemPage", "Single item (product or service)"),
        ("ProfilePage", "Profile (a person or team member)"),
        ("SearchResultsPage", "Search results"),
        ("CheckoutPage", "Checkout"),
    ];

    /// <summary>The schema.org type for a stored choice (unknown or "auto" → WebPage).</summary>
    public static string PageType(string? choice) =>
        PageTypes.FirstOrDefault(t => t.Id != "auto" && string.Equals(t.Id, choice?.Trim(), StringComparison.OrdinalIgnoreCase)).Id
        ?? DefaultPageType;

    /// <summary>The JSON-LD document, safe to place inside a <c>script</c> element.</summary>
    public static string Build(UmbfyStructuredSite site)
    {
        string origin = site.Origin.TrimEnd('/');
        string organizationId = origin + "/#organization";
        string websiteId = origin + "/#website";
        UmbfyStructuredPage page = site.Page;
        string pageId = page.Url + "#webpage";
        JsonArray graph = [];

        JsonObject organization = UmbfyStructuredData.OrganizationNode(site.SiteName, origin + "/", site.LogoUrl, site.Contact, site.Profiles);
        organization["@id"] = organizationId;
        graph.Add(organization);

        JsonObject website = new()
        {
            ["@type"] = "WebSite",
            ["@id"] = websiteId,
            ["url"] = origin + "/",
            ["name"] = site.SiteName,
            ["inLanguage"] = page.Language,
            ["publisher"] = Ref(organizationId),
        };
        if (site.SearchUrl is { } search)
        {
            website["potentialAction"] = new JsonObject
            {
                ["@type"] = "SearchAction",
                ["target"] = new JsonObject
                {
                    ["@type"] = "EntryPoint",
                    ["urlTemplate"] = search + (search.Contains('?', StringComparison.Ordinal) ? "&" : "?") + "q={search_term_string}",
                },
                ["query-input"] = "required name=search_term_string",
            };
        }

        graph.Add(website);

        JsonObject webPage = new()
        {
            ["@type"] = page.Type,
            ["@id"] = pageId,
            ["url"] = page.Url,
            ["name"] = page.Name,
            ["isPartOf"] = Ref(websiteId),
            ["inLanguage"] = page.Language,
        };
        Optional(webPage, "description", page.Description);
        if (page.IsHome)
        {
            webPage["about"] = Ref(organizationId);
        }

        if (page.ImageUrl is { } image)
        {
            webPage["primaryImageOfPage"] = new JsonObject { ["@type"] = "ImageObject", ["url"] = image };
        }

        Optional(webPage, "datePublished", Date(page.Published));
        Optional(webPage, "dateModified", Date(page.Modified));
        if (site.Breadcrumbs.Count >= 2)
        {
            webPage["breadcrumb"] = Ref(page.Url + "#breadcrumb");
        }

        graph.Add(webPage);

        if (site.Breadcrumbs.Count >= 2)
        {
            JsonArray items = [];
            for (int i = 0; i < site.Breadcrumbs.Count; i++)
            {
                items.Add(new JsonObject
                {
                    ["@type"] = "ListItem",
                    ["position"] = i + 1,
                    ["name"] = site.Breadcrumbs[i].Name,
                    ["item"] = site.Breadcrumbs[i].Url,
                });
            }

            graph.Add(new JsonObject { ["@type"] = "BreadcrumbList", ["@id"] = page.Url + "#breadcrumb", ["itemListElement"] = items });
        }

        if (site.Article is { } article)
        {
            webPage["mainEntity"] = Ref(page.Url + "#article");
            JsonObject node = new()
            {
                ["@type"] = "Article",
                ["@id"] = page.Url + "#article",
                // Search engines cut headlines at 110 characters.
                ["headline"] = article.Headline.Length > 110 ? article.Headline[..110] : article.Headline,
                ["isPartOf"] = Ref(pageId),
                ["mainEntityOfPage"] = Ref(pageId),
                ["publisher"] = Ref(organizationId),
                ["inLanguage"] = page.Language,
            };
            Optional(node, "description", article.Description);
            Optional(node, "image", article.ImageUrl);
            Optional(node, "datePublished", Date(article.Published));
            Optional(node, "dateModified", Date(article.Modified ?? article.Published));
            node["author"] = article.Author is { Length: > 0 } author
                ? new JsonObject { ["@type"] = "Person", ["name"] = author }
                : Ref(organizationId);
            graph.Add(node);
        }

        foreach (JsonObject extra in site.Extra ?? [])
        {
            graph.Add(extra.DeepClone());
        }

        return UmbfyStructuredData.Serialize(new JsonObject { ["@context"] = "https://schema.org", ["@graph"] = graph });
    }

    private static JsonObject Ref(string id) => new() { ["@id"] = id };

    private static void Optional(JsonObject node, string key, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            node[key] = value;
        }
    }

    /// <summary>ISO 8601: a UTC timestamp when the time zone is known, otherwise the date alone.</summary>
    private static string? Date(DateTime? value) => value switch
    {
        null => null,
        { Kind: DateTimeKind.Unspecified } date => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        { } date => date.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
    };
}

/// <summary>
/// The page's "Extra Structured Data" field: JSON-LD an editor adds for what the page is about (an Event, Product,
/// Course, …). Only well-formed objects with an <c>@type</c> are accepted; they are re-serialised, never echoed, so
/// the field cannot break out of the script element.
/// </summary>
public static class UmbfyExtraStructuredData
{
    public const int MaxLength = 20_000;

    private static readonly JsonDocumentOptions Options = new() { MaxDepth = 32, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    /// <summary>The objects to add to the page's graph, or the reason the value is not usable.</summary>
    public static (IReadOnlyList<JsonObject> Nodes, string? Error) Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ([], null);
        }

        string text = StripScriptTag(value.Trim());
        if (text.Length > MaxLength)
        {
            return ([], "Extra Structured Data is longer than " + MaxLength.ToString("N0", CultureInfo.InvariantCulture) + " characters.");
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(text, documentOptions: Options);
        }
        catch (JsonException ex)
        {
            return ([], "Extra Structured Data is not valid JSON: " + ex.Message);
        }

        List<JsonObject> nodes = [];
        IEnumerable<JsonNode?> items = root switch
        {
            JsonObject { } single when single["@graph"] is JsonArray graph => graph,
            JsonObject single => [single],
            JsonArray many => many,
            _ => [],
        };
        foreach (JsonNode? item in items)
        {
            if (item is not JsonObject node || !HasType(node))
            {
                return ([], "Each item in Extra Structured Data needs an \"@type\", e.g. {\"@type\": \"Event\", …}.");
            }

            // The page's graph already declares the context.
            JsonObject copy = node.DeepClone().AsObject();
            copy.Remove("@context");
            nodes.Add(copy);
        }

        return nodes.Count == 0
            ? ([], "Extra Structured Data needs a JSON object (or a list of objects) with an \"@type\".")
            : (nodes, null);
    }

    private static bool HasType(JsonObject node) => node["@type"] switch
    {
        JsonValue type => type.GetValueKind() == JsonValueKind.String && type.GetValue<string>().Trim().Length > 0,
        JsonArray types => types.Count > 0,
        _ => false,
    };

    /// <summary>Editors often paste a whole <c>&lt;script type="application/ld+json"&gt;</c> element; keep what is inside.</summary>
    private static string StripScriptTag(string value)
    {
        if (!value.StartsWith("<script", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        int start = value.IndexOf('>', StringComparison.Ordinal);
        int end = value.LastIndexOf("</script", StringComparison.OrdinalIgnoreCase);
        return start >= 0 && end > start ? value[(start + 1)..end].Trim() : value;
    }
}
