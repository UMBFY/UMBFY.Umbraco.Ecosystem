using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Deterministic JSON serialization for design token documents.
/// </summary>
public static class DesignTokenSerializer
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    public static string Serialize(DesignTokens tokens)
    {
        ArgumentNullException.ThrowIfNull(tokens);
        return JsonSerializer.Serialize(tokens, Options);
    }

    public static DesignTokens Deserialize(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        DesignTokens? tokens = JsonSerializer.Deserialize<DesignTokens>(json, Options);
        return tokens ?? throw new JsonException("Design token document deserialized to null.");
    }

    private static JsonSerializerOptions CreateOptions() =>
        new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
            PropertyNameCaseInsensitive = false,
            AllowTrailingCommas = false,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };
}
