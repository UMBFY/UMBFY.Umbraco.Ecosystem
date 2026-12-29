using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Security;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

public sealed class AdminApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"umbfy-eco-admin-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<EcosystemDbContext>));
            services.RemoveAll(typeof(EcosystemDbContext));
            services.AddDbContext<EcosystemDbContext>((_, options) =>
                EcosystemDbContextConfiguration.Configure(
                    options,
                    new UMBFY.Ecosystem.Infrastructure.Options.EcosystemDatabaseOptions
                    {
                        Provider = UMBFY.Ecosystem.Infrastructure.Options.EcosystemDatabaseProvider.Sqlite,
                    },
                    $"Data Source={_dbPath}"));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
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

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class AdminApiTestCollection : ICollectionFixture<AdminApiFactory>
{
    public const string Name = "AdminApiTests";
}

[Collection(AdminApiTestCollection.Name)]
public sealed class AdminApiTests
{
    private readonly AdminApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public AdminApiTests(AdminApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Portal_Token_Cannot_Access_Admin_Dashboard()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;

        await RegisterAndVerifyPortalAsync(client, "portal-admin-deny@example.com", "Portal User", "Deny Org", "Password12345!");
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "portal-admin-deny@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        string portalToken = doc.RootElement.GetProperty("accessToken").GetString()!;

        using var portalClient = _factory.CreateClient();
        portalClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", portalToken);
        using HttpResponseMessage dashboard = await portalClient.GetAsync("/api/admin/v1/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, dashboard.StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_Admin_Dashboard_Denied()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.GetAsync("/api/admin/v1/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Operator_Login_Works_And_Me_Returns_SuperAdmin()
    {
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        Assert.Equal("SuperAdmin", auth.Role);
        Assert.False(string.IsNullOrWhiteSpace(auth.AccessToken));

        using var authed = AuthedClient(auth.AccessToken);
        using HttpResponseMessage me = await authed.GetAsync("/api/admin/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal(AdminOperatorSeeder.DemoEmail, doc.RootElement.GetProperty("email").GetString());
        Assert.Equal("SuperAdmin", doc.RootElement.GetProperty("role").GetString());

        using HttpResponseMessage dashboard = await authed.GetAsync("/api/admin/v1/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
    }

    [Fact]
    public async Task ReadOnly_Cannot_Revoke_License()
    {
        await EnsureOperatorAsync("readonly@umbfy.local", "ReadOnlyPass12!", OperatorRole.ReadOnly);
        Guid licenseId = await EnsureLicenseAsync();

        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, "readonly@umbfy.local", "ReadOnlyPass12!");
        using var authed = AuthedClient(auth.AccessToken);
        using HttpResponseMessage revoke = await authed.PostAsJsonAsync(
            $"/api/admin/v1/licenses/{licenseId:D}/revoke",
            new { reason = "should be denied" });
        Assert.Equal(HttpStatusCode.Forbidden, revoke.StatusCode);
    }

    [Fact]
    public async Task Support_Cannot_Publish_Release()
    {
        await EnsureOperatorAsync("support@umbfy.local", "SupportPass12!", OperatorRole.Support);
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, "support@umbfy.local", "SupportPass12!");
        using var authed = AuthedClient(auth.AccessToken);
        using HttpResponseMessage publish = await authed.PostAsJsonAsync(
            "/api/admin/v1/releases",
            new
            {
                packageId = "UMBFY.Umbraco.ContentGuard",
                version = "9.9.9-support-denied",
                channel = "Stable",
                supportedUmbracoRange = "[17.0.0,19.0.0)",
                publishImmediately = false,
                summary = "denied",
            });
        Assert.Equal(HttpStatusCode.Forbidden, publish.StatusCode);
    }

    [Fact]
    public async Task ReleaseManager_Can_Upsert_Draft()
    {
        await EnsureOperatorAsync("release@umbfy.local", "ReleasePass12!", OperatorRole.ReleaseManager);
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, "release@umbfy.local", "ReleasePass12!");
        using var authed = AuthedClient(auth.AccessToken);
        string version = $"1.0.{Random.Shared.Next(1000, 9999)}-draft";
        using HttpResponseMessage upsert = await authed.PostAsJsonAsync(
            "/api/admin/v1/releases",
            new
            {
                packageId = "UMBFY.Umbraco.ContentGuard",
                version,
                channel = "Stable",
                supportedUmbracoRange = "[17.0.0,19.0.0)",
                publishImmediately = false,
                summary = "admin draft",
            });
        Assert.Equal(HttpStatusCode.OK, upsert.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await upsert.Content.ReadAsStringAsync());
        Assert.Equal("UMBFY.Umbraco.ContentGuard", doc.RootElement.GetProperty("packageId").GetString());
        Assert.Equal(version, doc.RootElement.GetProperty("version").GetString());
        Assert.Equal("Draft", doc.RootElement.GetProperty("status").GetString());
    }

    [Fact]
    public async Task SuperAdmin_Can_Revoke_With_Reason_And_Audit_Appears()
    {
        Guid licenseId = await EnsureLicenseAsync();
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using var authed = AuthedClient(auth.AccessToken);

        string reason = $"revoked-for-test-{Guid.NewGuid():N}";
        using HttpResponseMessage revoke = await authed.PostAsJsonAsync(
            $"/api/admin/v1/licenses/{licenseId:D}/revoke",
            new { reason });
        Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);

        using HttpResponseMessage audit = await authed.GetAsync(
            $"/api/admin/v1/audit?action=Admin.License.Revoke&take=50");
        Assert.Equal(HttpStatusCode.OK, audit.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await audit.Content.ReadAsStringAsync());
        bool found = doc.RootElement.GetProperty("items").EnumerateArray()
            .Any(x => string.Equals(x.GetProperty("reason").GetString(), reason, StringComparison.Ordinal)
                && string.Equals(x.GetProperty("targetId").GetString(), licenseId.ToString("D"), StringComparison.OrdinalIgnoreCase));
        Assert.True(found);
    }

