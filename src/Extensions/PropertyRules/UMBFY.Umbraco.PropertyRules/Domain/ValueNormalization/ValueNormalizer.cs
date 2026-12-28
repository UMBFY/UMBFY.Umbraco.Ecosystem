using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

/// <summary>
/// Turns a raw Umbraco property value into a <see cref="NormalizedValue"/>.
/// <para>
/// This is one half of the client/server contract (ADR-0019 D6). The rules below are
/// mirrored exactly by <c>normalizeValue</c> in the TypeScript evaluator and asserted by
/// the shared fixtures, so any change here must be made in both places:
/// </para>
/// <list type="number">
/// <item>null, empty and whitespace-only strings are <see cref="NormalizedValue.Empty"/>.</item>
/// <item><see cref="bool"/> is boolean. The strings <c>"1"</c>/<c>"0"</c> and
/// <c>"true"</c>/<c>"false"</c> are boolean, because Umbraco persists True/False as
/// <c>"1"</c> or <c>"0"</c> but the editor hands over a real boolean.</item>
/// <item>Numbers stay numbers; numeric strings are parsed with invariant culture only, so
/// a comma is never read as a decimal separator.</item>
/// <item>ISO-8601 date strings and <see cref="DateTime"/> become UTC dates.</item>
/// <item>A JSON array, or a string holding one, becomes a collection of item keys. An
/// object item contributes its first present identity field, in this order:
/// <c>key</c>, <c>unique</c>, <c>id</c>, <c>udi</c>, <c>contentKey</c>, <c>mediaKey</c>,
/// <c>url</c>, <c>value</c>, <c>name</c>. This covers pickers, Multi URL Picker, tags
/// and block editor layouts without special-casing each editor.</item>
/// <item>Comma-separated strings become collections only when they contain a comma, so a
/// sentence with no comma stays text.</item>
/// <item>Anything else is text.</item>
/// </list>
/// </summary>
public static class ValueNormalizer
{
    private static readonly string[] IdentityFields =
    [
        "key", "unique", "id", "udi", "contentKey", "mediaKey", "url", "value", "name",
    ];

    private static readonly string[] DateFormats =
    [
        "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
        "yyyy-MM-ddTHH:mm:ssK",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-dd HH:mm:ss",
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-dd",
    ];

    /// <summary>Normalizes a raw property value.</summary>
    public static NormalizedValue Normalize(object? raw) => Normalize(raw, depth: 0);

    private static NormalizedValue Normalize(object? raw, int depth)
    {
        // Guard against a pathological nesting chain in imported or hand-edited values.
        if (depth > 4)
        {
            return NormalizedValue.Empty;
        }

        switch (raw)
        {
            case null:
                return NormalizedValue.Empty;
            case bool b:
                return NormalizedValue.FromBoolean(b);
            case string s:
                return NormalizeString(s, depth);
            case DateTimeOffset dto:
                return NormalizedValue.FromDate(dto);
            case DateTime dt:
                return NormalizedValue.FromDate(
                    dt.Kind == DateTimeKind.Unspecified
                        ? new DateTimeOffset(dt, TimeSpan.Zero)
                        : new DateTimeOffset(dt));
            case decimal dec:
                return NormalizedValue.FromNumber(dec);
            case sbyte or byte or short or ushort or int or uint or long or ulong:
                return NormalizedValue.FromNumber(Convert.ToDecimal(raw, CultureInfo.InvariantCulture));
            case float or double:
                double d = Convert.ToDouble(raw, CultureInfo.InvariantCulture);
                return double.IsFinite(d)
                    ? NormalizedValue.FromNumber((decimal)d)
                    : NormalizedValue.Empty;
            case Guid guid:
                return NormalizedValue.FromText(guid.ToString("D", CultureInfo.InvariantCulture));
            case JsonNode node:
                return NormalizeJson(node, depth);
            case JsonElement element:
                return NormalizeJson(JsonNode.Parse(element.GetRawText()), depth);
            case System.Collections.IEnumerable enumerable:
                return NormalizedValue.FromCollection(
                    enumerable.Cast<object?>().Select(item => ItemKey(item, depth + 1)));
            default:
                return NormalizedValue.FromText(
                    Convert.ToString(raw, CultureInfo.InvariantCulture));
        }
    }

