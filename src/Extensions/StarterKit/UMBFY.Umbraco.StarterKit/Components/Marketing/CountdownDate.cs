using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.StarterKit.Components.Schema;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>
/// The Countdown's target moment (0.75). Editors pick it with Umbraco's date, time and time zone picker, which
/// stores the JSON text <c>{"date": "2030-06-15T09:00:00+00:00", "timeZone": "UTC"}</c> (a string, also inside
/// blocks: Umbraco's value converter reads nothing else); earlier versions stored typed ISO text
/// (<c>2030-06-15T09:00:00Z</c>). Both are read, and the upgrade turns stored text into the picker's value.
/// </summary>
public static class CountdownDate
{
    public const string EditorAlias = "Umbraco.DateTimeWithTimeZone";
    public const string EditorUiAlias = "Umb.PropertyEditorUi.DateTimeWithTimeZonePicker";
    public const string PropertyAlias = "targetDate";

    // Stored like the backoffice stores it ("+00:00", not "\u002B00:00").
    private static readonly JsonSerializerOptions Plain = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>The moment in UTC from ISO text or the picker's JSON; null when there is none or it is not a date.</summary>
    public static DateTimeOffset? Parse(string? value)
    {
        string? text = value?.Trim();
        if (text is { Length: > 0 } && text[0] == '{')
        {
            try
            {
                text = JsonNode.Parse(text)?["date"]?.GetValue<string>();
            }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                return null;
            }
        }

        return !string.IsNullOrWhiteSpace(text) &&
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind | DateTimeStyles.AssumeUniversal, out DateTimeOffset moment)
            ? moment.ToUniversalTime()
            : null;
    }

    /// <summary>The picker's value as stored JSON text.</summary>
    public static string PickerJson(DateTimeOffset moment) => PickerValue(moment).ToJsonString(Plain);

    /// <summary>The picker's stored value for a moment (shown in UTC; the editor can switch the time zone).</summary>
    public static JsonObject PickerValue(DateTimeOffset moment) => new()
    {
        ["date"] = moment.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture),
        ["timeZone"] = "UTC",
    };

    /// <summary>
    /// Rewrites the text target dates of Countdown blocks inside a stored block value (any nesting, current and
    /// legacy block formats) to the picker's value. Null when nothing changed; values that are not dates stay.
    /// </summary>
    public static string? ConvertBlockJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || !json.Contains(ComponentSchemaAliases.CountdownContentKey.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
        }

        return root is not null && Convert(root) ? root.ToJsonString(Plain) : null;
    }

    private static bool Convert(JsonNode node)
    {
        bool changed = false;
        switch (node)
        {
            case JsonObject obj:
                if (IsCountdown(obj))
                {
                    // Current format: values[] of { alias, value }. Legacy (before Umbraco 15): the alias is a key.
                    if (obj["values"] is JsonArray values)
                    {
                        foreach (JsonObject entry in values.OfType<JsonObject>())
                        {
                            if (entry["alias"]?.GetValueKind() == JsonValueKind.String &&
                                entry["alias"]!.GetValue<string>() == PropertyAlias &&
                                ToPicker(entry["value"]) is { } picker)
                            {
                                entry["value"] = picker;
                                changed = true;
                            }
                        }
                    }

                    if (ToPicker(obj[PropertyAlias]) is { } legacy)
                    {
                        obj[PropertyAlias] = legacy;
                        changed = true;
                    }
                }

                foreach (KeyValuePair<string, JsonNode?> property in obj.ToList())
                {
                    changed |= ConvertChild(property.Value, replacement => obj[property.Key] = replacement);
                }

                break;
            case JsonArray array:
                for (int i = 0; i < array.Count; i++)
                {
                    int index = i;
                    changed |= ConvertChild(array[i], replacement => array[index] = replacement);
                }

                break;
        }

        return changed;
    }

    /// <summary>Nested block values can be objects, or (older content) JSON held in a string.</summary>
    private static bool ConvertChild(JsonNode? child, Action<JsonNode> replace)
    {
        if (child is JsonObject or JsonArray)
        {
            return Convert(child);
        }

        if (child is JsonValue value && value.GetValueKind() == JsonValueKind.String &&
            ConvertBlockJson(value.GetValue<string>()) is { } nested)
        {
            replace(JsonValue.Create(nested));
            return true;
        }

        return false;
    }

    private static bool IsCountdown(JsonObject obj) =>
        obj["contentTypeKey"]?.GetValueKind() == JsonValueKind.String &&
        Guid.TryParse(obj["contentTypeKey"]!.GetValue<string>(), out Guid key) &&
        key == ComponentSchemaAliases.CountdownContentKey;

    /// <summary>
    /// The picker's stored string for typed text (or a picker value held as an object); null when the value is
    /// already the picker's string, or not a date.
    /// </summary>
    private static JsonValue? ToPicker(JsonNode? value) => value switch
    {
        JsonValue text when text.GetValueKind() == JsonValueKind.String &&
                            text.GetValue<string>().TrimStart() is { } s && !s.StartsWith('{') &&
                            Parse(s) is { } moment => JsonValue.Create(PickerJson(moment)),
        JsonObject picked when Parse(picked.ToJsonString()) is { } moment => JsonValue.Create(PickerJson(moment)),
        _ => null,
    };
}