    [Fact]
    public async Task Org_Search_Supports_Paging()
    {
        await EnsureOrganizationsAsync(6, "AdminPageOrg");
        HttpClient client = _factory.CreateClient();
        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using var authed = AuthedClient(auth.AccessToken);

        using HttpResponseMessage page1 = await authed.GetAsync("/api/admin/v1/organizations?query=AdminPageOrg&skip=0&take=2");
        Assert.Equal(HttpStatusCode.OK, page1.StatusCode);
        using JsonDocument doc1 = JsonDocument.Parse(await page1.Content.ReadAsStringAsync());
        Assert.True(doc1.RootElement.GetProperty("total").GetInt32() >= 6);
        Assert.Equal(2, doc1.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, doc1.RootElement.GetProperty("skip").GetInt32());
        Assert.Equal(2, doc1.RootElement.GetProperty("take").GetInt32());

        using HttpResponseMessage page2 = await authed.GetAsync("/api/admin/v1/organizations?query=AdminPageOrg&skip=2&take=2");
        Assert.Equal(HttpStatusCode.OK, page2.StatusCode);
        using JsonDocument doc2 = JsonDocument.Parse(await page2.Content.ReadAsStringAsync());
        Assert.Equal(2, doc2.RootElement.GetProperty("items").GetArrayLength());
        string firstPageName = doc1.RootElement.GetProperty("items")[0].GetProperty("name").GetString()!;
        string secondPageName = doc2.RootElement.GetProperty("items")[0].GetProperty("name").GetString()!;
        Assert.NotEqual(firstPageName, secondPageName);
    }

    [Fact]
    public async Task Organization_Detail_Includes_Onboarding_Projection()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;
        string email = $"admin-onb-{Guid.NewGuid():N}@example.com";
        await RegisterAndVerifyPortalAsync(client, email, "Onboard User", "Onboard Org", "Password12345!");

