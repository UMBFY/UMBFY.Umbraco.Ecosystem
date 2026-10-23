using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>A verified Starter Kit licence: who it is for, which plan and features, and which domains.</summary>
public sealed record UmbfyLicence(
    string LicenceId,
    string? Customer,
    string Plan,
    IReadOnlySet<string> Features,
    IReadOnlyList<string> Domains,
    IReadOnlyList<string> NonProductionHosts,
    DateTimeOffset IssuedUtc,
    DateTimeOffset ExpiresUtc,
    string KeyId)
{
    /// <summary>How a request host is covered by this licence.</summary>
    public UmbfyHostKind Covers(string? host) => UmbfyLicenceHosts.Classify(host, Domains, NonProductionHosts);
}

/// <summary>Result of reading a licence key: the licence, or why it cannot be used.</summary>
public sealed record UmbfyLicenceReadResult(UmbfyLicence? Licence, string? Error, bool InGrace)
{
    public bool IsValid => Licence is not null;

    public static UmbfyLicenceReadResult Fail(string error) => new(null, error, false);
}

/// <summary>
/// 0.99: reads and verifies Starter Kit licence keys. A key is the shared UMBFY signed envelope (RS256, the same format
/// Environment Manager uses) for product <see cref="StarterKitConstants.PackageId"/>, written either as the envelope
/// JSON or as <c>UMBFY1.</c> + base64url(envelope) so it can be pasted on one line. The payload adds the licensed
/// <c>domains</c>, optional <c>nonProductionHosts</c> and <c>customerName</c>. Only keys signed by a trusted UMBFY
/// key are accepted; an expired licence keeps working for <see cref="GraceDays"/> days.
/// </summary>
public sealed class UmbfyLicenceReader
{
    public const string CompactPrefix = "UMBFY1.";
    public const int GraceDays = 14;
    private const string KeyResourcePrefix = "UMBFY.Umbraco.StarterKit.Licensing.Keys.";
    private const string KeyResourceSuffix = ".public.pem";

    private readonly RsaSignedLicenseValidator _validator;

    public UmbfyLicenceReader(IEnumerable<TrustedPublicKey> trustedKeys) => _validator = new RsaSignedLicenseValidator(trustedKeys);

    /// <summary>The UMBFY keys shipped in the package (<c>Licensing/Keys/{keyId}.public.pem</c>).</summary>
    public static IReadOnlyList<TrustedPublicKey> EmbeddedKeys()
    {
        Assembly assembly = typeof(UmbfyLicenceReader).Assembly;
        List<TrustedPublicKey> keys = [];
        foreach (string name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(KeyResourcePrefix, StringComparison.Ordinal) && n.EndsWith(KeyResourceSuffix, StringComparison.Ordinal)))
        {
            using Stream stream = assembly.GetManifestResourceStream(name)!;
            using StreamReader reader = new(stream);
            keys.Add(new TrustedPublicKey(name[KeyResourcePrefix.Length..^KeyResourceSuffix.Length], reader.ReadToEnd()));
        }

