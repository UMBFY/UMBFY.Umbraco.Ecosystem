using System.Text.Json;

namespace UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

/// <summary>
/// AI services answer HTTP 429 for "too busy" and for "no credit left". Waiting only helps with the first.
/// </summary>
public static class AiProviderQuota
{
    private static readonly string[] Codes =
        ["insufficient_quota", "credit_balance_exhausted", "billing_hard_limit_reached", "billing_not_active"];

    /// <summary>True when the error body says that the account has no credit or has reached its spending limit.</summary>
    public static bool IsExhausted(string? errorBody)
    {
        if (string.IsNullOrWhiteSpace(errorBody))
            return false;
        try
        {
            using JsonDocument document = JsonDocument.Parse(errorBody);
            JsonElement root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                root = root[0];
            if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("error", out JsonElement error))
                root = error;
            return root.ValueKind == JsonValueKind.Object && (Matches(root, "code") || Matches(root, "type"));
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool Matches(JsonElement error, string property) =>
        error.TryGetProperty(property, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
        && Codes.Contains(value.GetString(), StringComparer.OrdinalIgnoreCase);
}
