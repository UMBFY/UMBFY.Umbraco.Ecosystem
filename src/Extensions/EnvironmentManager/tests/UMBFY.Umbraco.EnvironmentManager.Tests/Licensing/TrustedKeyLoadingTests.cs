using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Licensing;

/// <summary>
/// Before this, Load() could only ever return the repository test key, and in Production - where
/// the test key is refused - it returned nothing at all. A paying customer could not activate any
/// licence, and nothing said why.
/// </summary>
public sealed class TrustedKeyLoadingTests
{
    private const string SamplePublicPem = """
        -----BEGIN PUBLIC KEY-----
        MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAsamplekeymaterialonly
        -----END PUBLIC KEY-----
        """;

    private static LicenseSigningKeyOptions Key(string id, string pem = SamplePublicPem) =>
        new() { KeyId = id, PublicKeyPem = pem };

    [Fact]
    public void ConfiguredKey_IsTrusted_EvenWhereTheTestKeyIsNot()
    {
        var keys = EnvironmentManagerTrustedKeys.Load(includeTestKey: false, [Key("env14-2026")]);

        Assert.Contains(keys, k => k.KeyId == "env14-2026");
        Assert.DoesNotContain(keys, k => k.KeyId == EnvironmentManagerTrustedKeys.TestKeyId);
    }

    [Fact]
    public void SeveralConfiguredKeys_AreAllTrusted_SoRotationIsPossible()
    {
        var keys = EnvironmentManagerTrustedKeys.Load(
            includeTestKey: false,
            [Key("env14-2026"), Key("env14-2027")]);

        Assert.Equal(2, keys.Count);
    }

    [Fact]
    public void ConfiguredPrivateKey_IsRefused()
    {
        var ex = Assert.Throws<InvalidOperationException>(() =>
            EnvironmentManagerTrustedKeys.Load(
                includeTestKey: false,
                [Key("oops", "-----BEGIN PRIVATE KEY-----\nnope\n-----END PRIVATE KEY-----")]));

        Assert.Contains("PRIVATE", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IncompleteConfiguredKey_IsSkipped_NotTrusted(string? pem)
    {
        var keys = EnvironmentManagerTrustedKeys.Load(
            includeTestKey: false,
            [new LicenseSigningKeyOptions { KeyId = "half", PublicKeyPem = pem! }]);

        Assert.DoesNotContain(keys, k => k.KeyId == "half");
    }

    [Fact]
    public void DuplicateKeyId_IsTrustedOnce()
    {
        var keys = EnvironmentManagerTrustedKeys.Load(
            includeTestKey: false,
            [Key("env14-2026"), Key("ENV14-2026")]);

        Assert.Single(keys);
    }

    [Fact]
    public void TestKeyIsStillAvailableWhereItIsAllowed()
    {
        var keys = EnvironmentManagerTrustedKeys.Load(includeTestKey: true);

        Assert.Contains(keys, k => k.KeyId == EnvironmentManagerTrustedKeys.TestKeyId);
    }

    [Fact]
    public void TestKeyIsNeverTrustedInProduction()
    {
        // The guard that matters: a build with no production key and no configuration trusts
        // nothing in Production rather than falling back to the repository key.
        var keys = EnvironmentManagerTrustedKeys.Load(includeTestKey: false);

        Assert.DoesNotContain(keys, k => k.KeyId == EnvironmentManagerTrustedKeys.TestKeyId);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EmptyTrustSet_IsExplained_WithTheSettingToFix(bool includeTestKey)
    {
        string message = EnvironmentManagerTrustedKeys.DescribeEmpty(includeTestKey);

        Assert.Contains("UMBFY:EnvironmentManager:LicenseSigningKeys", message, StringComparison.Ordinal);
        Assert.Contains("fail", message, StringComparison.OrdinalIgnoreCase);
    }
}
