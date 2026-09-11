using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.Shared.Diagnostics;

namespace UMBFY.Ecosystem.Application.Services;

/// <summary>Server-side diagnostics JSON sanitizer reusing Shared sensitivity rules.</summary>
public static class DiagnosticsJsonSanitizer
{
    public static string? SanitizeOrNull(string? diagnosticsJson)
    {
        if (string.IsNullOrWhiteSpace(diagnosticsJson))
        {
            return null;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(diagnosticsJson);
            JsonNode? node = JsonNode.Parse(diagnosticsJson);
            if (node is null)
            {
                return null;
            }

            SanitizeNode(node, parentKey: null);
            return node.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static void SanitizeNode(JsonNode node, string? parentKey)
    {
        if (node is JsonObject obj)
        {
            var removals = new List<string>();
            foreach (KeyValuePair<string, JsonNode?> property in obj)
            {
                string key = property.Key;
                if (UmbfyDiagnosticsSanitizer.LooksSensitiveKey(key)
                    || UmbfyDiagnosticsSanitizer.LooksSensitiveKey(parentKey))
                {
                    removals.Add(key);
                    continue;
                }

                if (property.Value is JsonValue value
                    && value.TryGetValue(out string? text)
                    && UmbfyDiagnosticsSanitizer.LooksSensitiveValue(text))
                {
                    removals.Add(key);
                    continue;
                }

                if (property.Value is not null)
                {
                    SanitizeNode(property.Value, key);
                }
            }

            foreach (string key in removals)
            {
                obj.Remove(key);
            }
        }
        else if (node is JsonArray array)
        {
            foreach (JsonNode? item in array)
            {
                if (item is not null)
                {
                    SanitizeNode(item, parentKey);
                }
            }
        }
    }
}
