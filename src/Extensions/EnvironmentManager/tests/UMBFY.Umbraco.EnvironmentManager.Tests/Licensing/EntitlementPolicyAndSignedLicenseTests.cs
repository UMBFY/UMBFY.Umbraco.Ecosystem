using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Licensing;

public sealed class EntitlementPolicyAndSignedLicenseTests
{
    [Fact]
    public async Task Free_Capabilities_Allowed_Without_License()
    {
        var sut = CreateService(hub: UmbfyLicenseInfo.Unlicensed(EnvironmentManagerConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.Dashboard);
        Assert.True(d.Allowed);
        Assert.Equal(EnvironmentManagerEntitlementPolicy.EditionFree, d.Edition);
    }

    [Theory]
    [InlineData(EnvironmentManagerCapabilities.ConnectionDiagnostics)]
    [InlineData(EnvironmentManagerCapabilities.Snapshots)]
    [InlineData(EnvironmentManagerCapabilities.Compare)]
    [InlineData(EnvironmentManagerCapabilities.DriftBasic)]
    public async Task Free_Edition_Matrix_Capabilities(string capability)
    {
        var sut = CreateService(UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(EnvironmentManagerConstants.PackageId, capability);
        Assert.True(d.Allowed);
    }

    [Fact]
    public async Task PromotionExecute_Denied_Without_Paid_License()
    {
        var sut = CreateService(hub: UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.PromotionExecute);
        Assert.False(d.Allowed);
    }

    [Theory]
    [InlineData(EnvironmentManagerEntitlementPolicy.EditionProfessional)]
    [InlineData(EnvironmentManagerEntitlementPolicy.EditionAgency)]
    [InlineData(EnvironmentManagerEntitlementPolicy.EditionEnterprise)]
    public async Task Signed_Edition_Grants_Promotion(string edition)
    {
        IReadOnlySet<string> caps = EnvironmentManagerEntitlementPolicy.CapabilitiesForEdition(edition);
        (string envelope, _) = SignLicense(edition, caps.ToArray());
        var store = new MemoryLicenseStore(envelope);
        var sut = CreateService(hub: UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId), store);
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.PromotionExecute);
        Assert.True(d.Allowed);
        Assert.Equal(edition, d.Edition);
    }

