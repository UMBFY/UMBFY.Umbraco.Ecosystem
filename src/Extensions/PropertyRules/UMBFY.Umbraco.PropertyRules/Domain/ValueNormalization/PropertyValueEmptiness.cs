using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.PropertyRules.Domain.ValueNormalization;

/// <summary>
/// The family of emptiness semantics a property editor belongs to.
/// <para>
/// Grouping editors rather than listing every alias is deliberate: a site's own editor that
/// stores a picker-shaped array behaves like a picker without this package having to know
/// its name, and an unknown alias falls back to <see cref="Generic"/> instead of guessing.
/// </para>
/// </summary>
public enum PropertyEditorFamily
{
    /// <summary>Anything not recognised: normalization decides, with booleans never empty.</summary>
    Generic = 0,

    /// <summary>A yes/no editor. <c>false</c> is an answer, so such a property is never empty.</summary>
    Boolean = 1,

    /// <summary>A number editor. Zero is an answer; only an absent value is empty.</summary>
    Numeric = 2,

    /// <summary>A picker or multi-value editor storing a JSON array or a delimited list.</summary>
    Collection = 3,

    /// <summary>A rich text or markdown editor storing markup.</summary>
    RichText = 4,

    /// <summary>A Block List, Block Grid or Nested Content value.</summary>
    BlockCollection = 5,
}

/// <summary>
/// Decides whether a property value counts as "not filled in" for a conditional
/// requirement, taking the property editor into account.
/// <para>
/// This exists because generic normalization is not enough. An empty Multi URL Picker
/// persists as the string <c>"[]"</c>, an empty new-style Rich Text editor as
/// <c>{"markup":"&lt;p&gt;&lt;/p&gt;","blocks":{...}}</c>, and an emptied Block List as a
/// JSON object whose <c>contentData</c> is an empty array. Each of those is a non-blank
/// string, so a plain "is this string blank" test accepts it and a conditional requirement
/// silently passes on an empty picker — the defect this type fixes.
/// </para>
/// <para>
/// It is one half of a client/server contract: <c>isValueEmptyForEditor</c> in
/// <c>Client/src/evaluation/emptiness.ts</c> mirrors it rule for rule, and
/// <c>fixtures/emptiness.json</c> asserts the two agree. A change here must be made in both
/// places and covered by a fixture case.
/// </para>
/// </summary>
public static class PropertyValueEmptiness
{
    private static readonly Dictionary<string, PropertyEditorFamily> Families =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["Umbraco.TrueFalse"] = PropertyEditorFamily.Boolean,

            ["Umbraco.Integer"] = PropertyEditorFamily.Numeric,
            ["Umbraco.Decimal"] = PropertyEditorFamily.Numeric,
            ["Umbraco.Slider"] = PropertyEditorFamily.Numeric,

            ["Umbraco.MultiUrlPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.MediaPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.MediaPicker3"] = PropertyEditorFamily.Collection,
            ["Umbraco.ContentPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.MultiNodeTreePicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.MemberPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.MemberGroupPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.UserPicker"] = PropertyEditorFamily.Collection,
            ["Umbraco.Tags"] = PropertyEditorFamily.Collection,
            ["Umbraco.CheckBoxList"] = PropertyEditorFamily.Collection,
            ["Umbraco.DropDown.Flexible"] = PropertyEditorFamily.Collection,

            ["Umbraco.RichText"] = PropertyEditorFamily.RichText,
            ["Umbraco.TinyMCE"] = PropertyEditorFamily.RichText,
            ["Umbraco.MarkdownEditor"] = PropertyEditorFamily.RichText,