    private static NormalizedValue NormalizeString(string value, int depth)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return NormalizedValue.Empty;
        }

        string trimmed = value.Trim();

        // Umbraco persists True/False as "1"/"0"; the editor hands over a real boolean.
        // Both must reach the same normalized boolean or isTrue/isFalse would disagree
        // between the editor and publish.
        switch (trimmed)
        {
            case "1" or "true" or "True" or "TRUE":
                return NormalizedValue.FromBoolean(true);
            case "0" or "false" or "False" or "FALSE":
                return NormalizedValue.FromBoolean(false);
        }

        if (LooksLikeJson(trimmed)
            && TryParseJson(trimmed, out JsonNode? node))
        {
            return NormalizeJson(node, depth + 1);
        }

        if (decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal number))
        {
            return NormalizedValue.FromNumber(number);
        }

        if (TryParseDate(trimmed, out DateTimeOffset date))
        {
            return NormalizedValue.FromDate(date);
        }

        // Umbraco stores several multi-pickers as a comma-separated list of udis or keys.
        if (trimmed.Contains(',', StringComparison.Ordinal))
        {
            return NormalizedValue.FromCollection(trimmed.Split(','));
        }

        return NormalizedValue.FromText(trimmed);
    }

    private static NormalizedValue NormalizeJson(JsonNode? node, int depth)
    {
        switch (node)
        {
            case null:
                return NormalizedValue.Empty;
            case JsonArray array:
                return NormalizedValue.FromCollection(
                    array.Select(item => ItemKey(item, depth + 1)));
            case JsonObject obj:
            {
                string? key = ObjectIdentity(obj);
                return key is null ? NormalizedValue.Empty : NormalizedValue.FromText(key);
            }
            case JsonValue jsonValue:
            {
                if (jsonValue.TryGetValue(out bool b))
                {
                    return NormalizedValue.FromBoolean(b);
                }

                if (jsonValue.TryGetValue(out decimal dec))
                {
                    return NormalizedValue.FromNumber(dec);
                }

                return jsonValue.TryGetValue(out string? s)
                    ? NormalizeString(s ?? string.Empty, depth)
                    : NormalizedValue.Empty;
            }

            default:
                return NormalizedValue.Empty;
        }
    }

    /// <summary>Reduces a collection item to the single key the collection operators compare.</summary>
    private static string? ItemKey(object? item, int depth)
    {
        if (depth > 5)
        {
            return null;
        }

        switch (item)
        {
            case null:
                return null;
            case string s:
                return string.IsNullOrWhiteSpace(s) ? null : s.Trim();
            case JsonObject obj:
                return ObjectIdentity(obj);
            case JsonValue jsonValue:
                return jsonValue.TryGetValue(out string? text)
                    ? (string.IsNullOrWhiteSpace(text) ? null : text.Trim())
                    : jsonValue.ToJsonString().Trim('"');
            case JsonNode node:
                return node.ToJsonString();
        }

        NormalizedValue normalized = Normalize(item, depth);
        string projected = normalized.AsText();
        return string.IsNullOrWhiteSpace(projected) ? null : projected;
    }

    private static string? ObjectIdentity(JsonObject obj)
    {
        foreach (string field in IdentityFields)
        {
            if (!obj.TryGetPropertyValue(field, out JsonNode? candidate) || candidate is null)
            {
                continue;
            }

            if (candidate is JsonValue value)
            {
                if (value.TryGetValue(out string? text) && !string.IsNullOrWhiteSpace(text))
                {
                    return text.Trim();
                }

                if (value.TryGetValue(out decimal number))
                {
                    return number.ToString(CultureInfo.InvariantCulture);
                }

                if (value.TryGetValue(out bool flag))
                {
                    return flag ? "true" : "false";
                }
            }
            else if (candidate is JsonObject nested)
            {
                string? nestedKey = ObjectIdentity(nested);
                if (nestedKey is not null)
                {
                    return nestedKey;
                }
            }
        }

        return null;
    }

    private static bool LooksLikeJson(string value) =>
        value.Length > 1
        && (value[0] is '[' or '{')
        && (value[^1] is ']' or '}');

    private static bool TryParseJson(string value, out JsonNode? node)
    {
        try
        {
            node = JsonNode.Parse(value);
            return true;
        }
        catch (JsonException)
        {
            node = null;
            return false;
        }
    }

    private static bool TryParseDate(string value, out DateTimeOffset date)
    {
        // Explicit formats only. A free-text parse would accept "5" as a date on some
        // cultures and make numeric comparisons behave differently per server.
        return DateTimeOffset.TryParseExact(
            value,
            DateFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out date);
    }
}
