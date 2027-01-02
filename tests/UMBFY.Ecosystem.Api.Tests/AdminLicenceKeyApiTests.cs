using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>A host with a development signing key, so Admin can issue offline licence keys.</summary>
public sealed class LicenceSigningApiFactory : WebApplicationFactory<Program>
{
    public const string KeyId = "umbfy-test-2027-1";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"umbfy-eco-keys-{Guid.NewGuid():N}.db");
    private readonly RSA _rsa = RSA.Create(2048);

    public string PublicKeyPem => _rsa.ExportSubjectPublicKeyInfoPem();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting(EcosystemLicenceSigningOptions.SectionName + ":KeyId", KeyId);
        builder.UseSetting(EcosystemLicenceSigningOptions.SectionName + ":PrivateKeyPem", _rsa.ExportRSAPrivateKeyPem());
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<EcosystemDbContext>));
            services.RemoveAll(typeof(EcosystemDbContext));
            services.AddDbContext<EcosystemDbContext>((_, options) =>
                EcosystemDbContextConfiguration.Configure(
                    options,
                    new EcosystemDatabaseOptions { Provider = EcosystemDatabaseProvider.Sqlite },
                    $"Data Source={_dbPath}"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        _rsa.Dispose();
        try
        {
            if (File.Exists(_dbPath))
            {
                File.Delete(_dbPath);
            }
        }
        catch
        {
            // best effort
        }
    }
}

public sealed class AdminLicenceKeyApiTests : IClassFixture<LicenceSigningApiFactory>
{
    private readonly LicenceSigningApiFactory _factory;

    public AdminLicenceKeyApiTests(LicenceSigningApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Admin_Issues_A_Signed_Domain_Bound_Key_The_Package_Validates()
    {
        Guid planId = await SeedStarterKitPlanAsync();
        using HttpClient admin = await LoginAsync();

        using (HttpResponseMessage get = await admin.GetAsync("/api/admin/v1/licence-keys"))
        {
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await get.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("canIssue").GetBoolean());
            Assert.Equal(LicenceSigningApiFactory.KeyId, doc.RootElement.GetProperty("keyId").GetString());
            Assert.Contains(doc.RootElement.GetProperty("plans").EnumerateArray(), p => p.GetProperty("planId").GetGuid() == planId);
        }

        string key;
        using (HttpResponseMessage issue = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
               {
                   planId,
                   customerName = "Contoso",
                   domains = new[] { "https://WWW.Contoso.com/" },
                   nonProductionHosts = new[] { "staging.contoso.com" },
                   expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
               }))
        {
            Assert.Equal(HttpStatusCode.OK, issue.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await issue.Content.ReadAsStringAsync());
            Assert.Equal(["contoso.com"], doc.RootElement.GetProperty("domains").EnumerateArray().Select(d => d.GetString()!).ToArray());
            key = doc.RootElement.GetProperty("licenceKey").GetString()!;
        }

        Assert.StartsWith(UmbfyLicenseKeyWriter.CompactPrefix, key, StringComparison.Ordinal);
        RsaSignedLicenseValidator validator = new([new TrustedPublicKey(LicenceSigningApiFactory.KeyId, _factory.PublicKeyPem)]);
        SignedLicenseValidationResult result = validator.Validate(
            UmbfyLicenseKeyWriter.ToEnvelopeJson(key),
            "UMBFY.Umbraco.StarterKit",
            DateTimeOffset.UtcNow);
        Assert.True(result.IsValid, result.Error);
        Assert.Contains("umbfy.component.team", result.Payload!.Capabilities);
        Assert.Equal(("Business", 2), (result.Payload.Edition, result.Payload.LicensedSiteAllowance));
        Assert.Equal(20, result.Payload.Limits?["test.pages"]);

        string payload = Encoding.UTF8.GetString(UmbfyLicenseKeyWriter.Base64UrlDecode(
            JsonDocument.Parse(UmbfyLicenseKeyWriter.ToEnvelopeJson(key)).RootElement.GetProperty("payload").GetString()!));
        Assert.Contains("\"contoso.com\"", payload, StringComparison.Ordinal);
        Assert.Contains("\"staging.contoso.com\"", payload, StringComparison.Ordinal);

