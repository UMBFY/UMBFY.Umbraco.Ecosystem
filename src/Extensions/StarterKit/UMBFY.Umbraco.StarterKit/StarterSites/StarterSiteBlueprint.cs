using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

/// <summary>
/// A starter site: a complete, ready-to-edit website (pages, blocks, header, footer, media) that
/// is imported in one step. Blueprints are plain JSON so new kits can ship from a package, the Hub
/// or a SaaS catalogue without code.
/// </summary>
public sealed record StarterSiteBlueprint(
    string Id,
    string Name,
    string Tagline,
    string Description,
    string Category,
    string DefaultTheme,
    string SiteName,
    string? Preview,
    IReadOnlyList<string> Features,
    IReadOnlyList<BlueprintMedia> Media,
    BlueprintPage Home,
    IReadOnlyList<BlueprintSettingsNode>? Settings = null)
{
    /// <summary>All pages (home first, depth-first).</summary>
    public IEnumerable<BlueprintPage> AllPages() => Home.SelfAndDescendants();

    /// <summary>Menus, headers and footers created under the new site's Website Settings.</summary>
    public IReadOnlyList<BlueprintSettingsNode> SettingsNodes => Settings ?? [];
}

/// <summary>
/// A Menu, Header or Footer created under the site's settings (<c>"settings": [...]</c> in a kit).
/// Pages and the Home settings refer to it with <c>"$settings:ref"</c>.
/// </summary>
public sealed record BlueprintSettingsNode(string Ref, string Name, string Type, JsonObject Values)
{
    public const string MenuType = "menu";
    public const string HeaderType = "header";
    public const string FooterType = "footer";
}

/// <summary>A media item generated from an SVG template (coloured with the chosen theme).</summary>
public sealed record BlueprintMedia(
    string Ref,
    string Template,
    string Name,
    string? Alt,
    IReadOnlyDictionary<string, string> Variables);

/// <summary>A page in the blueprint tree.</summary>
public sealed record BlueprintPage(
    string Ref,
    string Name,
    string Type,
    JsonObject Values,
    JsonArray Blocks,
    IReadOnlyList<BlueprintPage> Children)
{
    public const string HomeType = "home";
    public const string PageType = "page";
    public const string ArticleType = "article";

    public IEnumerable<BlueprintPage> SelfAndDescendants()
    {
        yield return this;
        foreach (BlueprintPage child in Children)
        {
            foreach (BlueprintPage descendant in child.SelfAndDescendants())
            {
                yield return descendant;
            }
        }
    }
}

/// <summary>Result of validating a blueprint without touching Umbraco.</summary>
public sealed record BlueprintValidationResult(IReadOnlyList<string> Errors)
{
    public bool IsValid => Errors.Count == 0;
}

/// <summary>Reads blueprints and SVG templates (embedded in the package, or supplied by other packages).</summary>
public interface IStarterSiteCatalog
{
    IReadOnlyList<StarterSiteBlueprint> All { get; }

    StarterSiteBlueprint? Find(string id);

    /// <summary>Raw SVG template text, or null when unknown.</summary>
    string? Template(string name);

    /// <summary>
    /// 0.105: the bytes of a bundled photo (a CC0 .webp or .jpg, see StarterSites/Media/PHOTOS.md), or null when
    /// unknown. Photos are used as they are; only SVG templates are recoloured to the theme.
    /// </summary>
    byte[]? Photo(string name) => null;

    /// <summary>True when the media template exists, as an SVG template or as a photo.</summary>
    bool HasMedia(string name) => StarterMediaFiles.IsPhoto(name) ? Photo(name) is not null : Template(name) is not null;
}

/// <summary>How a blueprint media template becomes an Umbraco media item: photos are Images, SVGs vector graphics.</summary>
public static class StarterMediaFiles
{
    public const string VectorMediaType = "umbracoMediaVectorGraphics";
    public const string ImageMediaType = "Image";
    public const string VideoMediaType = "umbracoMediaVideo";

    public static bool IsPhoto(string template) =>
        template.EndsWith(".webp", StringComparison.OrdinalIgnoreCase)
        || template.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase)
        || IsVideo(template);

    /// <summary>The Component Showcase's background clip: installed as it is, like a photo, as an Umbraco video.</summary>
    public static bool IsVideo(string template) => template.EndsWith(".webm", StringComparison.OrdinalIgnoreCase);

    public static string MediaType(string template) =>
        IsVideo(template) ? VideoMediaType : IsPhoto(template) ? ImageMediaType : VectorMediaType;

    /// <summary>The stored file name: the blueprint ref with the template's own extension.</summary>
    public static string FileName(string reference, string template) =>
        reference + (IsPhoto(template) ? Path.GetExtension(template).ToLowerInvariant() : ".svg");
}

