using System.Security.Cryptography;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>Freezes non-secret outbound configuration, not rotating credentials.</summary>
internal static class PagePlanConnectionFence
{
    internal static string Capture(AiConnectionDto connection)
    {
        // Stored connection settings are the same string dictionary resolved for outbound use.
        IReadOnlyDictionary<string, string> settings;
        try
        {
            settings = JsonSerializer.Deserialize<Dictionary<string, string>>(connection.SettingsJson)
                ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            throw new PagePlanningValidationException("AI connection settings are invalid. Repair the connection before requesting a plan.");
        }
        if (!Enum.TryParse(connection.AuthenticationMode, true, out AiAuthenticationMode mode))
            mode = AiAuthenticationMode.None;
        return Fingerprint(connection.Id.ToString("D"), connection.ProviderId, connection.EndpointBaseUrl,
            connection.ModelId, mode, settings);
    }

    internal static bool Matches(string? frozen, AiResolvedConnection resolved)
    {
        if (string.IsNullOrWhiteSpace(frozen))
            return false;
        // ResolveForOutboundAsync has already enforced current credential and consent policy.
        AiAuthenticationMode mode = resolved.CredentialMaterial?.Mode ?? AiAuthenticationMode.None;
        return string.Equals(frozen, Fingerprint(resolved.ConnectionId, resolved.ProviderId,
            resolved.Endpoint, resolved.ModelId, mode, resolved.Settings), StringComparison.Ordinal);
    }

    private static string Fingerprint(string id, string provider, string? endpoint, string? model,
        AiAuthenticationMode mode, IReadOnlyDictionary<string, string> settings) =>
        Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            id,
            provider,
            endpoint = endpoint ?? string.Empty,
            model = model ?? string.Empty,
            mode = mode.ToString(),
            settings = settings.OrderBy(p => p.Key, StringComparer.Ordinal).ToArray(),
        })));
}
