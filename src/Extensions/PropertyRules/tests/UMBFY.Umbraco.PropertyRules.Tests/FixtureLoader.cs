using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.PropertyRules.Tests;

/// <summary>
/// Reads the shared client/server fixtures. The same files drive the Vitest suite, so a
/// divergence between the two evaluators fails here as well as there (ADR-0019 D6).
/// </summary>
internal static class FixtureLoader
{
    /// <summary>Loads the <c>cases</c> array of a fixture file.</summary>
    internal static JsonArray LoadCases(string fileName)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "fixtures", fileName);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Shared fixture '{fileName}' was not found at '{path}'. It is copied into the test "
                + "output by the project file; if that item was removed, the client/server contract "
                + "is no longer being asserted.",
                path);
        }

        JsonNode? root = JsonNode.Parse(
            File.ReadAllText(path),
            documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip });

        return root?["cases"] as JsonArray
            ?? throw new InvalidOperationException($"Fixture '{fileName}' has no 'cases' array.");
    }

    /// <summary>
    /// Maps a fixture's readable property alias to a deterministic GUID.
    /// <para>
    /// The fixtures address properties by alias so they stay legible, but the engine keys on
    /// GUIDs as it does in production. Both suites derive the same GUID from the same alias:
    /// the first 16 bytes of the SHA-256 of the lower-cased alias, with the RFC 4122 version
    /// and variant bits set. The TypeScript loader implements the identical function.
    /// </para>
    /// </summary>
    internal static Guid KeyForAlias(string alias)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(alias);

        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(alias.ToLowerInvariant()));
        byte[] bytes = new byte[16];
        Array.Copy(hash, bytes, 16);

        // Version 5, variant RFC 4122. Matches the TypeScript side byte for byte.
        bytes[6] = (byte)((bytes[6] & 0x0F) | 0x50);
        bytes[8] = (byte)((bytes[8] & 0x3F) | 0x80);

        // Guid's constructor reads the first three groups little-endian on every platform,
        // so build the string form instead: that is what the TypeScript side produces.
        string hex = Convert.ToHexString(bytes).ToLowerInvariant();
        return Guid.Parse(
            $"{hex[..8]}-{hex[8..12]}-{hex[12..16]}-{hex[16..20]}-{hex[20..]}");
    }

    /// <summary>Unwraps a fixture JSON node into the raw CLR value the normalizer receives.</summary>
    internal static object? ToRawValue(JsonNode? node)
    {
        switch (node)
        {
            case null:
                return null;
            case JsonValue value:
                if (value.TryGetValue(out bool flag))
                {
                    return flag;
                }

                if (value.TryGetValue(out decimal number))
                {
                    return number;
                }

                return value.TryGetValue(out string? text) ? text : null;
            default:
                // Arrays and objects are handed over as JsonNode, which is exactly what the
                // normalizer accepts from a block editor value.
                return node;
        }
    }

    /// <summary>Reads a required string from a fixture case.</summary>
    internal static string RequiredString(JsonNode caseNode, string property) =>
        caseNode[property]?.GetValue<string>()
        ?? throw new InvalidOperationException($"Fixture case is missing '{property}'.");

    /// <summary>Reads a string array, defaulting to empty.</summary>
    internal static string[] StringArray(JsonNode caseNode, string property) =>
        caseNode[property] is JsonArray array
            ? array.Select(item => item?.GetValue<string>() ?? string.Empty).ToArray()
            : [];
}