public sealed class EmbeddedStarterSiteCatalog : IStarterSiteCatalog
{
    private const string KitPrefix = "UMBFY.Umbraco.StarterKit.StarterSites.Kits.";
    private const string MediaPrefix = "UMBFY.Umbraco.StarterKit.StarterSites.Media.";
    private const string SharedResource = KitPrefix + "_shared.json";

    private readonly Lazy<IReadOnlyList<StarterSiteBlueprint>> _all;
    private readonly Lazy<IReadOnlyDictionary<string, string>> _templates;

    public EmbeddedStarterSiteCatalog()
    {
        Assembly assembly = typeof(EmbeddedStarterSiteCatalog).Assembly;
        _all = new Lazy<IReadOnlyList<StarterSiteBlueprint>>(() => LoadKits(assembly));
        _templates = new Lazy<IReadOnlyDictionary<string, string>>(() => LoadTemplates(assembly));
    }

    public IReadOnlyList<StarterSiteBlueprint> All => _all.Value;

    public StarterSiteBlueprint? Find(string id) =>
        All.FirstOrDefault(k => string.Equals(k.Id, id, StringComparison.OrdinalIgnoreCase));

    public string? Template(string name) => _templates.Value.TryGetValue(name, out string? svg) ? svg : null;

    public byte[]? Photo(string name)
    {
        if (!StarterMediaFiles.IsPhoto(name))
        {
            return null;
        }

        using Stream? stream = typeof(EmbeddedStarterSiteCatalog).Assembly.GetManifestResourceStream(MediaPrefix + name);
        if (stream is null)
        {
            return null;
        }

        using MemoryStream copy = new();
        stream.CopyTo(copy);
        return copy.ToArray();
    }

    private static IReadOnlyList<StarterSiteBlueprint> LoadKits(Assembly assembly)
    {
        JsonObject shared = ReadJson(assembly, SharedResource) as JsonObject ?? [];
        List<StarterSiteBlueprint> kits = [];
        foreach (string name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(KitPrefix, StringComparison.Ordinal) && n.EndsWith(".json", StringComparison.Ordinal) && n != SharedResource)
                     .Order(StringComparer.Ordinal))
        {
            if (ReadJson(assembly, name) is JsonObject json)
            {
                kits.Add(BlueprintParser.Parse(json, shared));
            }
        }

        // Blank first, then alphabetical: the most common starting points are easiest to find.
        return kits.OrderBy(k => k.Id == "blank" ? 0 : 1).ThenBy(k => k.Name, StringComparer.Ordinal).ToArray();
    }

    private static IReadOnlyDictionary<string, string> LoadTemplates(Assembly assembly)
    {
        Dictionary<string, string> templates = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in assembly.GetManifestResourceNames().Where(n =>
                     n.StartsWith(MediaPrefix, StringComparison.Ordinal) && n.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)))
        {
            using Stream? stream = assembly.GetManifestResourceStream(name);
            if (stream is null)
            {
                continue;
            }

            using StreamReader reader = new(stream);
            templates[name[MediaPrefix.Length..]] = reader.ReadToEnd();
        }

        return templates;
    }

    private static JsonNode? ReadJson(Assembly assembly, string name)
    {
        using Stream? stream = assembly.GetManifestResourceStream(name);
        return stream is null
            ? null
            : JsonNode.Parse(stream, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
    }
}

