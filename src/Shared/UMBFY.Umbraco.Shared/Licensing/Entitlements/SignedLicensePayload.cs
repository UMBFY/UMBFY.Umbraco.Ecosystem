using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.Shared.Licensing.Entitlements;

/// <summary>
/// Signed commercial license payload (JSON). Validated with trusted public keys.
/// Never embed private signing keys in NuGet packages.
/// </summary>
public sealed class SignedLicensePayload
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; init; } = 1;

    [JsonPropertyName("licenseId")]
    public required string LicenseId { get; init; }

    [JsonPropertyName("productId")]
    public required string ProductId { get; init; }

    [JsonPropertyName("organizationId")]
    public string? OrganizationId { get; init; }

    [JsonPropertyName("customerId")]
    public string? CustomerId { get; init; }

    [JsonPropertyName("edition")]
    public required string Edition { get; init; }

    [JsonPropertyName("capabilities")]
    public required IReadOnlyList<string> Capabilities { get; init; }

    [JsonPropertyName("issuedUtc")]
    public required DateTimeOffset IssuedUtc { get; init; }

    [JsonPropertyName("expiresUtc")]
    public required DateTimeOffset ExpiresUtc { get; init; }

    [JsonPropertyName("alg")]
    public string Algorithm { get; init; } = "RS256";

    [JsonPropertyName("kid")]
    public required string KeyId { get; init; }

    /// <summary>
    /// Optional licensed logical-site allowance. Null means unspecified (do not invent a limit).
    /// Counts logical environments / licensed sites — never application nodes.
    /// </summary>
    [JsonPropertyName("licensedSiteAllowance")]
    public int? LicensedSiteAllowance { get; init; }

    /// <summary>The plan's lifetime totals per website; null or a missing key means not limited.</summary>
    [JsonPropertyName("limits")]
    public IReadOnlyDictionary<string, int>? Limits { get; init; }
}

/// <summary>Envelope: base64url payload JSON + base64url signature.</summary>
public sealed class SignedLicenseEnvelope
{
    [JsonPropertyName("payload")]
    public required string PayloadBase64Url { get; init; }

    [JsonPropertyName("signature")]
    public required string SignatureBase64Url { get; init; }

    [JsonPropertyName("kid")]
    public required string KeyId { get; init; }

    [JsonPropertyName("alg")]
    public string Algorithm { get; init; } = "RS256";
}
