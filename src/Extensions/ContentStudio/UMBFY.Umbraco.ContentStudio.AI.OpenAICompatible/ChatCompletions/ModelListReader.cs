using System.Globalization;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.ChatCompletions;

/// <summary>
/// Reads one entry of a model list. Only <c>id</c> is standard; gateways add a name, prices for one token and
/// abilities. What is missing or not understood stays unknown.
/// </summary>
internal static class ModelListReader
{
    private const decimal TokensPerMillion = 1_000_000m;

    /// <summary>A higher price for one token is not a price for one token but another unit.</summary>
    private const decimal HighestTokenPrice = 0.01m;

    /// <summary>Charges that every use of the model causes, besides text tokens.</summary>
    private static readonly string[] OwnUnits = ["request", "image_output", "image_token", "audio_output"];

    public static AiModelDescriptor? Read(JsonElement item, bool ownServer)
    {
        string? id = Text(item, "id");
        if (string.IsNullOrWhiteSpace(id))
            return null;

        string[] tags = Tags(item);
        // A local server can pass a request on to a hosted model, which it marks in the id.
        bool hosted = !ownServer || id.EndsWith("cloud", StringComparison.OrdinalIgnoreCase);
        (AiModelBilling billing, AiModelPrice? price) = Billing(item, id, tags);
        return new AiModelDescriptor(id, Text(item, "name") is { Length: > 0 } name ? name : id, tags)
        {
            Billing = billing == AiModelBilling.Unknown && !hosted && !item.TryGetProperty("pricing", out _) ? AiModelBilling.OwnServer : billing,
            Price = price,
        };
    }

    private static (AiModelBilling Billing, AiModelPrice? Price) Billing(JsonElement item, string id, string[] tags)
    {
        if (!item.TryGetProperty("pricing", out JsonElement pricing) || pricing.ValueKind != JsonValueKind.Object
            || Amount(pricing, "prompt") is not { } input || Amount(pricing, "completion") is not { } output
            || input > HighestTokenPrice || output > HighestTokenPrice)
        {
            return (AiModelBilling.Unknown, null);
        }

        // Pictures and requests often have their own price next to a token price of zero. Such a model is not free,
        // and the token price alone would mislead.
        if (OwnUnits.Any(unit => Amount(pricing, unit) > 0))
            return (AiModelBilling.Paid, null);
        if (input > 0 || output > 0)
            return (AiModelBilling.Paid, new AiModelPrice(input * TokensPerMillion, output * TokensPerMillion, "USD"));

        // For a model without text answers, zero can also mean that it is not charged by token.
        return tags.Length == 0 || tags.Contains("text") || id.EndsWith(":free", StringComparison.OrdinalIgnoreCase)
            ? (AiModelBilling.Free, null)
            : (AiModelBilling.Unknown, null);
    }

    /// <summary>Null for a missing, unreadable or negative amount. Routers use -1 for "it depends".</summary>
    private static decimal? Amount(JsonElement pricing, string name)
    {
        if (!pricing.TryGetProperty(name, out JsonElement value))
            return null;
        string? text = value.ValueKind is JsonValueKind.String ? value.GetString()
            : value.ValueKind is JsonValueKind.Number ? value.GetRawText() : null;
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal amount) && amount >= 0
            ? amount
            : null;
    }

    private static string[] Tags(JsonElement item)
    {
        string[] output = item.TryGetProperty("architecture", out JsonElement architecture)
            && architecture.ValueKind == JsonValueKind.Object
            ? Texts(architecture, "output_modalities")
            : [];
        string[] parameters = Texts(item, "supported_parameters");
        var tags = new List<string>();
        if (output.Contains("text"))
            tags.Add("text");
        if (output.Contains("image"))
            tags.Add("image");
        if (parameters.Contains("structured_outputs"))
            tags.Add("structured");
        if (tags.Count == 0 && output.Length > 0)
            tags.Add("other");
        return [.. tags];
    }

    private static string? Text(JsonElement item, string name) =>
        item.ValueKind == JsonValueKind.Object && item.TryGetProperty(name, out JsonElement value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static string[] Texts(JsonElement item, string name) =>
        item.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.Array
            ? value.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.String).Select(v => v.GetString()!).ToArray()
            : [];
}
