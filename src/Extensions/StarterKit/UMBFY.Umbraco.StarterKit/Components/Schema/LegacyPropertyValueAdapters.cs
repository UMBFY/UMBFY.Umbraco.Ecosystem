using System.Text.Json;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Non-destructive adapters that prefer structured property values and fall back to legacy
/// Textstring/Textarea JSON fields (<c>buttonsJson</c>, <c>itemsJson</c>, <c>mediaUrl</c>).
/// </summary>
public static class LegacyPropertyValueAdapters
{
    public const string ButtonsStructuredAlias = "buttons";
    public const string ButtonsLegacyAlias = "buttonsJson";
    public const string ItemsStructuredAlias = "items";
    public const string ItemsLegacyAlias = "itemsJson";
    public const string MediaStructuredAlias = "media";
    public const string MediaLegacyAlias = "mediaUrl";
    public const string PlansStructuredAlias = "plans";
    public const string PlansLegacyAlias = "plansJson";
    public const string LinkStructuredAlias = "link";
    public const string UrlLegacyAlias = "url";

    /// <summary>
    /// Returns structured value when present; otherwise returns legacy value.
    /// Does not mutate stored content.
    /// </summary>
    public static string? PreferStructuredOrLegacy(string? structured, string? legacy)
    {
        if (!string.IsNullOrWhiteSpace(structured))
        {
            return structured;
        }

        return string.IsNullOrWhiteSpace(legacy) ? null : legacy;
    }

    public static bool TryParseLegacyJsonArray(string? legacyJson, out JsonElement array)
    {
        array = default;
        if (string.IsNullOrWhiteSpace(legacyJson))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(legacyJson);
            if (document.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            array = document.RootElement.Clone();
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static IReadOnlyList<string> InventoryLegacyAliases() =>
    [
        ButtonsLegacyAlias,
        ItemsLegacyAlias,
        MediaLegacyAlias,
        PlansLegacyAlias,
        UrlLegacyAlias,
        "featuresJson",
    ];

    public static IReadOnlyDictionary<string, string> StructuredReplacements { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ButtonsLegacyAlias] = ButtonsStructuredAlias,
            [ItemsLegacyAlias] = ItemsStructuredAlias,
            [MediaLegacyAlias] = MediaStructuredAlias,
            [PlansLegacyAlias] = PlansStructuredAlias,
            [UrlLegacyAlias] = LinkStructuredAlias,
            ["featuresJson"] = "features",
        };
}