/// <summary>Parses and validates blueprint JSON.</summary>
public static class BlueprintParser
{
    public static StarterSiteBlueprint Parse(JsonObject json, JsonObject? shared = null)
    {
        string id = Required(json, "id");
        List<BlueprintMedia> media = [];
        foreach (JsonObject item in (json["media"] as JsonArray ?? []).OfType<JsonObject>())
        {
            media.Add(new BlueprintMedia(
                Required(item, "ref"),
                Required(item, "template"),
                (string?)item["name"] ?? Required(item, "ref"),
                (string?)item["alt"],
                (item["vars"] as JsonObject ?? [])
                    .ToDictionary(kv => kv.Key, kv => kv.Value?.ToString() ?? string.Empty, StringComparer.Ordinal)));
        }

        JsonObject home = json["home"] as JsonObject ?? throw new InvalidDataException($"Starter site '{id}' has no \"home\".");
        return new StarterSiteBlueprint(
            id,
            Required(json, "name"),
            (string?)json["tagline"] ?? string.Empty,
            (string?)json["description"] ?? string.Empty,
            (string?)json["category"] ?? "General",
            (string?)json["defaultTheme"] ?? StarterKitConstants.DefaultThemeId,
            (string?)json["siteName"] ?? Required(json, "name"),
            (string?)json["preview"],
            (json["features"] as JsonArray ?? []).Select(f => f?.ToString() ?? string.Empty).Where(f => f.Length > 0).ToArray(),
            media,
            ParsePage(home, shared, BlueprintPage.HomeType),
            ParseSettings(json["settings"] as JsonArray, shared));
    }

    private static List<BlueprintSettingsNode> ParseSettings(JsonArray? nodes, JsonObject? shared)
    {
        List<BlueprintSettingsNode> result = [];
        foreach (JsonObject source in (nodes ?? []).OfType<JsonObject>())
        {
            JsonObject node = source;
            if ((string?)node["use"] is { Length: > 0 } use)
            {
                JsonObject template = shared?[use] as JsonObject
                    ?? throw new InvalidDataException($"Shared settings '{use}' does not exist.");
                node = (JsonObject)template.DeepClone();
                foreach ((string key, JsonNode? value) in source)
                {
                    if (key != "use")
                    {
                        node[key] = value?.DeepClone();
                    }
                }
            }

            string name = Required(node, "name");
            result.Add(new BlueprintSettingsNode(
                (string?)node["ref"] ?? Slug(name),
                name,
                Required(node, "type"),
                (JsonObject)(node["values"]?.DeepClone() ?? new JsonObject())));
        }

        return result;
    }

    private static BlueprintPage ParsePage(JsonObject node, JsonObject? shared, string? forcedType = null)
    {
        if ((string?)node["use"] is { Length: > 0 } use)
        {
            JsonObject template = shared?[use] as JsonObject
                ?? throw new InvalidDataException($"Shared page '{use}' does not exist.");
            JsonObject merged = (JsonObject)template.DeepClone();
            foreach ((string key, JsonNode? value) in node)
            {
                if (key != "use")
                {
                    merged[key] = value?.DeepClone();
                }
            }

            node = merged;
        }

        string name = Required(node, "name");
        string type = forcedType ?? (string?)node["type"] ?? BlueprintPage.PageType;
        List<BlueprintPage> children = [];
        foreach (JsonObject child in (node["children"] as JsonArray ?? []).OfType<JsonObject>())
        {
            children.Add(ParsePage(child, shared));
        }

        return new BlueprintPage(
            (string?)node["ref"] ?? Slug(name),
            name,
            type,
            (JsonObject)(node["values"]?.DeepClone() ?? new JsonObject()),
            (JsonArray)(node["blocks"]?.DeepClone() ?? new JsonArray()),
            children);
    }

