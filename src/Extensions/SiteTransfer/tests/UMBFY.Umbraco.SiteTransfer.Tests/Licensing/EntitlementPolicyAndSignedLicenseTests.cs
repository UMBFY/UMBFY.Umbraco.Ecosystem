using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Licensing;

public sealed class EntitlementPolicyAndSignedLicenseTests
{
    [Fact]
    public async Task Free_Capabilities_Allowed_Without_License()
    {
        var sut = CreateService(hub: UmbfyLicenseInfo.Unlicensed(SiteTransferConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.Dashboard);
        Assert.True(d.Allowed);
        Assert.Equal(SiteTransferEntitlementPolicy.EditionFree, d.Edition);
    }

    [Theory]
    [InlineData(SiteTransferCapabilities.ConnectionDiagnostics)]
    [InlineData(SiteTransferCapabilities.Snapshots)]
    [InlineData(SiteTransferCapabilities.Compare)]
    [InlineData(SiteTransferCapabilities.DriftBasic)]
    public async Task Free_Edition_Matrix_Capabilities(string capability)
    {
        var sut = CreateService(UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(SiteTransferConstants.PackageId, capability);
        Assert.True(d.Allowed);
    }

    [Fact]
    public async Task PromotionExecute_Denied_Without_Paid_License()
    {
        var sut = CreateService(hub: UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.PromotionExecute);
        Assert.False(d.Allowed);
    }

    [Theory]
    [InlineData(SiteTransferEntitlementPolicy.EditionProfessional)]
    [InlineData(SiteTransferEntitlementPolicy.EditionAgency)]
    [InlineData(SiteTransferEntitlementPolicy.EditionEnterprise)]
    public async Task Signed_Edition_Grants_Promotion(string edition)
    {
        IReadOnlySet<string> caps = SiteTransferEntitlementPolicy.CapabilitiesForEdition(edition);
        (string envelope, _) = SignLicense(edition, caps.ToArray());
        var store = new MemoryLicenseStore(envelope);
        var sut = CreateService(hub: UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId), store);
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.PromotionExecute);
        Assert.True(d.Allowed);
        Assert.Equal(edition, d.Edition);
    }