            ["Umbraco.BlockList"] = PropertyEditorFamily.BlockCollection,
            ["Umbraco.BlockGrid"] = PropertyEditorFamily.BlockCollection,
            ["Umbraco.NestedContent"] = PropertyEditorFamily.BlockCollection,
        };

    /// <summary>
    /// The family an editor schema alias belongs to. An unknown or absent alias is
    /// <see cref="PropertyEditorFamily.Generic"/>.
    /// </summary>
    public static PropertyEditorFamily FamilyOf(string? editorAlias) =>
        editorAlias is not null && Families.TryGetValue(editorAlias, out PropertyEditorFamily family)
            ? family
            : PropertyEditorFamily.Generic;

    /// <summary>
    /// Whether a raw property value counts as "not filled in" for a conditional requirement.
    /// </summary>
    /// <param name="editorAlias">
    /// The property editor schema alias, e.g. <c>Umbraco.MultiUrlPicker</c>. Pass null when
    /// it is not known; the generic rules then apply.
    /// </param>
    /// <param name="raw">The raw stored or in-editor value.</param>
    public static bool IsEmpty(string? editorAlias, object? raw) =>
        IsEmptyForFamily(FamilyOf(editorAlias), raw);

    /// <summary>Whether a value is empty for a known family.</summary>
    public static bool IsEmptyForFamily(PropertyEditorFamily family, object? raw)
    {
        if (raw is null)
        {
            return true;
        }

        // A real boolean is an answer whatever the editor claims to be: a value of false
        // reaching a text property is still a value.
        if (raw is bool)
        {
            return false;
        }

        if (raw is string blank && string.IsNullOrWhiteSpace(blank))
        {
            return true;
        }

        return family switch
        {
            // "1"/"0" and true/false are both answers; only null and blank are empty, and
            // those are handled above.
            PropertyEditorFamily.Boolean => false,

            PropertyEditorFamily.Numeric => IsNumericEmpty(raw),
            PropertyEditorFamily.Collection => IsCollectionEmpty(raw),
            PropertyEditorFamily.RichText => IsRichTextEmpty(raw),
            PropertyEditorFamily.BlockCollection => IsBlockCollectionEmpty(raw),
            _ => IsGenericEmpty(raw),
        };
    }

    /// <summary>
    /// A number editor is satisfied by zero. Normalization already turns <c>"0"</c> into a
    /// boolean (Umbraco persists True/False that way), so numbers are read directly rather
    /// than through it.
    /// </summary>
    private static bool IsNumericEmpty(object raw) =>
        raw switch
        {
            string text => string.IsNullOrWhiteSpace(text),
            sbyte or byte or short or ushort or int or uint or long or ulong
                or float or double or decimal => false,
            JsonValue value => IsNumericJsonEmpty(value),
            _ => IsGenericEmpty(raw),
        };

    private static bool IsNumericJsonEmpty(JsonValue value)
    {
        if (value.TryGetValue(out decimal _))
        {
            return false;
        }

        return !value.TryGetValue(out string? text) || string.IsNullOrWhiteSpace(text);
    }

    /// <summary>
    /// A picker is empty when it holds no item that carries an identity. This is the case
    /// generic normalization got wrong: <c>"[]"</c> and <c>"[{}]"</c> are non-blank strings.
    /// </summary>
    private static bool IsCollectionEmpty(object raw)
    {
        JsonNode? node = AsJson(raw);

        if (node is JsonArray array)
        {
            return array.Count == 0 || ValueNormalizer.Normalize(array).IsEmpty;
        }

        if (node is JsonObject obj)
        {
            // A single-item picker stored as an object: empty when nothing identifies it.
            return ValueNormalizer.Normalize(obj).IsEmpty;
        }

        // A delimited list of udis or keys, or a single udi. Normalization drops blank
        // entries, so ",," is empty.
        return ValueNormalizer.Normalize(raw).IsEmpty;
    }

    /// <summary>
    /// Rich text is empty when its markup carries no text and no element that is itself
    /// content (an image, an embed, a horizontal rule, a block).
    /// <para>
    /// Umbraco 14+ stores the new Rich Text editor as an object with <c>markup</c> and
    /// <c>blocks</c>; TinyMCE stored a bare HTML string. Both arrive here. An editor that
    /// has been typed into and then cleared leaves <c>&lt;p&gt;&lt;/p&gt;</c> or
    /// <c>&lt;p&gt;&amp;nbsp;&lt;/p&gt;</c> behind, which is why a blank-string test is not
    /// enough.
    /// </para>
    /// </summary>
    private static bool IsRichTextEmpty(object raw)
    {
        JsonNode? node = AsJson(raw);

        if (node is JsonObject obj)
        {
            string? markup = obj["markup"] is JsonValue markupValue
                && markupValue.TryGetValue(out string? text)
                    ? text
                    : null;

            bool hasBlocks = obj["blocks"] is { } blocks && !IsBlockCollectionEmpty(blocks);

            return !hasBlocks && IsMarkupEmpty(markup);
        }

        return IsMarkupEmpty(raw as string ?? raw.ToString());
    }

    /// <summary>Markup carrying neither text nor a content element.</summary>
    private static bool IsMarkupEmpty(string? markup)
    {
        if (string.IsNullOrWhiteSpace(markup))
        {
            return true;
        }

        // Void and embedded elements are content even with no text around them.
        foreach (string element in ContentElements)
        {
            if (markup.Contains("<" + element, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return StripMarkup(markup).Length == 0;
    }

    private static readonly string[] ContentElements =
    [
        "img", "iframe", "video", "audio", "embed", "object", "source", "hr", "table",
        "svg", "canvas", "umb-rte-block", "umb-rte-block-inline", "input", "picture",
    ];

    /// <summary>
    /// Removes tags and the entities an emptied editor leaves behind, then trims. Written
    /// as a hand-rolled scan rather than a regular expression so no pattern can backtrack
    /// on a large pasted document (§13 of the specification bounds regex work; this path
    /// runs on every publish).
    /// </summary>
    private static string StripMarkup(string markup)
    {
        var builder = new System.Text.StringBuilder(markup.Length);
        bool inTag = false;

        foreach (char character in markup)
        {
            switch (character)
            {
                case '<':
                    inTag = true;
                    break;
                case '>':
                    inTag = false;
                    break;
                default:
                    if (!inTag)
                    {
                        builder.Append(character);
                    }

                    break;
            }
        }

        return builder
            .Replace("&nbsp;", " ")
            .Replace("&#160;", " ")
            .Replace("&zwnj;", " ")
            .Replace(" ", " ")
            .Replace("​", " ")
            .ToString()
            .Trim();
    }

    /// <summary>
    /// A block editor value is empty when it holds no block. The value is a JSON object with
    /// <c>layout</c>, <c>contentData</c> and <c>settingsData</c>; clearing every block leaves
    /// the object in place with empty arrays, so the string is never blank.
    /// </summary>
    private static bool IsBlockCollectionEmpty(object raw)
    {
        JsonNode? node = AsJson(raw);

        return node switch
        {
            JsonObject obj => obj["contentData"] is not JsonArray contentData || contentData.Count == 0,

            // Nested Content stored a bare array of items.
            JsonArray array => array.Count == 0,
            _ => ValueNormalizer.Normalize(raw).IsEmpty,
        };
    }

    /// <summary>
    /// The fallback: normalization decides. A boolean is handled before this is reached, so
    /// <c>false</c> never counts as empty.
    /// </summary>
    private static bool IsGenericEmpty(object raw)
    {
        // An explicitly empty JSON array is empty whatever editor produced it. Normalization
        // agrees, but saying it here keeps the generic path readable next to the others.
        if (AsJson(raw) is JsonArray array && array.Count == 0)
        {
            return true;
        }

        return ValueNormalizer.Normalize(raw).IsEmpty;
    }

    /// <summary>
    /// The value as JSON, when it is JSON. A string is only parsed when it looks like JSON,
    /// so an ordinary sentence is never run through the parser.
    /// </summary>
    private static JsonNode? AsJson(object raw)
    {
        switch (raw)
        {
            // A value read out of a block's values array is a JsonValue; when it wraps a
            // string, the string is what carries the editor's JSON.
            case JsonValue value when value.TryGetValue(out string? text) && text is not null:
                return AsJson(text);

            case JsonNode node:
                return node;
            case JsonElement element:
                try
                {
                    return JsonNode.Parse(element.GetRawText());
                }
                catch (JsonException)
                {
                    return null;
                }

            case string text:
            {
                string trimmed = text.AsSpan().Trim().ToString();
                if (trimmed.Length < 2 || trimmed[0] is not ('[' or '{'))
                {
                    return null;
                }

                try
                {
                    return JsonNode.Parse(trimmed);
                }
                catch (JsonException)
                {
                    return null;
                }
            }

            default:
                return null;
        }
    }
}
