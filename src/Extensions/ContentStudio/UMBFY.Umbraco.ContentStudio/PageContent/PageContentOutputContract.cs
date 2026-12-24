using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Generation;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

public sealed record PageContentOutputResult(IReadOnlyList<PageContentValue>? Values, string? FailureReason);

/// <summary>The JSON one section may return, and the server's own check of what came back.</summary>
public static class PageContentOutputContract
{
    public static string BuildSchema(IReadOnlyList<PageContentField> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.Count == 0)
            throw new InvalidOperationException("A section without writable fields has no schema.");

        string json = ObjectSchema(fields).ToJsonString();
        StrictStructuredOutputSchema.EnsureValidOrThrow(json);
        return json;
    }

    public static PageContentOutputResult Validate(IReadOnlyList<PageContentField> fields, string? outputJson)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (string.IsNullOrWhiteSpace(outputJson))
            return Fail("The answer was empty.");
        if (GenerationOutputValidator.HasDuplicatePropertyNames(outputJson))
            return Fail("The answer contained duplicate field names.");

        try
        {
            using JsonDocument document = JsonDocument.Parse(outputJson);
            PageContentOutputResult result = ReadObject(fields, document.RootElement, string.Empty);
            return result.Values is { Count: 0 } ? Fail("The answer contained no text.") : result;
        }
        catch (JsonException)
        {
            return Fail("The answer was not valid JSON.");
        }
    }

    private static JsonObject ObjectSchema(IReadOnlyList<PageContentField> fields)
    {
        var properties = new JsonObject();
        var required = new JsonArray();
        foreach (PageContentField field in fields)
        {
            properties[field.Key] = field switch
            {
                { Kind: PropertyEditorKind.BlockList } => new JsonObject
                {
                    ["type"] = "array",
                    ["minItems"] = field.MinItems,
                    ["maxItems"] = field.MaxItems,
                    ["items"] = ObjectSchema(field.ItemFields),
                },
                { AllowedValues.Count: > 0 } => new JsonObject
                {
                    ["type"] = "string",
                    ["enum"] = new JsonArray([.. field.AllowedValues.Select(v => (JsonNode)v)]),
                },
                _ => new JsonObject
                {
                    ["type"] = "string",
                    ["minLength"] = field.Mandatory ? 1 : 0,
                    ["maxLength"] = field.MaxChars,
                },
            };
            required.Add(field.Key);
        }

        return new JsonObject
        {
            ["type"] = "object",
            ["additionalProperties"] = false,
            ["required"] = required,
            ["properties"] = properties,
        };
    }

    private static PageContentOutputResult ReadObject(IReadOnlyList<PageContentField> fields, JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
            return Fail($"{(path.Length == 0 ? "The answer" : path)} must be a JSON object.");

        foreach (JsonProperty property in element.EnumerateObject())
        {
            if (fields.All(f => f.Key != property.Name))
                return Fail($"Unexpected field '{path}{property.Name}'.");
        }

        var values = new List<PageContentValue>();
        foreach (PageContentField field in fields)
        {
            string name = path + field.Key;
            if (!element.TryGetProperty(field.Key, out JsonElement raw))
                return Fail($"Missing field '{name}'.");

            PageContentOutputResult read = field.Kind == PropertyEditorKind.BlockList
                ? ReadItems(field, raw, name)
                : ReadText(field, raw, name);
            if (read.Values is null)
                return read;
            values.AddRange(read.Values);
        }

        return new PageContentOutputResult(values, null);
    }

    private static PageContentOutputResult ReadItems(PageContentField field, JsonElement raw, string name)
    {
        if (raw.ValueKind != JsonValueKind.Array)
            return Fail($"Field '{name}' must be a list.");

        var items = new List<PageContentItem>();
        foreach (JsonElement entry in raw.EnumerateArray())
        {
            PageContentOutputResult item = ReadObject(field.ItemFields, entry, $"{name}[{items.Count}].");
            if (item.Values is null)
                return item;
            if (item.Values.Count > 0)
                items.Add(new PageContentItem(item.Values));
        }

        if (items.Count < field.MinItems || items.Count > field.MaxItems)
            return Fail($"Field '{name}' needs between {field.MinItems} and {field.MaxItems} items.");

        return items.Count == 0
            ? new PageContentOutputResult([], null)
            : new PageContentOutputResult([Value(field) with { Items = items }], null);
    }

    private static PageContentOutputResult ReadText(PageContentField field, JsonElement raw, string name)
    {
        if (raw.ValueKind != JsonValueKind.String)
            return Fail($"Field '{name}' must be a string.");

        string text = (raw.GetString() ?? string.Empty).Trim();
        if (field.Kind == PropertyEditorKind.ShortText)
            text = text.ReplaceLineEndings(" ");

        // An optional field left empty is a valid answer, even when the property has a pattern.
        if (text.Length == 0 && !field.Mandatory)
            return new PageContentOutputResult([], null);

        if (field.AllowedValues.Count > 0)
        {
            return field.AllowedValues.Contains(text, StringComparer.Ordinal)
                ? new PageContentOutputResult([Value(field) with { Text = text }], null)
                : Fail($"Field '{name}' must be one of the listed values.");
        }

        GenerationValidationResult checkedField = GenerationOutputValidator.ValidateField(
            new GenerationPlanItem
            {
                Role = name,
                PropertyTypeKey = Guid.Empty,
                PropertyAlias = field.Alias,
                EditorKind = field.Kind,
                PropertyEditorAlias = string.Empty,
                BindingFingerprint = string.Empty,
                Mandatory = field.Mandatory,
                MaxChars = field.MaxChars,
                ValidationRegExp = field.ValidationRegExp,
            },
            text);
        return checkedField.Accepted
            ? new PageContentOutputResult([Value(field) with { Text = checkedField.Values![name] }], null)
            : Fail(checkedField.FailureReason ?? $"Field '{name}' was not accepted.");
    }

    private static PageContentValue Value(PageContentField field) =>
        new() { Key = field.Key, Name = field.Name, Kind = field.Kind };

    private static PageContentOutputResult Fail(string reason) => new(null, reason);
}