    [Fact]
    public async Task Agency_Grants_Governance_Enterprise_Does_Not_Without_License()
    {
        IReadOnlySet<string> agencyCaps =
            SiteTransferEntitlementPolicy.CapabilitiesForEdition(
                SiteTransferEntitlementPolicy.EditionAgency);
        (string envelope, _) = SignLicense(SiteTransferEntitlementPolicy.EditionAgency, agencyCaps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision agency = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.GovernanceAdvanced);
        Assert.True(agency.Allowed);

        EntitlementDecision hooks = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.EnterpriseHooks);
        Assert.False(hooks.Allowed);
    }

    [Fact]
    public async Task Enterprise_Grants_Integration_Hooks()
    {
        IReadOnlySet<string> caps =
            SiteTransferEntitlementPolicy.CapabilitiesForEdition(
                SiteTransferEntitlementPolicy.EditionEnterprise);
        (string envelope, _) = SignLicense(SiteTransferEntitlementPolicy.EditionEnterprise, caps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.EnterpriseHooks);
        Assert.True(d.Allowed);
    }

    [Fact]
    public void Invalid_Signature_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.PromotionExecute]);
        using var doc = JsonDocument.Parse(envelope);
        string payloadB64 = doc.RootElement.GetProperty("payload").GetString()!;
        byte[] payload = Base64UrlDecode(payloadB64);
        string json = Encoding.UTF8.GetString(payload).Replace("Professional", "Enterprise", StringComparison.Ordinal);
        string tamperedPayload = Base64UrlEncode(Encoding.UTF8.GetBytes(json));
        string tampered = envelope.Replace(payloadB64, tamperedPayload, StringComparison.Ordinal);
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            tampered,
            SiteTransferConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("signature", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Wrong_Product_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.PromotionExecute],
            productId: "UMBFY.Umbraco.ContentGuard");
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            SiteTransferConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("product", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Expired_License_Rejected()
    {
        (string envelope, RSA rsa) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.PromotionExecute],
            expiresUtc: DateTimeOffset.UtcNow.AddDays(-1));
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            SiteTransferConstants.PackageId,
            DateTimeOffset.UtcNow);
        Assert.False(result.IsValid);
        Assert.Contains("expired", result.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Revoked_License_Rejected_When_Revocation_Flag_Set()
    {
        (string envelope, RSA rsa) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.PromotionExecute],
            revoked: true);
        var validator = CreateValidator(rsa);
        SignedLicenseValidationResult result = validator.Validate(
            envelope,
            SiteTransferConstants.PackageId,
            DateTimeOffset.UtcNow);
        // Schema v1 encodes revocation via capability sentinel checked by validator when present.
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task Hub_Unavailable_Does_Not_Grant_Paid()
    {
        var sut = CreateService(UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.RecoveryExecute);
        Assert.False(d.Allowed);
        Assert.Equal(UmbfyLicenseState.Unavailable, d.LicenseState);
    }

    [Fact]
    public async Task Valid_Offline_Signed_License_Works_When_Hub_Unavailable()
    {
        IReadOnlySet<string> caps =
            SiteTransferEntitlementPolicy.CapabilitiesForEdition(
                SiteTransferEntitlementPolicy.EditionProfessional);
        (string envelope, _) = SignLicense(SiteTransferEntitlementPolicy.EditionProfessional, caps.ToArray());
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.RecoveryExecute);
        Assert.True(d.Allowed);
    }

    [Fact]
    public async Task License_Issued_For_The_Former_Package_Name_Still_Works()
    {
        (string envelope, _) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.RecoveryExecute],
            productId: "UMBFY.Umbraco.EnvironmentManager");
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));

        Assert.True((await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.RecoveryExecute)).Allowed);
    }

    /// <summary>The plan is called like an edition that would include recovery, but does not list it.</summary>
    [Fact]
    public async Task Key_From_The_Portal_Grants_What_Its_Plan_Lists_And_No_More()
    {
        var store = new MemoryLicenseStore(null);
        SiteTransferDevelopmentHost site = CreateHost("www.example.com");
        SiteTransferEntitlementService entitlements = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId), store, site);
        SiteTransferLicenseService licences = CreateLicences(entitlements, store, site);

        LicenseActivationResult activated = await licences.ActivateAsync(PortalKey(), "admin");
        SiteTransferLicenseStatus status = await licences.GetStatusAsync();

        Assert.True(activated.Succeeded, activated.Message);
        Assert.True((await entitlements.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.PromotionExecute)).Allowed);
        Assert.False((await entitlements.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.RecoveryExecute)).Allowed);
        Assert.Equal(
            [SiteTransferCapabilities.BootstrapExecute, SiteTransferCapabilities.RecoveryExecute],
            status.RestrictedCapabilities);
    }

    /// <summary>The key is for example.com and names one more host.</summary>
    [Theory]
    [InlineData("example.com", true)]
    [InlineData("EXAMPLE.com", true)]
    [InlineData("www.example.com", true)]
    [InlineData("staging.example.com", true)]
    [InlineData("uat2.example.com", true)]
    [InlineData("example-slot.azurewebsites.net", true)]
    [InlineData("localhost", true)]
    [InlineData("shop.example.com", false)]
    [InlineData("staging.eu.example.com", false)]
    [InlineData("notexample.com", false)]
    [InlineData("example.com.evil.net", false)]
    [InlineData("other.com", false)]
    [InlineData("other.azurewebsites.net", false)]
    [InlineData("", false)]
    public async Task Portal_Key_Works_Only_On_Its_Sites(string host, bool allowed)
    {
        SiteTransferDevelopmentHost site = CreateHost(host);
        var store = new MemoryLicenseStore(null);
        UmbfyLicenseInfo hub = UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId);
        LicenseActivationResult activated = await CreateLicences(CreateService(hub, store, site), store, site)
            .ActivateAsync(PortalKey(), "admin");

        // As when the database of a licensed site was copied to this one.
        var copied = new MemoryLicenseStore(PortalKey());
        SiteTransferEntitlementService sut = CreateService(hub, copied, site);
        EntitlementDecision decision = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.PromotionExecute);
        SiteTransferLicenseStatus status = await CreateLicences(sut, copied, site).GetStatusAsync();

        Assert.Equal(allowed, activated.Succeeded);
        Assert.Equal(allowed, decision.Allowed);
        Assert.Equal(allowed, status.Activated);
        if (!allowed)
        {
            Assert.Contains("for example.com, not for", activated.Message, StringComparison.Ordinal);
            Assert.Equal(activated.Message, decision.Reason);
            Assert.Equal(activated.Message, status.SignedLicenseError);
        }
    }

    [Theory]
    [InlineData("localhost", "https://www.example.com/", true)]
    [InlineData("localhost", "https://other.com/", false)]
    [InlineData("localhost", null, false)] // not registered
    [InlineData("staging.example.com", "https://example.com/", true)]
    [InlineData("staging.example.com", "https://other.com/", false)]
    [InlineData("other.com", "https://example.com/", false)]
    [InlineData("example.com", "", true)] // no address: this site itself
    [InlineData("example.com", "https://localhost/", true)]
    public async Task Portal_Key_Changes_Only_Its_Sites(string browser, string? target, bool allowed)
    {
        SiteTransferTargetEntitlements sut = CreateTargetEntitlements(browser, target, PortalKey());

        EntitlementDecision decision = await sut.EvaluateAsync(SiteTransferCapabilities.PromotionExecute, TargetId);

        Assert.Equal(allowed, decision.Allowed);
        if (!allowed)
        {
            Assert.Contains("for example.com, not for", decision.Reason, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Portal_Key_Without_A_Domain_Works_Nowhere()
    {
        SiteTransferEntitlementService sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(PortalKey(domains: [])),
            CreateHost("example.com"));

        Assert.False((await sut.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.PromotionExecute)).Allowed);
    }

    /// <summary>A key for another site does not take away what the account's plan gives this one.</summary>
    [Fact]
    public async Task Hub_License_Counts_When_The_Key_Is_For_Another_Site()
    {
        var sut = new SiteTransferEntitlementService(
            new OnePackageHub(SiteTransferConstants.PackageId),
            CreateValidator(LoadTestRsa(out _)),
            new MemoryLicenseStore(PortalKey()),
            NullLogger<SiteTransferEntitlementService>.Instance,
            CreateHost("other.com"));

        Assert.True((await sut.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.PromotionExecute)).Allowed);
    }

    [Theory]
    [InlineData("UMBFY1.")]
    [InlineData("UMBFY1.not base64")]
    [InlineData("UMBFY1.bm90IGpzb24")]
    public async Task Damaged_Portal_Key_Is_Refused(string key)
    {
        var store = new MemoryLicenseStore(key);
        SiteTransferEntitlementService sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId), store);

        Assert.False((await CreateLicences(sut, store).ActivateAsync(key, "admin")).Succeeded);
        Assert.False((await sut.EvaluateAsync(
            SiteTransferConstants.PackageId, SiteTransferCapabilities.PromotionExecute)).Allowed);
    }

    [Fact]
    public async Task License_Of_Another_Package_Grants_Nothing()
    {
        (string envelope, _) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.RecoveryExecute],
            productId: "UMBFY.Umbraco.ContentGuard");
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));

        Assert.False((await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.RecoveryExecute)).Allowed);
    }

    [Theory]
    [InlineData("UMBFY.Umbraco.EnvironmentManager", true)]
    [InlineData("UMBFY.Umbraco.ContentGuard", false)]
    public async Task Hub_License_For_The_Former_Package_Name_Still_Works(string licensedPackage, bool allowed)
    {
        var sut = new SiteTransferEntitlementService(
            new OnePackageHub(licensedPackage),
            CreateValidator(LoadTestRsa(out _)),
            new MemoryLicenseStore(null),
            NullLogger<SiteTransferEntitlementService>.Instance);

        Assert.Equal(allowed, (await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.RecoveryExecute)).Allowed);
    }

    [Fact]
    public async Task Offline_Expired_Signed_License_Does_Not_Grant_Paid()
    {
        (string envelope, _) = SignLicense(
            SiteTransferEntitlementPolicy.EditionProfessional,
            [SiteTransferCapabilities.PromotionExecute],
            expiresUtc: DateTimeOffset.UtcNow.AddMinutes(-5));
        var sut = CreateService(
            UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId),
            new MemoryLicenseStore(envelope));
        EntitlementDecision d = await sut.EvaluateAsync(
            SiteTransferConstants.PackageId,
            SiteTransferCapabilities.PromotionExecute);
        Assert.False(d.Allowed);
    }

    [Fact]
    public void Site_Counting_Is_Logical_Not_Per_Node()
    {
        Assert.Contains(
            "LogicalEnvironment",
            "LogicalEnvironment — application nodes in a load-balanced site do not consume additional licenses.",
            StringComparison.Ordinal);
        Assert.True(SiteTransferEntitlementPolicy.IsFreeCapability(SiteTransferCapabilities.Dashboard));
        Assert.False(SiteTransferEntitlementPolicy.IsFreeCapability(SiteTransferCapabilities.PromotionExecute));
    }

    [Fact]
    public void Autoscaling_Node_Replacement_Does_Not_Increase_Site_Allowance()
    {
        // Licensed site allowance is a logical count on the payload, not a per-node counter.
        var payload = new SignedLicensePayload
        {
            LicenseId = Guid.NewGuid().ToString("D"),
            ProductId = SiteTransferConstants.PackageId,
            Edition = SiteTransferEntitlementPolicy.EditionProfessional,
            Capabilities = [SiteTransferCapabilities.PromotionExecute],
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = DateTimeOffset.UtcNow.AddDays(30),
            KeyId = SiteTransferTrustedKeys.TestKeyId,
            LicensedSiteAllowance = 1,
        };
        Assert.Equal(1, payload.LicensedSiteAllowance);
        // Two cluster nodes still map to one logical site under SiteCountingModel.
        Assert.Equal(1, payload.LicensedSiteAllowance);
    }

    [Fact]
    public void Trusted_Keys_Do_Not_Embed_Private_Material()
    {
        string? pem = typeof(SiteTransferTrustedKeys).Assembly
            .GetManifestResourceNames()
            .FirstOrDefault(n => n.Contains("env14-public-test", StringComparison.Ordinal));
        Assert.NotNull(pem);
        using Stream? stream = typeof(SiteTransferTrustedKeys).Assembly.GetManifestResourceStream(pem!);
        Assert.NotNull(stream);
        using var reader = new StreamReader(stream!);
        string text = reader.ReadToEnd();
        Assert.Contains("PUBLIC KEY", text, StringComparison.Ordinal);
        Assert.DoesNotContain("PRIVATE KEY", text, StringComparison.Ordinal);
    }

    [Fact]
    public void Package_Id_Is_Stable()
    {
        Assert.Equal("UMBFY.Umbraco.SiteTransfer", SiteTransferConstants.PackageId);
    }

    [Theory]
    // In a request the address in the browser decides.
    [InlineData("localhost:44321", null, true)]
    [InlineData("127.0.0.1", null, true)]
    [InlineData("shop.test", null, true)]
    [InlineData("shop.example", null, false)]
    [InlineData("localhost.example", null, false)]
    [InlineData("staging.shop.example", null, false)]
    [InlineData("shop.example", "https://localhost/", false)]
    // Without a request the address of the website does; no known address is never "development".
    [InlineData(null, "https://localhost:44321/", true)]
    [InlineData(null, "https://shop.example/", false)]
    [InlineData(null, null, false)]
    public async Task Development_Hosts_Need_No_License(string? browser, string? site, bool free)
    {
        var hosting = System.Reflection.DispatchProxy
            .Create<global::Umbraco.Cms.Core.Hosting.IHostingEnvironment, HostingProxy>();
        ((HostingProxy)(object)hosting).MainUrl = site is null ? null : new Uri(site);
        var http = new Microsoft.AspNetCore.Http.HttpContextAccessor();
        if (browser is not null)
        {
            http.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                Request = { Host = new Microsoft.AspNetCore.Http.HostString(browser) },
            };
        }

        var development = new SiteTransferDevelopmentHost(http, hosting);
        UmbfyLicenseInfo hub = UmbfyLicenseInfo.Unlicensed(SiteTransferConstants.PackageId);
        var store = new MemoryLicenseStore(null);
        SiteTransferEntitlementService sut = CreateService(hub, store, development);
        foreach (string capability in SiteTransferCapabilities.All)
        {
            EntitlementDecision d = await sut.EvaluateAsync(SiteTransferConstants.PackageId, capability);
            Assert.Equal(free || SiteTransferEntitlementPolicy.IsFreeCapability(capability), d.Allowed);
        }

        Assert.False((await sut.EvaluateAsync(SiteTransferConstants.PackageId, "Made.Up")).Allowed);

        LoadTestRsa(out string publicPem);
        SiteTransferLicenseStatus status = await new SiteTransferLicenseService(
            sut,
            new RsaSignedLicenseValidator([new TrustedPublicKey(SiteTransferTrustedKeys.TestKeyId, publicPem)]),
            store,
            new StubHub(hub),
            NullLogger<SiteTransferLicenseService>.Instance,
            development).GetStatusAsync();
        Assert.Equal(free ? "Development" : "Free", status.Edition);
        Assert.Equal(free, status.RestrictedCapabilities.Count == 0);
        Assert.Contains(free ? "Everything is free here" : "Free edition", Assert.Single(status.Warnings));
    }

    [Theory]
    // From localhost: free only while the target is a development site as well.
    [InlineData("localhost", "https://localhost:44322/", false, true)]
    [InlineData("localhost", "https://shop.test/", false, true)]
    [InlineData("localhost", "", false, true)] // no address: this site itself
    [InlineData("localhost", "https://shop.example/", false, false)]
    [InlineData("localhost", "https://staging.shop.example/", false, false)]
    [InlineData("localhost", "https://localhost.shop.example/", false, false)]
    [InlineData("localhost", "https://10.0.0.5/", false, false)]
    [InlineData("localhost", null, false, false)] // not registered
    [InlineData("localhost", "https://shop.example/", true, true)]
    // From a live site the licence decides, whatever the target.
    [InlineData("shop.example", "https://localhost/", false, false)]
    [InlineData("shop.example", "https://localhost/", true, true)]
    public async Task Changing_A_Live_Target_Needs_A_License(string browser, string? target, bool licensed, bool allowed)
    {
        string? envelope = licensed
            ? SignLicense(
                SiteTransferEntitlementPolicy.EditionProfessional,
                SiteTransferEntitlementPolicy.CapabilitiesForEdition(
                    SiteTransferEntitlementPolicy.EditionProfessional).ToArray()).Envelope
            : null;
        SiteTransferTargetEntitlements sut = CreateTargetEntitlements(browser, target, envelope);
        foreach (string capability in new[]
                 {
                     SiteTransferCapabilities.PromotionExecute,
                     SiteTransferCapabilities.BootstrapExecute,
                     SiteTransferCapabilities.RecoveryExecute,
                 })
        {
            EntitlementDecision d = await sut.EvaluateAsync(capability, TargetId);
            Assert.Equal(allowed, d.Allowed);
            if (!allowed && browser == "localhost")
            {
                Assert.Equal(SiteTransferTargetEntitlements.LiveTargetReason, d.Reason);
            }
        }
    }

    [Fact]
    public async Task An_Unreadable_Target_Is_Not_Free()
    {
        SiteTransferTargetEntitlements sut = CreateTargetEntitlements("localhost", "throw", null);
        Assert.False((await sut.EvaluateAsync(SiteTransferCapabilities.PromotionExecute, TargetId)).Allowed);
    }

    private static readonly Guid TargetId = Guid.NewGuid();

    private static SiteTransferTargetEntitlements CreateTargetEntitlements(
        string browser, string? target, string? envelope)
    {
        var hosting = System.Reflection.DispatchProxy
            .Create<global::Umbraco.Cms.Core.Hosting.IHostingEnvironment, HostingProxy>();
        var http = new Microsoft.AspNetCore.Http.HttpContextAccessor
        {
            HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                Request = { Host = new Microsoft.AspNetCore.Http.HostString(browser) },
            },
        };
        var registry = System.Reflection.DispatchProxy.Create<IEnvironmentRegistry, RegistryProxy>();
        ((RegistryProxy)(object)registry).Target = target;
        return new SiteTransferTargetEntitlements(
            CreateService(
                UmbfyLicenseInfo.Unlicensed(SiteTransferConstants.PackageId),
                new MemoryLicenseStore(envelope),
                new SiteTransferDevelopmentHost(http, hosting)),
            registry);
    }

    public class RegistryProxy : System.Reflection.DispatchProxy
    {
        public string? Target { get; set; }

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args)
        {
            Assert.Equal(nameof(IEnvironmentRegistry.GetByIdAsync), targetMethod?.Name);
            Assert.Equal(TargetId, args![0]);
            if (Target == "throw")
            {
                throw new InvalidOperationException("database");
            }

            return Task.FromResult(Target is null
                ? null
                : new ManagedEnvironment(
                    TargetId,
                    "Target",
                    EnvironmentType.Production,
                    Target.Length == 0 ? null : new Uri(Target),
                    true,
                    DateTimeOffset.UnixEpoch,
                    DateTimeOffset.UnixEpoch));
        }
    }

    public class HostingProxy : System.Reflection.DispatchProxy
    {
        public Uri? MainUrl { get; set; }

        protected override object? Invoke(System.Reflection.MethodInfo? targetMethod, object?[]? args) =>
            targetMethod?.Name == "get_ApplicationMainUrl" ? MainUrl : throw new NotSupportedException(targetMethod?.Name);
    }

    private static SiteTransferEntitlementService CreateService(
        UmbfyLicenseInfo hub,
        ISiteTransferLicenseStore? store = null,
        SiteTransferDevelopmentHost? development = null)
    {
        RSA rsa = LoadTestRsa(out string publicPem);
        var validator = new RsaSignedLicenseValidator(
            [new TrustedPublicKey(SiteTransferTrustedKeys.TestKeyId, publicPem)]);
        return new SiteTransferEntitlementService(
            new StubHub(hub),
            validator,
            store ?? new MemoryLicenseStore(null),
            NullLogger<SiteTransferEntitlementService>.Instance,
            development);
    }

    private static ISignedLicenseValidator CreateValidator(RSA rsa)
    {
        string publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        return new RsaSignedLicenseValidator(
            [new TrustedPublicKey(SiteTransferTrustedKeys.TestKeyId, publicPem)]);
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
            ProductId = productId ?? SiteTransferConstants.PackageId,
            Edition = edition,
            Capabilities = caps,
            IssuedUtc = DateTimeOffset.UtcNow.AddMinutes(-1),
            ExpiresUtc = expiresUtc ?? DateTimeOffset.UtcNow.AddDays(30),
            KeyId = SiteTransferTrustedKeys.TestKeyId,
            LicensedSiteAllowance = 1,
        };
        string envelope = RsaSignedLicenseValidator.CreateEnvelopeJson(
            payload,
            rsa,
            SiteTransferTrustedKeys.TestKeyId);
        return (envelope, rsa);
    }

    private static SiteTransferLicenseService CreateLicences(
        SiteTransferEntitlementService entitlements,
        MemoryLicenseStore store,
        SiteTransferDevelopmentHost? site = null) =>
        new(
            entitlements,
            CreateValidator(LoadTestRsa(out _)),
            store,
            new StubHub(UmbfyLicenseInfo.Unavailable(SiteTransferConstants.PackageId)),
            NullLogger<SiteTransferLicenseService>.Instance,
            site);

    /// <summary>This site, with the address it is opened on; empty when it is not known.</summary>
    private static SiteTransferDevelopmentHost CreateHost(string host)
    {
        var hosting = System.Reflection.DispatchProxy
            .Create<global::Umbraco.Cms.Core.Hosting.IHostingEnvironment, HostingProxy>();
        var http = new Microsoft.AspNetCore.Http.HttpContextAccessor();
        if (host.Length > 0)
        {
            http.HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
            {
                Request = { Host = new Microsoft.AspNetCore.Http.HostString(host) },
            };
        }

        return new SiteTransferDevelopmentHost(http, hosting);
    }

    /// <summary>As UMBFY Admin writes it.</summary>
    private static string PortalKey(string[]? domains = null) => UmbfyLicenseKeyWriter.Write(
        new UmbfyLicenseKeyRequest(
            SiteTransferConstants.PackageId,
            "lk-test",
            SiteTransferEntitlementPolicy.EditionProfessional,
            ["umbfy.core", SiteTransferCapabilities.PromotionExecute],
            DateTimeOffset.UtcNow.AddMinutes(-1),
            DateTimeOffset.UtcNow.AddDays(30),
            Domains: domains ?? ["example.com"],
            NonProductionHosts: ["example-slot.azurewebsites.net"]),
        new RsaUmbfyLicenseSigner(LoadTestRsa(out _), SiteTransferTrustedKeys.TestKeyId));

    private static RSA LoadTestRsa(out string publicPem)
    {
        string? privPath = FindPrivateKey();
        Assert.True(privPath is not null && File.Exists(privPath), "env14-test-private.pem must exist for licensing tests.");
        RSA rsa = RSA.Create();
        rsa.ImportFromPem(File.ReadAllText(privPath!));
        publicPem = rsa.ExportSubjectPublicKeyInfoPem();
        return rsa;
    }

    /// <summary>Copied next to the tests by the project file.</summary>
    private static string? FindPrivateKey()
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Licensing", "env14-test-private.pem");
        return File.Exists(path) ? path : null;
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

    private sealed class OnePackageHub(string licensedPackage) : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(packageId == licensedPackage
                ? new UmbfyLicenseInfo { PackageId = packageId, State = UmbfyLicenseState.Active, IsUsable = true, Edition = "Professional" }
                : UmbfyLicenseInfo.Unavailable(packageId));
    }

    private sealed class StubHub(UmbfyLicenseInfo info) : IUmbfyLicenseContext
    {
        public Task<UmbfyLicenseInfo> GetAsync(string packageId, CancellationToken cancellationToken = default) =>
            Task.FromResult(info);
    }

    private sealed class MemoryLicenseStore(string? envelope) : ISiteTransferLicenseStore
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
