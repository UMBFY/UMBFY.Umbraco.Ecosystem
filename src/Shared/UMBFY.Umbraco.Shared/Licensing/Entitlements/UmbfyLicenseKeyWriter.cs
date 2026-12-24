using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>
/// Signs RS256 licence data (RSASSA-PKCS1-v1_5 with SHA-256). The private key can live anywhere: in memory
/// (<see cref="RsaUmbfyLicenseSigner"/>) or in a key vault / HSM that signs without ever exporting the key.
/// </summary>
public interface IUmbfyLicenseSigner
{
    /// <summary>The key id written into licences; packages trust licences by this id (their shipped public keys).</summary>
    string KeyId { get; }

    /// <summary>The RS256 signature of <paramref name="data"/>.</summary>
    Task<byte[]> SignAsync(byte[] data, CancellationToken cancellationToken = default);
}

/// <summary>Signs with an RSA private key held in memory (development, tests, offline tools).</summary>
public sealed class RsaUmbfyLicenseSigner : IUmbfyLicenseSigner
{
    private readonly RSA _privateKey;

    public RsaUmbfyLicenseSigner(RSA privateKey, string keyId)
    {
        ArgumentNullException.ThrowIfNull(privateKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        _privateKey = privateKey;
        KeyId = keyId;
    }

    public string KeyId { get; }

    public byte[] Sign(byte[] data) => _privateKey.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

    public Task<byte[]> SignAsync(byte[] data, CancellationToken cancellationToken = default) => Task.FromResult(Sign(data));
}

/// <summary>What a licence key says. Packages read the fields they know and ignore the rest.</summary>
public sealed record UmbfyLicenseKeyRequest(
    string ProductId,
    string LicenseId,
    string Edition,
    IReadOnlyList<string> Capabilities,
    DateTimeOffset IssuedUtc,
    DateTimeOffset ExpiresUtc,
    string? CustomerName = null,
    IReadOnlyList<string>? Domains = null,
    IReadOnlyList<string>? NonProductionHosts = null)
{
    /// <summary>How many sites the plan covers; null when the licence does not say.</summary>
    public int? SiteAllowance { get; init; }

    /// <summary>The plan's lifetime totals per website, for example 5 created pages.</summary>
    public IReadOnlyDictionary<string, int>? Limits { get; init; }
}

/// <summary>
/// Writes UMBFY licence keys: the signed envelope (<see cref="SignedLicenseEnvelope"/>, validated by
/// <see cref="RsaSignedLicenseValidator"/>) as one line, <c>UMBFY1.</c> + base64url(envelope JSON). Package issuers
/// and the UMBFY portal use this, so a key means the same wherever it was issued.
/// </summary>
public static class UmbfyLicenseKeyWriter
{
    public const string CompactPrefix = "UMBFY1.";

    /// <summary>Writes a key with an in-memory signer (synchronous).</summary>
    public static string Write(UmbfyLicenseKeyRequest request, RsaUmbfyLicenseSigner signer)
    {
        ArgumentNullException.ThrowIfNull(signer);
        byte[] payload = Payload(request, signer.KeyId);
        return Compact(payload, signer.Sign(payload), signer.KeyId);
    }

    /// <summary>Writes a key with any signer (for example a key vault that signs remotely).</summary>
    public static async Task<string> WriteAsync(UmbfyLicenseKeyRequest request, IUmbfyLicenseSigner signer, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(signer);
        byte[] payload = Payload(request, signer.KeyId);
        byte[] signature = await signer.SignAsync(payload, cancellationToken).ConfigureAwait(false);
        return Compact(payload, signature, signer.KeyId);
    }

    /// <summary>The envelope JSON of a compact key (for <see cref="RsaSignedLicenseValidator"/>), or the text unchanged.</summary>
    public static string ToEnvelopeJson(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        string text = key.Trim();
        return text.StartsWith(CompactPrefix, StringComparison.Ordinal)
            ? Encoding.UTF8.GetString(Base64UrlDecode(text[CompactPrefix.Length..].Trim()))
            : text;
    }

    public static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static byte[] Base64UrlDecode(string input)
    {
        string s = input.Replace('-', '+').Replace('_', '/');
        s += (s.Length % 4) switch { 2 => "==", 3 => "=", 1 => throw new FormatException("Invalid base64url length."), _ => string.Empty };
        return Convert.FromBase64String(s);
    }

    private static byte[] Payload(UmbfyLicenseKeyRequest request, string keyId)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProductId);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.LicenseId);
        if (request.Capabilities.Count == 0)
        {
            throw new ArgumentException("A licence needs at least one capability.", nameof(request));
        }

        if (request.ExpiresUtc <= request.IssuedUtc)
        {
            throw new ArgumentException("A licence must expire after it is issued.", nameof(request));
        }

        JsonObject payload = new()
        {
            ["schemaVersion"] = 1,
            ["licenseId"] = request.LicenseId.Trim(),
            ["productId"] = request.ProductId.Trim(),
            ["edition"] = string.IsNullOrWhiteSpace(request.Edition) ? "Custom" : request.Edition.Trim(),
            ["capabilities"] = new JsonArray(request.Capabilities.Select(c => (JsonNode)c).ToArray()),
            ["issuedUtc"] = request.IssuedUtc.ToUniversalTime(),
            ["expiresUtc"] = request.ExpiresUtc.ToUniversalTime(),
            ["alg"] = "RS256",
            ["kid"] = keyId,
            ["customerName"] = string.IsNullOrWhiteSpace(request.CustomerName) ? null : request.CustomerName.Trim(),
        };
        if (request.Domains is not null)
        {
            payload["domains"] = new JsonArray(request.Domains.Select(d => (JsonNode)d).ToArray());
        }

        if (request.NonProductionHosts is not null)
        {
            payload["nonProductionHosts"] = new JsonArray(request.NonProductionHosts.Select(h => (JsonNode)h).ToArray());
        }

        if (request.SiteAllowance is { } sites)
        {
            payload["licensedSiteAllowance"] = sites;
        }

        if (request.Limits is { Count: > 0 } limits)
        {
            payload["limits"] = new JsonObject(limits.Select(l => KeyValuePair.Create(l.Key, (JsonNode?)l.Value)));
        }

        return Encoding.UTF8.GetBytes(payload.ToJsonString());
    }

    private static string Compact(byte[] payload, byte[] signature, string keyId)
    {
        string envelope = new JsonObject
        {
            ["payload"] = Base64UrlEncode(payload),
            ["signature"] = Base64UrlEncode(signature),
            ["kid"] = keyId,
            ["alg"] = "RS256",
        }.ToJsonString();
        return CompactPrefix + Base64UrlEncode(Encoding.UTF8.GetBytes(envelope));
    }
}