        return keys;
    }

    public UmbfyLicenceReadResult Read(string? key, DateTimeOffset utcNow)
    {
        string? envelope = Envelope(key);
        if (envelope is null)
        {
            return UmbfyLicenceReadResult.Fail("This is not a licence key. Paste the whole key you received (it starts with UMBFY1.).");
        }

        bool inGrace = false;
        SignedLicenseValidationResult result = _validator.Validate(envelope, StarterKitConstants.PackageId, utcNow);
        if (!result.IsValid && result.Error == "License has expired.")
        {
            // Grace period: within GraceDays of its end date the licence is checked (signature included) as of just
            // before it ended.
            DateTimeOffset? expires = Payload(envelope)?["expiresUtc"] is JsonValue end && end.TryGetValue(out DateTimeOffset e) ? e : null;
            if (expires is null || utcNow - expires.Value > TimeSpan.FromDays(GraceDays))
            {
                return UmbfyLicenceReadResult.Fail("This licence has expired. Renew it to keep the features of its plan.");
            }

            result = _validator.Validate(envelope, StarterKitConstants.PackageId, expires.Value.AddSeconds(-1));
            inGrace = result.IsValid;
        }

        if (!result.IsValid || result.Payload is not { } payload)
        {
            return UmbfyLicenceReadResult.Fail(Friendly(result.Error));
        }

        JsonObject? extras = Payload(envelope);
        string[] domains = Strings(extras?["domains"]).Select(UmbfyLicenceHosts.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToArray();
        if (domains.Length == 0)
        {
            return UmbfyLicenceReadResult.Fail("This licence is not bound to a domain.");
        }

        return new UmbfyLicenceReadResult(
            new UmbfyLicence(
                payload.LicenseId,
                (string?)extras?["customerName"],
                payload.Edition,
                payload.Capabilities.ToHashSet(StringComparer.OrdinalIgnoreCase),
                domains,
                Strings(extras?["nonProductionHosts"]).Select(UmbfyLicenceHosts.Normalize).Where(h => h.Length > 0).Distinct().ToArray(),
                payload.IssuedUtc,
                payload.ExpiresUtc,
                payload.KeyId),
            null,
            inGrace);
    }

    /// <summary>The envelope JSON of a key in either form, or null.</summary>
    internal static string? Envelope(string? key)
    {
        string text = (key ?? string.Empty).Trim();
        if (text.StartsWith(CompactPrefix, StringComparison.Ordinal))
        {
            try
            {
                text = Encoding.UTF8.GetString(UmbfyLicenceSigner.Base64UrlDecode(text[CompactPrefix.Length..].Trim()));
            }
            catch (FormatException)
            {
                return null;
            }
        }

        return text.StartsWith('{') ? text : null;
    }

    private static JsonObject? Payload(string envelope)
    {
        try
        {
            string? payload = (string?)JsonNode.Parse(envelope)?["payload"];
            return payload is null ? null : JsonNode.Parse(UmbfyLicenceSigner.Base64UrlDecode(payload)) as JsonObject;
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static IEnumerable<string> Strings(JsonNode? node) =>
        node is JsonArray array ? array.Select(n => n is JsonValue v && v.TryGetValue(out string? s) ? s : null).OfType<string>() : [];

    private static string Friendly(string? error) => error switch
    {
        "License signature is invalid." or "Unknown license signing key id." => "This licence key was not issued by UMBFY, or it has been changed.",
        "License product id does not match this package." => "This licence is for another UMBFY package.",
        "License has been revoked." => "This licence has been revoked.",
        null => "This licence key cannot be read.",
        _ => "This licence key cannot be used: " + error,
    };
}

/// <summary>What to put in a new licence.</summary>
public sealed record UmbfyLicenceRequest(
    string? Customer,
    string Plan,
    IEnumerable<string> Features,
    IEnumerable<string> Domains,
    IEnumerable<string>? NonProductionHosts,
    DateTimeOffset ExpiresUtc,
    string? LicenceId = null);

/// <summary>
/// 0.99: signs Starter Kit licences (the issuer side, used only where the UMBFY private key is configured). The key
/// it writes is <c>UMBFY1.</c> + base64url(envelope JSON); the payload is the shared <see cref="SignedLicensePayload"/>
/// plus <c>domains</c>, <c>nonProductionHosts</c> and <c>customerName</c>.
/// </summary>
public sealed class UmbfyLicenceSigner
{
    /// <summary>Always in a licence's capabilities (the shared validator needs at least one).</summary>
    public const string CoreCapability = "umbfy.core";

    private readonly RSA _privateKey;
    private readonly string _keyId;

    public UmbfyLicenceSigner(RSA privateKey, string keyId)
    {
        _privateKey = privateKey;
        _keyId = keyId;
    }

    public string KeyId => _keyId;

    public string Issue(UmbfyLicenceRequest request, DateTimeOffset utcNow)
    {
        string[] domains = request.Domains.Select(UmbfyLicenceHosts.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToArray();
        if (domains.Length == 0)
        {
            throw new ArgumentException("A licence needs at least one production domain.", nameof(request));
        }

        JsonArray capabilities = [CoreCapability];
        foreach (string feature in UmbfyFeatureCatalog.Normalize(request.Features).Where(k => !UmbfyFeatureCatalog.CoreKeys.Contains(k)))
        {
            capabilities.Add(feature);
        }

        JsonObject payload = new()
        {
            ["schemaVersion"] = 1,
            ["licenseId"] = string.IsNullOrWhiteSpace(request.LicenceId) ? "sk-" + Guid.NewGuid().ToString("N")[..16] : request.LicenceId.Trim(),
            ["productId"] = StarterKitConstants.PackageId,
            ["edition"] = string.IsNullOrWhiteSpace(request.Plan) ? "Custom" : request.Plan.Trim(),
            ["capabilities"] = capabilities,
            ["issuedUtc"] = utcNow.ToUniversalTime(),
            ["expiresUtc"] = request.ExpiresUtc.ToUniversalTime(),
            ["alg"] = "RS256",
            ["kid"] = _keyId,
            ["customerName"] = string.IsNullOrWhiteSpace(request.Customer) ? null : request.Customer.Trim(),
            ["domains"] = new JsonArray(domains.Select(d => (JsonNode)d).ToArray()),
            ["nonProductionHosts"] = new JsonArray((request.NonProductionHosts ?? [])
                .Select(UmbfyLicenceHosts.Normalize).Where(h => h.Length > 0).Distinct().Select(h => (JsonNode)h).ToArray()),
        };

        byte[] bytes = Encoding.UTF8.GetBytes(payload.ToJsonString());
        byte[] signature = _privateKey.SignData(bytes, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        string envelope = new JsonObject
        {
            ["payload"] = Base64UrlEncode(bytes),
            ["signature"] = Base64UrlEncode(signature),
            ["kid"] = _keyId,
            ["alg"] = "RS256",
        }.ToJsonString();
        return UmbfyLicenceReader.CompactPrefix + Base64UrlEncode(Encoding.UTF8.GetBytes(envelope));
    }

    internal static string Base64UrlEncode(byte[] data) =>
        Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    internal static byte[] Base64UrlDecode(string input)
    {
        string s = input.Replace('-', '+').Replace('_', '/');
        s += (s.Length % 4) switch { 2 => "==", 3 => "=", 1 => throw new FormatException("Invalid base64url length."), _ => string.Empty };
        return Convert.FromBase64String(s);
    }
}
