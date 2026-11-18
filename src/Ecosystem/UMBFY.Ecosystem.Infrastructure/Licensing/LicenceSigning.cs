using System.Security.Cryptography;
using Azure;
using Azure.Core;
using Azure.Identity;
using Azure.Security.KeyVault.Keys.Cryptography;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Ecosystem.Infrastructure.Licensing;

/// <summary>Signs RS256 licence data with a key in Azure Key Vault; the private key never leaves the vault.</summary>
public sealed class KeyVaultUmbfyLicenseSigner : IUmbfyLicenseSigner
{
    private readonly CryptographyClient _client;

    public KeyVaultUmbfyLicenseSigner(CryptographyClient client, string keyId)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        ArgumentException.ThrowIfNullOrWhiteSpace(keyId);
        KeyId = keyId;
    }

    public string KeyId { get; }

    public async Task<byte[]> SignAsync(byte[] data, CancellationToken cancellationToken = default)
    {
        // RS256 = RSASSA-PKCS1-v1_5 with SHA-256, as the packages verify; Key Vault hashes the data itself.
        try
        {
            SignResult result = await _client.SignDataAsync(SignatureAlgorithm.RS256, data, cancellationToken).ConfigureAwait(false);
            return result.Signature;
        }
        catch (RequestFailedException ex)
        {
            throw new InvalidOperationException(
                $"Azure Key Vault did not sign the licence key (HTTP {ex.Status}). Check that the API's identity has Key Vault Crypto User on the key.",
                ex);
        }
        catch (AuthenticationFailedException ex)
        {
            throw new InvalidOperationException("The API could not authenticate to Azure Key Vault to sign the licence key.", ex);
        }
    }
}

/// <summary>The configured licence signer (or why there is none), created once.</summary>
public sealed class LicenceSignerProvider
{
    private readonly Lazy<(IUmbfyLicenseSigner? Signer, string? Problem, string? Description)> _state;

    public LicenceSignerProvider(IOptions<EcosystemLicenceSigningOptions> options, IHostEnvironment environment)
    {
        EcosystemLicenceSigningOptions o = options?.Value ?? throw new ArgumentNullException(nameof(options));
        ArgumentNullException.ThrowIfNull(environment);
        _state = new Lazy<(IUmbfyLicenseSigner?, string?, string?)>(() => Create(o, environment.IsProduction()));
    }

    public IUmbfyLicenseSigner? Signer => _state.Value.Signer;

    public string? Problem => _state.Value.Problem;

    public string? Description => _state.Value.Description;

    public static (IUmbfyLicenseSigner? Signer, string? Problem, string? Description) Create(EcosystemLicenceSigningOptions options, bool isProduction)
    {
        if (string.IsNullOrWhiteSpace(options.KeyId))
        {
            return (null, "Licence signing is not configured (Ecosystem:LicenceSigning:KeyId).", null);
        }

        string keyId = options.KeyId.Trim();
        if (!string.IsNullOrWhiteSpace(options.KeyVaultKeyId))
        {
            if (!Uri.TryCreate(options.KeyVaultKeyId.Trim(), UriKind.Absolute, out Uri? keyUri) || keyUri.Scheme != Uri.UriSchemeHttps)
            {
                return (null, "Ecosystem:LicenceSigning:KeyVaultKeyId must be the https identifier of a Key Vault key.", null);
            }

            TokenCredential credential = new DefaultAzureCredential(new DefaultAzureCredentialOptions
            {
                ManagedIdentityClientId = string.IsNullOrWhiteSpace(options.ManagedIdentityClientId) ? null : options.ManagedIdentityClientId.Trim(),
            });
            return (new KeyVaultUmbfyLicenseSigner(new CryptographyClient(keyUri, credential), keyId), null, "Azure Key Vault");
        }

        bool hasPem = !string.IsNullOrWhiteSpace(options.PrivateKeyPem) || !string.IsNullOrWhiteSpace(options.PrivateKeyFile);
        if (!hasPem)
        {
            return (null, "Licence signing needs Ecosystem:LicenceSigning:KeyVaultKeyId.", null);
        }

        if (isProduction)
        {
            return (null, "A private key in configuration is refused in Production; use Ecosystem:LicenceSigning:KeyVaultKeyId.", null);
        }

        string? pem = options.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(pem))
        {
            if (!File.Exists(options.PrivateKeyFile))
            {
                return (null, "The development private key file does not exist.", null);
            }

            pem = File.ReadAllText(options.PrivateKeyFile!);
        }

        RSA rsa = RSA.Create();
        try
        {
            rsa.ImportFromPem(pem);
            return (new RsaUmbfyLicenseSigner(rsa, keyId), null, "Development key (not for production)");
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            rsa.Dispose();
            return (null, "The development private key cannot be read.", null);
        }
    }
}