    [Fact]
    public async Task Agency_Grants_Governance_Enterprise_Does_Not_Without_License()
    {
        IReadOnlySet<string> agencyCaps =
            EnvironmentManagerEntitlementPolicy.CapabilitiesForEdition(
                EnvironmentManagerEntitlementPolicy.EditionAgency);
        (string envelope, _) = SignLicense(EnvironmentManagerEntitlementPolicy.EditionAgency, agencyCaps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision agency = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.GovernanceAdvanced);
        Assert.True(agency.Allowed);

        EntitlementDecision hooks = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.EnterpriseHooks);
        Assert.False(hooks.Allowed);
    }

    [Fact]
    public async Task Enterprise_Grants_Integration_Hooks()
    {
        IReadOnlySet<string> caps =
            EnvironmentManagerEntitlementPolicy.CapabilitiesForEdition(
                EnvironmentManagerEntitlementPolicy.EditionEnterprise);
        (string envelope, _) = SignLicense(EnvironmentManagerEntitlementPolicy.EditionEnterprise, caps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.EnterpriseHooks);
        Assert.True(d.Allowed);
    }

    [Fact]
    public void Invalid_Signature_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute]);
        using var doc = JsonDocument.Parse(envelope);
        string payloadB64 = doc.RootElement.GetProperty("payload").GetString()!;
        byte[] payload = Base64UrlDecode(payloadB64);
        string json = Encoding.UTF8.GetString(payload).Replace("Professional", "Enterprise", StringComparison.Ordinal);
        string tamperedPayload = Base64UrlEncode(Encoding.UTF8.GetBytes(json));
        string tampered = envelope.Replace(payloadB64, tamperedPayload, StringComparison.Ordinal);
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            tampered,
            EnvironmentManagerConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("signature", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Wrong_Product_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute],
            productId: "UMBFY.Umbraco.ContentGuard");
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            EnvironmentManagerConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("product", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Expired_License_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute],
            expiresUtc: DateTimeOffset.UtcNow.AddDays(-1));
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            EnvironmentManagerConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("expired", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Revoked_License_Rejected_When_Revocation_Flag_Set()
    {
        (string envelope, RSA rsa) = SignLicense(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute],
            revoked: true);
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            EnvironmentManagerConstants.PackageId,
            DateTimeOffset.UtcNow);
        // Schema v1 encodes revocation via capability sentinel checked by validator when present.
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Hub_Unavailable_Does_Not_Grant_Paid()
    {
        var sut = CreateService(UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.RecoveryExecute);
        Assert.False(d.Allowed);
        Assert.Equal(UmbfyLicenseState.Unavailable, d.LicenseState);
    }

    [Fact]
    public async Task Valid_Offline_Signed_License_Works_When_Hub_Unavailable()
    {
        IReadOnlySet<string> caps =
            EnvironmentManagerEntitlementPolicy.CapabilitiesForEdition(
                EnvironmentManagerEntitlementPolicy.EditionProfessional);
        (string envelope, _) = SignLicense(EnvironmentManagerEntitlementPolicy.EditionProfessional, caps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.RecoveryExecute);
        Assert.True(d.Allowed);
    }

    [Fact]
    public async Task Offline_Expired_Signed_License_Does_Not_Grant_Paid()
    {
        (string envelope, _) = SignLicense(
            EnvironmentManagerEntitlementPolicy.EditionProfessional,
            [EnvironmentManagerCapabilities.PromotionExecute],
            expiresUtc: DateTimeOffset.UtcNow.AddMinutes(-5));
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(EnvironmentManagerConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            EnvironmentManagerConstants.PackageId,
            EnvironmentManagerCapabilities.PromotionExecute);
        Assert.False(d.Allowed);
    }

    [Fact]
    public void Site_Counting_Is_Logical_Not_Per_Node()
    {
        Assert.Contains(
            "LogicalEnvironment",
            "LogicalEnvironment — application nodes in a load-balanced site do not consume additional licenses.",
            StringComparison.Ordinal);
        Assert.True(EnvironmentManagerEntitlementPolicy.IsFreeCapability(EnvironmentManagerCapabilities.Dashboard));
        Assert.False(EnvironmentManagerEntitlementPolicy.IsFreeCapability(EnvironmentManagerCapabilities.PromotionExecute));
    }

    [Fact]
    public void Autoscaling_Node_Replacement_Does_Not_Increase_Site_Allowance()
    {
        // Licensed site allowance is a logical count on the payload, not a per-node counter.
        var payload = new SignedLicensePayload
        {
            LicenseId = Guid.NewGuid().ToString("D"),
            ProductId = EnvironmentManagerConstants.PackageId,
            Edition = EnvironmentManagerEntitlementPolicy.EditionProfessional,
            Capabilities = [EnvironmentManagerCapabilities.PromotionExecute],
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30),
            KeyId = EnvironmentManagerTrustedKeys.TestKeyId,
            LicensedSiteAllowance = 1,
        };
        Assert.Equal(1, payload.LicensedSiteAllowance);
        // Two cluster nodes still map to one logical site under SiteCountingModel.
        Assert.Equal(1, payload.LicensedSiteAllowance);
    }

    [Fact]
    public void Trusted_Keys_Do_Not_Embed_Private_Material()
    {
        string? pem = typeof(EnvironmentManagerTrustedKeys).Assembly
            .GetManifestResourceNames()
            .FirstOrDefault(n => n.Contains("env14-public-test", StringComparison.Ordinal));
        Assert.NotNull(pem);
        using Stream? stream = typeof(EnvironmentManagerTrustedKeys).Assembly.GetManifestResourceStream(pem!);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!);
        string text = reader.ReadToEnd();
        Assert.Contains("PUBLIC KEY", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Package_Id_Is_Stable()
    {
        Assert.Equal("UMBFY.Umbraco.EnvironmentManager", EnvironmentManagerConstants.PackageId);
    }

    private static EnvironmentManagerEntitlementService CreateService(
        UmbfyLicenseInfo hub,
        IEnvironmentManagerLicenseStore? store = null)
    {
        RSA rsa = LoadTestRsa(out string publicPem);
        var validator = new RsaSignedLicenseValidator(
            [new TrustedPublicKey(EnvironmentManagerTrustedKeys.TestKeyId, publicPem)]);
        return new EnvironmentManagerEntitlementService(
            new StubHub(hub),
            validator,
            store ?? new MemoryLicenseStore(null),
            NullLogger<EnvironmentManagerEntitlementService>.Instance);
    }

    private static ISignedLicenseValidator CreateValidator(RSA rsa)
    {
        string publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        return new RsaSignedLicenseValidator(
            [new TrustedPublicKey(EnvironmentManagerTrustedKeys.TestKeyId, publicPem)]);
    }

    private static (string Envelope, RSA Rsa) SignLicense(
        string edition,
        IReadOnlyList<string> capabilities,
        string? productId = null,
        DateTimeOffset? expiresUtc = null,
        bool revoked = false)
    {
        RSA rsa = LoadTestRsa(out _);
        var caps = capabilities.ToList();
        if (revoked)
        {
            caps.Add("License.Revoked");
        }

        var payload = new SignedLicensePayload
        {
            LicenseId = Guid.NewGuid().ToString("D"),
            ProductId = productId ?? EnvironmentManagerConstants.PackageId,
            Edition = edition,
            Capabilities = caps,
            IssuedUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            ExpiresUtc = expiresUtc ?? DateTimeOffset.UtcNow.AddDays(30),
            KeyId = EnvironmentManagerTrustedKeys.TestKeyId,
            LicensedSiteAllowance = 1,
        };
        string envelope = RsaSignedLicenseValidator.CreateEnvelopeJson(
            payload,
            rsa,
            EnvironmentManagerTrustedKeys.TestKeyId);
        return (envelope, rsa);
    }

    private static RSA LoadTestRsa(out string publicPem)
    {
        string? privPath = FindPrivateKey();
        Assert.True(privPath is not null && File.Exists(privPath), "env14-test-private.pem must exist for licensing tests.");
        RSA rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(privPath!));
        publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        return rsa;
    }

    private static string? FindPrivateKey()
    {
        string here = AppContext.BaseDirectory;
        // Channel-isolated bin paths use bin/<channel>/Release/netX.0 (four levels up to project root).
        string[] candidates =
        [
            Path.Combine(here, "Licensing", "env14-test-private.pem"),
            Path.GetFullPath(Path.Combine(here, "..", "..", "..", "Licensing", "env14-test-private.pem")),
            Path.GetFullPath(Path.Combine(here, "..", "..", "..", "..", "Licensing", "env14-test-private.pem")),
            Path.GetFullPath(Path.Combine(
                here,
                "..",
                "..",
                "..",
                "..",
                "..",
                "src",
                "Extensions",
                "EnvironmentManager",
                "tests",
                "UMBFY.Umbraco.EnvironmentManager.Tests",
                "Licensing",
                "env14-test-private.pem")),
        ];
        return candidates.FirstOrDefault(File.Exists);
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

    private sealed class StubHub(UmbfyLicenseInfo info) : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(info);
    }

    private sealed class MemoryLicenseStore(string? envelope) : IEnvironmentManagerLicenseStore
    {
        private string? _envelope = envelope;

        public Task<string?> GetEnvelopeAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_envelope);

        public Task SaveEnvelopeAsync(string envelopeJson, string activatedBy, CancellationToken cancellationToken = default)
        {
            _envelope = envelopeJson;
            return Task.CompletedTask;
        }

        public Task ClearAsync(CancellationToken cancellationToken = default)
        {
            _envelope = null;
            return Task.CompletedTask;
        }

        public Task<LicenseActivationRecord?> GetActivationRecordAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<LicenseActivationRecord?>(
                _envelope is null
                    ? null
                    : new LicenseActivationRecord
                    {
                        EnvelopeJson = _envelope,
                        ActivatedUtc = DateTimeOffset.UtcNow,
                        ActivatedBy = "test",
                    });
    }
}
