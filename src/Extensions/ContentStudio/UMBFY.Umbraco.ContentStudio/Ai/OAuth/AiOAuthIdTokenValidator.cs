using System.Text.Json;

namespace UMBFY.Umbraco.ContentStudio.Ai.OAuth;

internal static class AiOAuthIdTokenValidator
{
    public static void Validate(string idToken, string expectedNonce, string expectedIss, string expectedAud)
    {
        if (string.IsNullOrWhiteSpace(idToken))
            throw new AiOAuthAuthorizationException("The identity token is missing.");

        string[] parts = idToken.Split('.');
        if (parts.Length < 2)
            throw new AiOAuthAuthorizationException("The identity token is malformed.");

        JsonElement payload;
        try
        {
            byte[] json = Base64UrlDecode(parts[1]);
            payload = JsonSerializer.Deserialize<JsonElement>(json);
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            throw new AiOAuthAuthorizationException("The identity token cannot be read.");
        }

        string iss = payload.TryGetProperty("iss", out JsonElement issEl) ? issEl.GetString() ?? string.Empty : string.Empty;
        if (!string.Equals(iss, expectedIss, StringComparison.Ordinal))
            throw new AiOAuthAuthorizationException("The identity token issuer is not trusted.");

        if (payload.TryGetProperty("aud", out JsonElement audEl))
        {
            if (audEl.ValueKind == JsonValueKind.Array)
            {
                bool match = audEl.EnumerateArray().Any(a => string.Equals(a.GetString(), expectedAud, StringComparison.Ordinal));
                if (!match)
                    throw new AiOAuthAuthorizationException("The identity token audience is not trusted.");
            }
            else if (!string.Equals(audEl.GetString(), expectedAud, StringComparison.Ordinal))
            {
                throw new AiOAuthAuthorizationException("The identity token audience is not trusted.");
            }
        }
        else
        {
            throw new AiOAuthAuthorizationException("The identity token audience is missing.");
        }

        string nonce = payload.TryGetProperty("nonce", out JsonElement nonceEl) ? nonceEl.GetString() ?? string.Empty : string.Empty;
        if (!string.Equals(nonce, expectedNonce, StringComparison.Ordinal))
            throw new AiOAuthAuthorizationException("The identity token nonce does not match.");
    }

    private static byte[] Base64UrlDecode(string input)
    {
        string padded = input.PadRight(input.Length + (4 - input.Length % 4) % 4, '=');
        string base64 = padded.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(base64);
    }
}