        using (HttpResponseMessage list = await admin.GetAsync("/api/admin/v1/licence-keys"))
        {
            using JsonDocument doc = JsonDocument.Parse(await list.Content.ReadAsStringAsync());
            Assert.Contains(doc.RootElement.GetProperty("issued").EnumerateArray(), i => i.GetProperty("licenceKey").GetString() == key);
        }
    }

    /// <summary>A plan without a tick list includes every paid feature of its product.</summary>
    [Fact]
    public async Task A_Site_Transfer_Plan_Gets_An_Offline_Key_With_Its_Features()
    {
        Guid planId = await SeedPlanAsync("UMBFY.Umbraco.SiteTransfer", "Site Transfer");
        using HttpClient admin = await LoginAsync();

        using HttpResponseMessage issue = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId,
            domains = new[] { "contoso.com" },
            expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
        });

        Assert.True(issue.IsSuccessStatusCode, await issue.Content.ReadAsStringAsync());
        using JsonDocument doc = JsonDocument.Parse(await issue.Content.ReadAsStringAsync());
        RsaSignedLicenseValidator validator = new([new TrustedPublicKey(LicenceSigningApiFactory.KeyId, _factory.PublicKeyPem)]);
        SignedLicenseValidationResult result = validator.Validate(
            UmbfyLicenseKeyWriter.ToEnvelopeJson(doc.RootElement.GetProperty("licenceKey").GetString()!),
            "UMBFY.Umbraco.SiteTransfer",
            DateTimeOffset.UtcNow);
        Assert.True(result.IsValid, result.Error);
        Assert.Equal(
            ["umbfy.core", "Promotion.Execute", "Bootstrap.Execute", "Recovery.Execute"],
            result.Payload!.Capabilities);
    }

    [Theory]
    [InlineData(BillingType.Subscription)]
    [InlineData(BillingType.PerpetualPurchase)]
    public async Task Inqivo_Hub_Only_Plans_Are_Not_Offered_And_Cannot_Issue_Offline_Keys(BillingType billingType)
    {
        Guid planId = await SeedPlanAsync("UMBFY.Umbraco.Inqivo", "Inqivo Pro", billingType);
        Guid starterKitId = await SeedStarterKitPlanAsync();
        Guid siteTransferId = await SeedPlanAsync("UMBFY.Umbraco.SiteTransfer", "Site Transfer");
        Guid contentStudioId = await SeedPlanAsync("UMBFY.Umbraco.ContentStudio", "Content Studio");
        using HttpClient admin = await LoginAsync();

        using HttpResponseMessage listing = await admin.GetAsync("/api/admin/v1/licence-keys");
        Assert.Equal(HttpStatusCode.OK, listing.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await listing.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.GetProperty("canIssue").GetBoolean());
        string[] packageIds = doc.RootElement.GetProperty("catalogPackageIds").EnumerateArray().Select(p => p.GetString()!).ToArray();
        Assert.Equal(["UMBFY.Umbraco.ContentStudio", "UMBFY.Umbraco.SiteTransfer", "UMBFY.Umbraco.StarterKit"], packageIds);
        Guid[] planIds = doc.RootElement.GetProperty("plans").EnumerateArray().Select(p => p.GetProperty("planId").GetGuid()).ToArray();
        Assert.DoesNotContain(planId, planIds);
        Assert.Contains(starterKitId, planIds);
        Assert.Contains(siteTransferId, planIds);
        Assert.Contains(contentStudioId, planIds);

        using HttpResponseMessage attempt = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId,
            domains = new[] { "contoso.com" },
            expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, attempt.StatusCode);
        Assert.Contains("does not support downloadable offline licence keys", await attempt.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.False(await db.IssuedLicenceKeys.AnyAsync(x => x.PlanId == planId));
    }

    [Fact]
    public async Task Issuing_Rejects_Development_Hosts_And_Products_Without_A_Feature_Catalogue()
    {
        Guid planId = await SeedStarterKitPlanAsync();
        Guid noCatalogPlanId = await SeedPlanAsync("UMBFY.Umbraco.ContentGuard", "Content Guard");
        using HttpClient admin = await LoginAsync();

        using HttpResponseMessage localhost = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId,
            domains = new[] { "localhost" },
            expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, localhost.StatusCode);

        using HttpResponseMessage tooMany = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId,
            domains = new[] { "a.com", "b.com", "c.com" },
            expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Contains("covers 2 domains", await tooMany.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        using HttpResponseMessage noCatalog = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId = noCatalogPlanId,
            domains = new[] { "contoso.com" },
            expiresUtc = DateTimeOffset.UtcNow.AddYears(1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, noCatalog.StatusCode);

        using HttpResponseMessage expired = await admin.PostAsJsonAsync("/api/admin/v1/licence-keys", new
        {
            planId,
            domains = new[] { "contoso.com" },
            expiresUtc = DateTimeOffset.UtcNow.AddDays(-1),
        });
        Assert.Equal(HttpStatusCode.BadRequest, expired.StatusCode);
    }

    private Task<Guid> SeedStarterKitPlanAsync() => SeedPlanAsync("UMBFY.Umbraco.StarterKit", "Starter Kit");

    private async Task<Guid> SeedPlanAsync(string packageId, string name, BillingType billingType = BillingType.Subscription)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Product product = new()
        {
            Id = Guid.NewGuid(),
            Sku = "SK-" + Guid.NewGuid().ToString("N")[..8],
            Code = "p-" + Guid.NewGuid().ToString("N")[..8],
            Name = name,
            PackageId = packageId,
            Status = ProductCatalogStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        ProductPlan plan = new()
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = "business",
            Name = "Business",
            EntitlementType = billingType.ToString(),
            BillingType = billingType,
            BillingInterval = billingType == BillingType.PerpetualPurchase ? BillingInterval.None : BillingInterval.Monthly,
            CapabilitiesJson = packageId == "UMBFY.Umbraco.Inqivo"
                ? """["inqivo.crm","inqivo.advanced-workflows","inqivo.webhooks","inqivo.analytics"]"""
                : null,
            InstallationLimit = 2,
            AllowancesJson = """{"test.pages":20}""",
            Status = ProductPlanStatus.Active,
            IsActive = true,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Products.Add(product);
        db.ProductPlans.Add(plan);
        await db.SaveChangesAsync();
        return plan.Id;
    }

    private async Task<HttpClient> LoginAsync()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email = AdminOperatorSeeder.DemoEmail, password = AdminOperatorSeeder.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", doc.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
