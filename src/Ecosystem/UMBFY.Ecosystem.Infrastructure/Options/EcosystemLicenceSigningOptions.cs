namespace UMBFY.Ecosystem.Infrastructure.Options;

/// <summary>
/// The key that signs offline licence keys. Production: an RSA key in Azure Key Vault (HSM-backed, non-exportable),
/// used through the app's managed identity, so the private key never leaves the vault. Development: a PEM key.
/// </summary>
public sealed class EcosystemLicenceSigningOptions
{
    public const string SectionName = "Ecosystem:LicenceSigning";

    /// <summary>Key Vault key identifier, e.g. <c>https://umbfy-licensing.vault.azure.net/keys/umbfy-starterkit-2027-1</c> (optionally with a version).</summary>
    public string? KeyVaultKeyId { get; set; }

    /// <summary>Client id of a user-assigned managed identity; empty uses the default Azure credential chain.</summary>
    public string? ManagedIdentityClientId { get; set; }

    /// <summary>The key id written into licences. Packages accept a licence only when they ship this id's public key.</summary>
    public string? KeyId { get; set; }

    /// <summary>Development only: the private key as PEM text. Refused in Production.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>Development only: path to a PEM private key file. Refused in Production.</summary>
    public string? PrivateKeyFile { get; set; }
}
