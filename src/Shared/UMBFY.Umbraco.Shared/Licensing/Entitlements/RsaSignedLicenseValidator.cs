using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>
/// Validates RS256 signed license envelopes using trusted public keys.
/// Uses .NET cryptographic APIs only — no custom primitives.
/// </summary>
public sealed class RsaSignedLicenseValidator : ISignedLicenseValidator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    private readonly IReadOnlyDictionary<string, RSA> _keysByKid;

    public RsaSignedLicenseValidator(IEnumerable<TrustedPublicKey> trustedKeys)
    {
        var map = new Dictionary<string, RSA>(StringComparer.Ordinal);
        foreach (TrustedPublicKey key in trustedKeys)
        {
            RSA rsa = RSA.Create();
            rsa.ImportFromPem(key.PublicKeyPem);
            map[key.KeyId] = rsa;
        }

        _keysByKid = map;
    }

    public SignedLicenseValidationResult Validate(
        string envelopeJsonOrCompact,
        string expectedProductId,
        DateTimeOffset utcNow)
    {
        if (string.IsNullOrWhiteSpace(envelopeJsonOrCompact))
        {
            return SignedLicenseValidationResult.Fail("License envelope is required.");
        }

        if (string.IsNullOrWhiteSpace(expectedProductId))
        {
            return SignedLicenseValidationResult.Fail("Expected product id is required.");
        }

        SignedLicenseEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize<SignedLicenseEnvelope>(
                envelopeJsonOrCompact.Trim(),
                JsonOptions);
        }
        catch (JsonException)
        {
            return SignedLicenseValidationResult.Fail("License envelope is not valid JSON.");
        }

        if (envelope is null
            || string.IsNullOrWhiteSpace(envelope.PayloadBase64Url)
            || string.IsNullOrWhiteSpace(envelope.SignatureBase64Url)
            || string.IsNullOrWhiteSpace(envelope.KeyId))
        {
            return SignedLicenseValidationResult.Fail("License envelope is incomplete.");
        }

        if (!string.Equals(envelope.Algorithm, "RS256", StringComparison.OrdinalIgnoreCase))
        {
            return SignedLicenseValidationResult.Fail("Unsupported signature algorithm.");
        }

        if (!_keysByKid.TryGetValue(envelope.KeyId.Trim(), out RSA? rsa))
        {
            return SignedLicenseValidationResult.Fail("Unknown license signing key id.");
        }

        byte[] payloadBytes;
        byte[] signatureBytes;
        try
        {
            payloadBytes = Base64UrlDecode(envelope.PayloadBase64Url);
            signatureBytes = Base64UrlDecode(envelope.SignatureBase64Url);
        }
        catch (FormatException)
        {
            return SignedLicenseValidationResult.Fail("License envelope encoding is invalid.");
        }

        bool ok = rsa.VerifyData(
            payloadBytes,
            signatureBytes,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        if (!ok)
        {
            return SignedLicenseValidationResult.Fail("License signature is invalid.");
        }

        SignedLicensePayload? payload;
        try
        {
            payload = JsonSerializer.Deserialize<SignedLicensePayload>(
                Encoding.UTF8.GetString(payloadBytes),
                JsonOptions);
        }
        catch (JsonException)
        {
            return SignedLicenseValidationResult.Fail("Signed payload is not valid JSON.");
        }

        if (payload is null)
        {
            return SignedLicenseValidationResult.Fail("Signed payload is empty.");
        }

        if (payload.SchemaVersion != 1)
        {
            return SignedLicenseValidationResult.Fail("Unsupported license schema version.");
        }

        if (!string.Equals(payload.ProductId, expectedProductId, StringComparison.OrdinalIgnoreCase))
        {
            return SignedLicenseValidationResult.Fail("License product id does not match this package.");
        }

        if (!string.Equals(payload.KeyId, envelope.KeyId, StringComparison.Ordinal))
        {
            return SignedLicenseValidationResult.Fail("Payload key id does not match envelope.");
        }

        if (payload.ExpiresUtc <= utcNow)
        {
            return SignedLicenseValidationResult.Fail("License has expired.");
        }

        if (payload.IssuedUtc > utcNow.AddMinutes(5))
        {
            return SignedLicenseValidationResult.Fail("License issued-at is in the future.");
        }

        if (payload.Capabilities is null || payload.Capabilities.Count == 0)
        {
            return SignedLicenseValidationResult.Fail("License contains no capabilities.");
        }

        if (payload.Capabilities.Any(c =>
                string.Equals(c, "License.Revoked", StringComparison.OrdinalIgnoreCase)))
        {
            return SignedLicenseValidationResult.Fail("License has been revoked.");
        }

        return SignedLicenseValidationResult.Ok(payload);
    }

    public static string CreateEnvelopeJson(SignedLicensePayload payload, RSA privateKey, string keyId)
    {
        byte[] payloadBytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, JsonOptions));
        byte[] signature = privateKey.SignData(
            payloadBytes,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1);
        var envelope = new SignedLicenseEnvelope
        {
            PayloadBase64Url = Base64UrlEncode(payloadBytes),
            SignatureBase64Url = Base64UrlEncode(signature),
            KeyId = keyId,
            Algorithm = "RS256",
        };
        return JsonSerializer.Serialize(envelope, JsonOptions);
    }

    private static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        string s = input.Replace('-', '+').Replace('_', '/');
        switch (s.Length % 4)
        {
            case 2: s += "=="; break;
            case 3: s += "="; break;
        }

        return Convert.FromBase64String(s);
    }
}

public sealed record TrustedPublicKey(string KeyId, string PublicKeyPem);
