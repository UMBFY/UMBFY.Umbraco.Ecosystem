using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using UMBFY.Ecosystem.Infrastructure.Licensing;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Xunit;

namespace UMBFY.Ecosystem.Infrastructure.Tests;

public sealed class LicenceSigningTests
{
    private static readonly string Pem = RSA.Create(2048).ExportRSAPrivateKeyPem();

    [Fact]
    public void KeyVault_IsUsed_WhenConfigured_WithoutContactingTheVault()
    {
        var (signer, problem, description) = LicenceSignerProvider.Create(
            new EcosystemLicenceSigningOptions { KeyId = "umbfy-starterkit-2027-1", KeyVaultKeyId = "https://umbfy-licensing.vault.azure.net/keys/umbfy-starterkit-2027-1" },
            isProduction: true);

        Assert.Null(problem);
        Assert.IsType<KeyVaultUmbfyLicenseSigner>(signer);
        Assert.Equal("umbfy-starterkit-2027-1", signer!.KeyId);
        Assert.Equal("Azure Key Vault", description);
    }

    [Fact]
    public void PrivateKeyInConfiguration_IsRefusedInProduction_AndAllowedInDevelopment()
    {
        EcosystemLicenceSigningOptions options = new() { KeyId = "dev-1", PrivateKeyPem = Pem };

        var (prodSigner, prodProblem, _) = LicenceSignerProvider.Create(options, isProduction: true);
        Assert.Null(prodSigner);
        Assert.Contains("refused in Production", prodProblem, StringComparison.Ordinal);

        var (devSigner, devProblem, _) = LicenceSignerProvider.Create(options, isProduction: false);
        Assert.Null(devProblem);
        Assert.IsType<RsaUmbfyLicenseSigner>(devSigner);
    }

    [Theory]
    [InlineData(null, "https://vault/keys/k")]
    [InlineData("k1", "http://umbfy.vault.azure.net/keys/k")]
    [InlineData("k1", null)]
    public void IncompleteConfiguration_ExplainsWhatIsMissing(string? keyId, string? vaultKey)
    {
        var (signer, problem, _) = LicenceSignerProvider.Create(
            new EcosystemLicenceSigningOptions { KeyId = keyId, KeyVaultKeyId = vaultKey },
            isProduction: true);

        Assert.Null(signer);
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public void ProductionStartup_FailsWhenAPrivateKeyIsConfigured()
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [EcosystemLicenceSigningOptions.SectionName + ":KeyId"] = "k1",
                [EcosystemLicenceSigningOptions.SectionName + ":PrivateKeyFile"] = "/secure/key.pem",
            })
            .Build();

        InvalidOperationException ex = Assert.Throws<InvalidOperationException>(() => ProductionOpsTests.CreateValidatorFor(configuration, isProduction: true).Validate());
        Assert.Contains("Licence signing", ex.Message, StringComparison.Ordinal);
    }
}