        Guid organizationId;
        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Organization org = await db.Organizations.AsNoTracking()
                .SingleAsync(x => x.Name == "Onboard Org");
            organizationId = org.Id;
        }

        AdminAuthDto auth = await LoginOperatorAsync(client, AdminOperatorSeeder.DemoEmail, AdminOperatorSeeder.DemoPassword);
        using var authed = AuthedClient(auth.AccessToken);
        using HttpResponseMessage detail = await authed.GetAsync($"/api/admin/v1/organizations/{organizationId:D}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.True(doc.RootElement.TryGetProperty("onboarding", out JsonElement onboarding));
        Assert.True(onboarding.GetProperty("emailVerified").GetBoolean());
        Assert.True(onboarding.GetProperty("organizationExists").GetBoolean());
        Assert.False(onboarding.GetProperty("hasRegisteredInstallation").GetBoolean());
        Assert.False(onboarding.GetProperty("isComplete").GetBoolean());
        Assert.True(onboarding.GetProperty("completedCount").GetInt32() >= 2);
    }

    private HttpClient AuthedClient(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<AdminAuthDto> LoginOperatorAsync(HttpClient client, string email, string password)
    {
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AdminAuthDto? auth = await login.Content.ReadFromJsonAsync<AdminAuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private async Task EnsureOperatorAsync(string email, string password, OperatorRole role)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        ICredentialHasher hasher = scope.ServiceProvider.GetRequiredService<ICredentialHasher>();
        string normalized = email.Trim().ToLowerInvariant();
        UmbfyOperator? existing = await db.UmbfyOperators.FirstOrDefaultAsync(x => x.Email == normalized);
        if (existing is not null)
        {
            existing.Role = role;
            existing.Status = OperatorStatus.Active;
            (string hash, string salt) = hasher.Hash(password);
            existing.PasswordHash = hash;
            existing.PasswordSalt = salt;
            existing.UpdatedUtc = DateTimeOffset.UtcNow;
            await db.SaveChangesAsync();
            return;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        (string h, string s) = hasher.Hash(password);
        db.UmbfyOperators.Add(new UmbfyOperator
        {
            Id = Guid.NewGuid(),
            Email = normalized,
            DisplayName = role.ToString(),
            PasswordHash = h,
            PasswordSalt = s,
            Role = role,
            Status = OperatorStatus.Active,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedUtc = now,
            UpdatedUtc = now,
        });
        await db.SaveChangesAsync();
    }

    private async Task<Guid> EnsureLicenseAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        License? existing = await db.Licenses.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Status == LicenseStatus.Active);
        if (existing is not null)
        {
            return existing.Id;
        }

        DateTimeOffset now = DateTimeOffset.UtcNow;
        var org = new Organization
        {
            Id = Guid.NewGuid(),
            Name = $"License Org {Guid.NewGuid():N}"[..28],
            Status = OrganizationStatus.Active,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Organizations.Add(org);

        Product? product = await db.Products.AsNoTracking().FirstOrDefaultAsync();
        Guid productId = product?.Id ?? Guid.NewGuid();
        if (product is null)
        {
            db.Products.Add(new Product
            {
                Id = productId,
                Name = "Test Product",
                Code = $"TEST-{Guid.NewGuid():N}"[..12],
                Sku = $"SKU-{Guid.NewGuid():N}"[..16],
                PackageId = "UMBFY.Umbraco.ContentGuard",
                Status = ProductCatalogStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        }

        var license = new License
        {
            Id = Guid.NewGuid(),
            OrganizationId = org.Id,
            ProductId = productId,
            PackageId = "UMBFY.Umbraco.ContentGuard",
            Status = LicenseStatus.Active,
            ValidFromUtc = now.AddDays(-1),
            ValidToUtc = now.AddDays(30),
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Licenses.Add(license);
        await db.SaveChangesAsync();
        return license.Id;
    }

    private async Task EnsureOrganizationsAsync(int count, string prefix)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        int existing = await db.Organizations.CountAsync(x => x.Name.StartsWith(prefix));
        DateTimeOffset now = DateTimeOffset.UtcNow;
        for (int i = existing; i < count; i++)
        {
            db.Organizations.Add(new Organization
            {
                Id = Guid.NewGuid(),
                Name = $"{prefix}-{i:D2}",
                Status = OrganizationStatus.Active,
                CreatedUtc = now,
                UpdatedUtc = now,
            });
        }

        await db.SaveChangesAsync();
    }

    private static async Task RegisterAndVerifyPortalAsync(
        HttpClient client,
        string email,
        string displayName,
        string orgName,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName = orgName });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        System.Text.RegularExpressions.Match match = System.Text.RegularExpressions.Regex.Match(
            message.PlainTextBody,
            @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        string token = Uri.UnescapeDataString(match.Groups[1].Value);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
    }

    private sealed class AdminAuthDto
    {
        public Guid OperatorId { get; set; }

        public string Email { get; set; } = string.Empty;

        public string DisplayName { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        public string AccessToken { get; set; } = string.Empty;

        public string RefreshToken { get; set; } = string.Empty;
    }
}
