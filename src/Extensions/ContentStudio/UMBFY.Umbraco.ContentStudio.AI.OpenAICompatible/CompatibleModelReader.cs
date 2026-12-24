using System.Globalization;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.AI.OpenAICompatible;

/// <summary>
/// Reads one entry of a model list. Only <c>id</c> is standard; gateways add a name, prices for one token and
/// abilities. What is missing or not understood stays unknown.
/// </summary>
internal static class CompatibleModelReader
{
    private const decimal TokensPerMillion = 1_000_000m;

    /// <summary>A higher price for one token is not a price for one token but another unit.</summary>
    private const decimal HighestTokenPrice = 0.01m;

    public static AiModelDescriptor? Read(JsonElement item, bool ownServer)
    {
        string? id = Text(item, "id");
        if (string.IsNullOrWhiteSpace(id))
            return null;

        AiModelPrice? price = Price(item);
        // A local server can pass a request on to a hosted model, which it marks in the id.
        bool hosted = !ownServer || id.EndsWith("cloud", StringComparison.OrdinalIgnoreCase);
        AiModelBilling billing = price is not null
            ? price is { InputPerMillion: 0, OutputPerMillion: 0 } ? AiModelBilling.Free : AiModelBilling.Paid
            : hosted ? AiModelBilling.Unknown : AiModelBilling.OwnServer;
        return new AiModelDescriptor(id, Text(item, "name") is { Length: > 0 } name ? name : id, Tags(item))
        {
            Billing = billing,
            Price = billing == AiModelBilling.Paid ? price : null,
        };
    }

    private static AiModelPrice? Price(JsonElement item)
    {
        if (!item.TryGetProperty("pricing", out JsonElement pricing) || pricing.ValueKind != JsonValueKind.Object
            || Amount(pricing, "prompt") is not { } input || Amount(pricing, "completion") is not { } output)
        {
            return null;
        }

        // A charge for each request also counts: such a model is not free, and the token price alone would mislead.
        return Amount(pricing, "request", whenMissing: 0) is 0 && input <= HighestTokenPrice && output <= HighestTokenPrice
            ? new AiModelPrice(input * TokensPerMillion, output * TokensPerMillion, "USD")
            : null;
    }

    /// <summary>Null for a missing, unreadable or negative amount. Routers use -1 for "it depends".</summary>
    private static decimal? Amount(JsonElement pricing, string name, decimal? whenMissing = null)
    {
        if (!pricing.TryGetProperty(name, out JsonElement value))
            return whenMissing;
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
