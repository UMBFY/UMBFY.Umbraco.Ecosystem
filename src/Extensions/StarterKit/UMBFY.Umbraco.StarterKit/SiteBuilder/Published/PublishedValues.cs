using System.Collections;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Blocks;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Published;

/// <summary>
/// Defensive readers for published property values. Every reader tolerates missing properties,
/// legacy value shapes, and converter differences between Umbraco 17 and 18 — rendering a page
/// must never fail because one property holds an unexpected value.
/// </summary>
public static class PublishedValues
{
    /// <summary>Raw converted value, or null when the property is missing or conversion throws.</summary>
    public static object? Raw(IPublishedElement? element, string alias)
    {
        if (element is null || string.IsNullOrWhiteSpace(alias))
        {
            return null;
        }

        try
        {
            IPublishedProperty? property = element.GetProperty(alias);
            if (property is null || !property.HasValue())
            {
                return null;
            }

            return property.GetValue();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    public static bool Has(IPublishedElement? element, string alias) => Raw(element, alias) is not null;

    /// <summary>Plain text value (trimmed). Empty strings become null.</summary>
    public static string? Text(IPublishedElement? element, string alias) => AsText(Raw(element, alias));

    /// <summary>First non-empty text value among the aliases (supports legacy fallbacks).</summary>
    public static string? FirstText(IPublishedElement? element, params string[] aliases)
    {
        foreach (string alias in aliases)
        {
            string? value = Text(element, alias);
            if (value is not null)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Rich text markup as produced by the Rich Text value converter.</summary>
    public static string? Html(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            null => null,
            IHtmlEncodedString html => NullIfEmpty(html.ToHtmlString()),
            _ => AsText(raw),
        };
    }

    public static bool Bool(IPublishedElement? element, string alias, bool defaultValue = false)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            null => defaultValue,
            bool b => b,
            int i => i != 0,
            long l => l != 0,
            string s when bool.TryParse(s, out bool parsed) => parsed,
            string s when s == "1" => true,
            string s when s == "0" => false,
            _ => defaultValue,
        };
    }

    public static int? Int(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            null => null,
            int i => i,
            long l when l is >= int.MinValue and <= int.MaxValue => (int)l,
            decimal d => (int)Math.Round(d),
            double d => (int)Math.Round(d),
            string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) => parsed,
            _ => null,
        };
    }

    public static decimal? Decimal(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            null => null,
            decimal d => d,
            int i => i,
            long l => l,
            double d => (decimal)d,
            string s when decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out decimal parsed) => parsed,
            _ => null,
        };
    }

    /// <summary>Date picker value (empty / min dates are treated as "not set").</summary>
    public static DateTime? Date(IPublishedElement? element, string alias)
    {
        DateTime? value = Raw(element, alias) switch
        {
            DateTime dt => dt,
            DateTimeOffset dto => dto.DateTime,
            string s when DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsed) => parsed,
            _ => null,
        };
        return value is { Year: > 1 } ? value : null;
    }

    /// <summary>Links from a Multi URL Picker (single or multiple), mapped to the UMBFY link contract.</summary>
    public static IReadOnlyList<UmbfyLinkInput> Links(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        IEnumerable<Link> links = raw switch
        {
            Link single => [single],
            IEnumerable<Link> many => many,
            _ => [],
        };

        List<UmbfyLinkInput> result = [];
        foreach (Link link in links)
        {
            if (string.IsNullOrWhiteSpace(link.Url))
            {
                continue;
            }

            string label = string.IsNullOrWhiteSpace(link.Name) ? link.Url! : link.Name!;
            result.Add(new UmbfyLinkInput(label.Trim(), Url: link.Url, Target: link.Target));
        }

        return result;
    }

    public static UmbfyLinkInput? Link(IPublishedElement? element, string alias) => Links(element, alias).FirstOrDefault();

    /// <summary>Element items from a Block List (or any enumerable of elements).</summary>
    public static IReadOnlyList<IPublishedElement> Elements(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            BlockListModel list => list.Select(i => i.Content).Where(c => c is not null).ToArray(),
            IEnumerable<BlockListItem> items => items.Select(i => i.Content).Where(c => c is not null).ToArray(),
            IEnumerable<IPublishedElement> elements => elements.ToArray(),
            _ => [],
        };
    }

    /// <summary>Block List items with their settings element (null when the block has no settings).</summary>
    public static IReadOnlyList<(IPublishedElement Content, IPublishedElement? Settings)> ElementsWithSettings(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            IEnumerable<BlockListItem> items => items.Where(i => i.Content is not null).Select(i => (i.Content, (IPublishedElement?)i.Settings)).ToArray(),
            IEnumerable<IPublishedElement> elements => elements.Select(e => (e, (IPublishedElement?)null)).ToArray(),
            _ => [],
        };
    }

    public static IPublishedContent? Content(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            IPublishedContent content => content,
            IEnumerable<IPublishedContent> many => many.FirstOrDefault(),
            _ => null,
        };
    }

    public static IReadOnlyList<IPublishedContent> ContentList(IPublishedElement? element, string alias)
    {
        object? raw = Raw(element, alias);
        return raw switch
        {
            IPublishedContent content => [content],
            IEnumerable<IPublishedContent> many => many.ToArray(),
            _ => [],
        };
    }

    /// <summary>
    /// Deserializes a JSON style value (UMBFY appearance editors store JSON). Returns null for
    /// missing, malformed, or unsafe values instead of throwing.
    /// </summary>
    /// <summary>A JSON property value as its raw JSON text (Plain.Json editors).</summary>
    public static string? JsonText(IPublishedElement? element, string alias) => AsJson(Raw(element, alias));

    public static T? Json<T>(IPublishedElement? element, string alias)
        where T : class
    {
        string? json = AsJson(Raw(element, alias));
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return PropertyEditorJson.Deserialize<T>(json);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException or NotSupportedException)
        {
            return null;
        }
    }

    internal static string? AsText(object? raw) => raw switch
    {
        null => null,
        string s => NullIfEmpty(s.Trim()),
        IHtmlEncodedString html => NullIfEmpty(html.ToHtmlString()?.Trim()),
        JsonValue value when value.TryGetValue(out string? s) => NullIfEmpty(s?.Trim()),
        JsonArray array => array.Select(n => AsText(n)).FirstOrDefault(v => v is not null),
        IEnumerable<string> strings => strings.Select(s => NullIfEmpty(s?.Trim())).FirstOrDefault(v => v is not null),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => NullIfEmpty(raw.ToString()?.Trim()),
    };

    internal static string? AsJson(object? raw)
    {
        switch (raw)
        {
            case null:
                return null;
            case string s:
                return s;
            case JsonNode node:
                return node.ToJsonString();
            case JsonElement element:
                return element.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null ? null : element.GetRawText();
            case JsonDocument document:
                return document.RootElement.GetRawText();
            case IHtmlEncodedString html:
                return html.ToHtmlString();
            case IEnumerable and not IDictionary:
                return null;
            default:
                try
                {
                    return JsonSerializer.Serialize(raw);
                }
                catch (NotSupportedException)
                {
                    return null;
                }
        }
    }

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
