using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>
/// Provider-independent contract checks for strict structured-output JSON Schemas.
/// Ensures object properties and <c>required</c> stay aligned, <c>additionalProperties</c> is false,
/// and nested object/array item schemas comply. Does not encode OpenAI-specific keyword allow-lists.
/// </summary>
/// <remarks>
/// M4 Page Composer / nested Block Grid schemas should reuse this validator before transmission.
/// </remarks>
public static class StrictStructuredOutputSchema
{
    public const int MaxEvidenceItemIds = 32;

    public sealed class ValidationResult
    {
        public required bool Accepted { get; init; }
        public string? FailureReason { get; init; }
    }

    public static ValidationResult Validate(string? schemaJson)
    {
        if (string.IsNullOrWhiteSpace(schemaJson))
            return Fail("Structured-output schema is empty.");

        JsonNode? root;
        try
        {
            root = JsonNode.Parse(schemaJson);
        }
        catch (JsonException)
        {
            return Fail("Structured-output schema is not valid JSON.");
        }

        if (root is not JsonObject schema)
            return Fail("Structured-output schema root must be a JSON object.");

        return ValidateObjectSchema(schema, path: "$");
    }

    public static void EnsureValidOrThrow(string schemaJson)
    {
        ValidationResult result = Validate(schemaJson);
        if (!result.Accepted)
        {
            throw new InvalidOperationException(
                result.FailureReason ?? "Structured-output schema failed strict contract validation.");
        }
    }

    private static ValidationResult ValidateObjectSchema(JsonObject schema, string path)
    {
        if (!TryGetType(schema, out string? type) || !string.Equals(type, "object", StringComparison.Ordinal))
            return Fail($"{path}: schema type must be 'object' for strict structured output.");

        if (!schema.TryGetPropertyValue("additionalProperties", out JsonNode? additional)
            || additional is null
            || additional.GetValueKind() != JsonValueKind.False)
        {
            return Fail($"{path}: additionalProperties must be false.");
        }

        if (!schema.TryGetPropertyValue("properties", out JsonNode? propertiesNode)
            || propertiesNode is not JsonObject properties)
        {
            return Fail($"{path}: properties object is required.");
        }

        var propertyNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, JsonNode?> property in properties)
        {
            if (string.IsNullOrWhiteSpace(property.Key))
                return Fail($"{path}: property names must be non-empty.");
            if (!propertyNames.Add(property.Key))
                return Fail($"{path}: duplicate property '{property.Key}'.");
            if (property.Value is not JsonObject propertySchema)
                return Fail($"{path}.{property.Key}: property schema must be an object.");

            ValidationResult nested = ValidateSchemaNode(propertySchema, $"{path}.{property.Key}");
            if (!nested.Accepted)
                return nested;
        }

        if (!schema.TryGetPropertyValue("required", out JsonNode? requiredNode) || requiredNode is not JsonArray required)
            return Fail($"{path}: required must be supplied as an array including every key in properties.");

        var requiredNames = new HashSet<string>(StringComparer.Ordinal);
        foreach (JsonNode? entry in required)
        {
            if (entry is null || entry.GetValueKind() != JsonValueKind.String)
                return Fail($"{path}: required entries must be strings.");
            string name = entry.GetValue<string>();
            if (!propertyNames.Contains(name))
                return Fail($"{path}: required contains undeclared property '{name}'.");
            if (!requiredNames.Add(name))
                return Fail($"{path}: required contains duplicate '{name}'.");
        }

        foreach (string propertyName in propertyNames)
        {
            if (!requiredNames.Contains(propertyName))
                return Fail($"{path}: required is missing property '{propertyName}'.");
        }

        return Ok();
    }

    private static ValidationResult ValidateSchemaNode(JsonObject schema, string path)
    {
        if (!TryGetType(schema, out string? type) || string.IsNullOrWhiteSpace(type))
            return Fail($"{path}: type is required.");

        return type switch
        {
            "object" => ValidateObjectSchema(schema, path),
            "array" => ValidateArraySchema(schema, path),
            "string" or "number" or "integer" or "boolean" or "null" => Ok(),
            _ => Fail($"{path}: unsupported schema type '{type}'."),
        };
    }

    private static ValidationResult ValidateArraySchema(JsonObject schema, string path)
    {
        if (!schema.TryGetPropertyValue("items", out JsonNode? items) || items is not JsonObject itemSchema)
            return Fail($"{path}: array schemas must declare an object items schema.");

        return ValidateSchemaNode(itemSchema, $"{path}.items");
    }

    private static bool TryGetType(JsonObject schema, out string? type)
    {
        type = null;
        if (!schema.TryGetPropertyValue("type", out JsonNode? typeNode) || typeNode is null)
            return false;

        if (typeNode.GetValueKind() == JsonValueKind.String)
        {
            type = typeNode.GetValue<string>();
            return true;
        }

        // Reject union types for strict OpenAI-compatible schemas.
        return false;
    }

    private static ValidationResult Ok() => new() { Accepted = true };

    private static ValidationResult Fail(string reason) =>
        new() { Accepted = false, FailureReason = reason };
}