    /// <summary>Static checks: unique refs, known page and settings types, and every $page / $media / $settings reference resolves.</summary>
    public static BlueprintValidationResult Validate(StarterSiteBlueprint blueprint, Func<string, bool>? templateExists = null)
    {
        List<string> errors = [];
        HashSet<string> pages = new(StringComparer.Ordinal);
        foreach (BlueprintPage page in blueprint.AllPages())
        {
            if (!pages.Add(page.Ref))
            {
                errors.Add($"Duplicate page ref '{page.Ref}'.");
            }

            if (page.Type is not (BlueprintPage.HomeType or BlueprintPage.PageType or BlueprintPage.ArticleType))
            {
                errors.Add($"Page '{page.Ref}' has unknown type '{page.Type}'.");
            }
        }

        HashSet<string> media = new(StringComparer.Ordinal);
        foreach (BlueprintMedia item in blueprint.Media)
        {
            if (!media.Add(item.Ref))
            {
                errors.Add($"Duplicate media ref '{item.Ref}'.");
            }

            if (templateExists is not null && !templateExists(item.Template))
            {
                errors.Add($"Media '{item.Ref}' uses missing template '{item.Template}'.");
            }
        }

        Dictionary<string, string> settings = new(StringComparer.Ordinal);
        foreach (BlueprintSettingsNode node in blueprint.SettingsNodes)
        {
            if (!settings.TryAdd(node.Ref, node.Type))
            {
                errors.Add($"Duplicate settings ref '{node.Ref}'.");
            }

            if (node.Type is not (BlueprintSettingsNode.MenuType or BlueprintSettingsNode.HeaderType or BlueprintSettingsNode.FooterType))
            {
                errors.Add($"Settings '{node.Ref}' has unknown type '{node.Type}' (use menu, header or footer).");
            }
        }

        IEnumerable<(string Owner, JsonNode Json)> sources = blueprint.AllPages()
            .SelectMany(p => new[] { ($"Page '{p.Ref}'", (JsonNode)p.Values), ($"Page '{p.Ref}'", p.Blocks) })
            .Concat(blueprint.SettingsNodes.Select(n => ($"Settings '{n.Ref}'", (JsonNode)n.Values)));
        foreach ((string owner, JsonNode json) in sources)
        {
            foreach (string token in Tokens(json))
            {
                if (token.StartsWith(BlueprintTokens.Page, StringComparison.Ordinal) && !pages.Contains(token[BlueprintTokens.Page.Length..]))
                {
                    errors.Add($"{owner} links to unknown page '{token}'.");
                }
                else if (token.StartsWith(BlueprintTokens.Media, StringComparison.Ordinal) && !media.Contains(token[BlueprintTokens.Media.Length..]))
                {
                    errors.Add($"{owner} uses unknown media '{token}'.");
                }
                else if (token.StartsWith(BlueprintTokens.Settings, StringComparison.Ordinal) && !settings.ContainsKey(token[BlueprintTokens.Settings.Length..]))
                {
                    errors.Add($"{owner} uses unknown settings '{token}'.");
                }
            }

            foreach (string pageRef in LinkPageRefs(json))
            {
                if (!pages.Contains(pageRef))
                {
                    errors.Add($"{owner} links to unknown page '{pageRef}'.");
                }
            }
        }

        return new BlueprintValidationResult(errors);
    }

    internal static IEnumerable<string> Tokens(JsonNode? node)
    {
        switch (node)
        {
            case JsonValue value when value.TryGetValue(out string? text) && text.StartsWith('$'):
                yield return text;
                break;
            case JsonObject obj:
                foreach (JsonNode? child in obj.Select(kv => kv.Value))
                {
                    foreach (string token in Tokens(child))
                    {
                        yield return token;
                    }
                }

                break;
            case JsonArray array:
                foreach (JsonNode? child in array)
                {
                    foreach (string token in Tokens(child))
                    {
                        yield return token;
                    }
                }

                break;
        }
    }

    private static IEnumerable<string> LinkPageRefs(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject obj:
                if (obj["page"] is JsonValue page && page.TryGetValue(out string? pageRef))
                {
                    yield return pageRef;
                }

                foreach (JsonNode? child in obj.Select(kv => kv.Value))
                {
                    foreach (string nested in LinkPageRefs(child))
                    {
                        yield return nested;
                    }
                }

                break;
            case JsonArray array:
                foreach (JsonNode? child in array)
                {
                    foreach (string nested in LinkPageRefs(child))
                    {
                        yield return nested;
                    }
                }

                break;
        }
    }

    private static string Required(JsonObject json, string key) =>
        (string?)json[key] is { Length: > 0 } value ? value : throw new InvalidDataException($"Blueprint is missing \"{key}\".");

    private static string Slug(string name) =>
        new string(name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) ? c : '-').ToArray()).Trim('-');
}

/// <summary>Special string values understood by the importer.</summary>
public static class BlueprintTokens
{
    /// <summary><c>$page:contact</c> — a page in the same blueprint.</summary>
    public const string Page = "$page:";

    /// <summary><c>$media:hero</c> — a generated media item.</summary>
    public const string Media = "$media:";

    /// <summary><c>$settings:mainMenu</c> — a Menu, Header or Footer from the kit's <c>settings</c>.</summary>
    public const string Settings = "$settings:";

    /// <summary><c>$date:-14</c> — today plus/minus N days (keeps blog dates fresh).</summary>
    public const string Date = "$date:";

    /// <summary>Replaced with the site name chosen at import time.</summary>
    public const string SiteName = "{{siteName}}";
}
