using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

/// <summary>Shared JSON options for <see cref="BusinessDiscoveryJobContext"/> on generation jobs.</summary>
public static class BusinessDiscoveryJobContextJson
{
    public static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string Serialize(BusinessDiscoveryJobContext context) =>
        JsonSerializer.Serialize(context, Options);

    public static BusinessDiscoveryJobContext? Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return null;
        try
        {
            return JsonSerializer.Deserialize<BusinessDiscoveryJobContext>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}