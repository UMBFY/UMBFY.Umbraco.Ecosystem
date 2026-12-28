using System.Text.Json.Nodes;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAI;

/// <summary>
/// OpenAI-specific structured-output schema compatibility checks. Provider-independent strictness
/// (required/properties alignment) lives in Content Studio core; this layer rejects keywords OpenAI
/// strict JSON Schema does not accept.
/// </summary>
internal static class OpenAiStrictSchemaCompatibility
{
    private static readonly HashSet<string> UnsupportedKeywords = new(StringComparer.Ordinal)
    {
        "uniqueItems",
        "patternProperties",
        "dependencies",
        "dependentSchemas",
        "dependentRequired",
        "if",
        "then",
        "else",
        "not",
        "oneOf",
        "anyOf",
        "allOf",
        "$ref",
        "$defs",
        "definitions",
        "unevaluatedProperties",
        "unevaluatedItems",
    };

    public static void EnsureCompatibleOrThrow(JsonNode schema)
    {
        Walk(schema, path: "schema");
    }

    private static void Walk(JsonNode? node, string path)
    {
        if (node is null)
            return;

        if (node is JsonObject obj)
        {
            foreach (KeyValuePair<string, JsonNode?> property in obj)
            {
                if (UnsupportedKeywords.Contains(property.Key))
                {
                    throw new OpenAiProviderException(new AiProviderError(
                        AiProviderErrorKind.Configuration,
                        $"OpenAI strict structured output rejects schema keyword '{property.Key}' at {path}.",
                        false));
                }

                Walk(property.Value, $"{path}.{property.Key}");
            }

            return;
        }

        if (node is JsonArray array)
        {
            int index = 0;
            foreach (JsonNode? entry in array)
            {
                Walk(entry, $"{path}[{index}]");
                index++;
            }
        }
    }
}
