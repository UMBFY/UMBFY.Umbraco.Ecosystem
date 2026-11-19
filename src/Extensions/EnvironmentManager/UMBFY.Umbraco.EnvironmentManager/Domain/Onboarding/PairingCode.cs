using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

/// <summary>
/// Portable connection handshake payload. Generated on the environment that will be
/// <em>read</em> (and later promoted to), then pasted once into the managing environment.
/// Replaces manual transcription of base URL + identity + API key.
/// </summary>
public sealed record PairingPayload
{
    /// <summary>Payload schema version.</summary>
    [JsonPropertyName("v")]
    public int Version { get; init; } = PairingCode.CurrentVersion;

    /// <summary>Absolute base URL of the environment issuing the code (no trailing slash).</summary>
    [JsonPropertyName("url")]
    public string BaseUrl { get; init; } = string.Empty;

    /// <summary>Logical identity (<c>LocalIdentity</c>) of the issuing environment.</summary>
    [JsonPropertyName("id")]
    public string Identity { get; init; } = string.Empty;

    /// <summary>Friendly display name suggested for the registry row.</summary>
    [JsonPropertyName("name")]
    public string Name { get; init; } = string.Empty;

    /// <summary>Environment type of the issuing environment.</summary>
    [JsonPropertyName("type")]
    public string EnvironmentType { get; init; } = string.Empty;

    /// <summary>Inbound API key minted for this pairing. Single secret, shown once.</summary>
    [JsonPropertyName("key")]
    public string ApiKey { get; init; } = string.Empty;

    /// <summary>Remote protocol version advertised by the issuer.</summary>
    [JsonPropertyName("pv")]
    public int ProtocolVersion { get; init; }

    /// <summary>Package version of the issuer, for an early mismatch warning.</summary>
    [JsonPropertyName("pkg")]
    public string PackageVersion { get; init; } = string.Empty;

    /// <summary>Expiry as Unix seconds. Expired codes are rejected on redeem.</summary>
    [JsonPropertyName("exp")]
    public long ExpiresUnixSeconds { get; init; }

    [JsonIgnore]
    public DateTimeOffset ExpiresUtc => DateTimeOffset.FromUnixTimeSeconds(ExpiresUnixSeconds);
}

/// <summary>Encodes and decodes <see cref="PairingPayload" /> as a single copy/paste token.</summary>
public static class PairingCode
{
    public const int CurrentVersion = 1;

    /// <summary>Human-recognisable prefix so a mistyped paste fails fast with a clear message.</summary>
    public const string Prefix = "UMBFY-EM1.";

    /// <summary>Default validity window for an issued code.</summary>
    public static readonly TimeSpan DefaultLifetime = TimeSpan.FromMinutes(60);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Encode(PairingPayload payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        byte[] json = JsonSerializer.SerializeToUtf8Bytes(payload, JsonOptions);
        return Prefix + Base64Url.EncodeToString(json);
    }

    /// <summary>
    /// Decodes a pasted code. Returns a failure reason instead of throwing so the UI can
    /// render actionable guidance (bad paste vs expired vs wrong version).
    /// </summary>
    public static PairingCodeDecodeResult TryDecode(string? code, DateTimeOffset nowUtc)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return PairingCodeDecodeResult.Fail("PairingCodeMissing", "Paste the pairing code generated on the other environment.");
        }

        string trimmed = StripWhitespace(code);
        if (!trimmed.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase))
        {
            return PairingCodeDecodeResult.Fail(
                "PairingCodeMalformed",
                $"That does not look like a pairing code. Codes start with '{Prefix}'.");
        }

        PairingPayload? payload;
        try
        {
            byte[] json = Base64Url.DecodeFromChars(trimmed.AsSpan(Prefix.Length));
            payload = JsonSerializer.Deserialize<PairingPayload>(json, JsonOptions);
        }
        catch (Exception ex) when (ex is FormatException or JsonException or ArgumentException)
        {
            return PairingCodeDecodeResult.Fail(
                "PairingCodeMalformed",
                "The pairing code is incomplete or corrupted. Copy it again in full.");
        }

        if (payload is null)
        {
            return PairingCodeDecodeResult.Fail("PairingCodeMalformed", "The pairing code could not be read.");
        }

        if (payload.Version != CurrentVersion)
        {
            return PairingCodeDecodeResult.Fail(
                "PairingCodeVersionMismatch",
                $"This pairing code was created by an incompatible package version (payload v{payload.Version}). Upgrade both environments and generate a new code.");
        }

        if (string.IsNullOrWhiteSpace(payload.BaseUrl)
            || string.IsNullOrWhiteSpace(payload.Identity)
            || string.IsNullOrWhiteSpace(payload.ApiKey))
        {
            return PairingCodeDecodeResult.Fail(
                "PairingCodeIncomplete",
                "The pairing code is missing its endpoint, identity, or key. Generate a new code.");
        }

        if (payload.ExpiresUnixSeconds > 0 && payload.ExpiresUtc <= nowUtc)
        {
            return PairingCodeDecodeResult.Fail(
                "PairingCodeExpired",
                $"This pairing code expired {payload.ExpiresUtc:u}. Generate a new one on the other environment.");
        }

        return PairingCodeDecodeResult.Ok(payload);
    }

    /// <summary>Generates a high-entropy inbound API key suitable for the remote protocol header.</summary>
    public static string GenerateApiKey() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Masks a code for logs and audit detail — never log the full token.</summary>
    public static string Fingerprint(string code)
    {
        string normalised = StripWhitespace(code ?? string.Empty);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalised));
        return Convert.ToHexString(hash, 0, 4).ToLowerInvariant();
    }

    private static string StripWhitespace(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (char c in value)
        {
            if (!char.IsWhiteSpace(c))
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }
}

public sealed record PairingCodeDecodeResult(bool IsValid, PairingPayload? Payload, string? ErrorCode, string? Error)
{
    public static PairingCodeDecodeResult Ok(PairingPayload payload) => new(true, payload, null, null);

    public static PairingCodeDecodeResult Fail(string errorCode, string error) => new(false, null, errorCode, error);
}
