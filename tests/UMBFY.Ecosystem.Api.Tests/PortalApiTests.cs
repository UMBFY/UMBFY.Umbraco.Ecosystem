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
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

public sealed class PortalApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"umbfy-eco-portal-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<EcosystemDbContext>));
            services.RemoveAll(typeof(EcosystemDbContext));
            services.AddDbContext<EcosystemDbContext>(options =>
                options.UseSqlite($"Data Source={_dbPath}"));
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

public sealed class PortalApiTests : IClassFixture<PortalApiFactory>
{
    private readonly PortalApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public PortalApiTests(PortalApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Portal_Register_Login_Me_And_CrossOrg_Forbidden()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage registerA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "alice@example.com", displayName = "Alice", password = "Password123!" });
        Assert.Equal(HttpStatusCode.OK, registerA.StatusCode);
        AuthDto? alice = await registerA.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(alice);
        Assert.False(string.IsNullOrWhiteSpace(alice.AccessToken));
        Assert.NotEqual(Guid.Empty, alice.DefaultOrganizationId);

        using HttpResponseMessage registerB = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "bob@example.com", displayName = "Bob", password = "Password123!" });
        Assert.Equal(HttpStatusCode.OK, registerB.StatusCode);
        AuthDto? bob = await registerB.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(bob);
        Assert.NotEqual(alice.DefaultOrganizationId, bob.DefaultOrganizationId);

        using var aliceClient = _factory.CreateClient();
        aliceClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", alice.AccessToken);

        using HttpResponseMessage me = await aliceClient.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
        using JsonDocument meDoc = JsonDocument.Parse(await me.Content.ReadAsStringAsync());
        Assert.Equal("alice@example.com", meDoc.RootElement.GetProperty("email").GetString());

        using HttpResponseMessage orgs = await aliceClient.GetAsync("/api/portal/v1/organizations");
        Assert.Equal(HttpStatusCode.OK, orgs.StatusCode);

        using HttpResponseMessage crossOrg = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}");
        Assert.Equal(HttpStatusCode.Forbidden, crossOrg.StatusCode);

        using HttpResponseMessage crossDash = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, crossDash.StatusCode);

        using HttpResponseMessage crossInstall = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}/installations");
        Assert.Equal(HttpStatusCode.Forbidden, crossInstall.StatusCode);

        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "Alice@Example.com", password = "Password123!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);

        using HttpResponseMessage unauth = await client.GetAsync("/api/portal/v1/organizations");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
    }

    [Fact]
    public async Task Portal_Dashboard_Support_And_Installation_Isolation()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage registerA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "owner-a@example.com", displayName = "Owner A", password = "Password123!" });
        AuthDto? alice = await registerA.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(alice);

        using HttpResponseMessage registerB = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "owner-b@example.com", displayName = "Owner B", password = "Password123!" });
        AuthDto? bob = await registerB.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(bob);

        // Attach an installation to Alice's org via the installation API, then seed a stale LastSeen + expiring license.
        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "ShouldCreateSeparateOrg",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.Hub", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, installReg.StatusCode);
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Installation entity = await db.Installations.FirstAsync(x => x.Id == installation.InstallationId);
            entity.OrganizationId = alice.DefaultOrganizationId;
            entity.DisplayName = "Alice Prod";
            entity.Domain = "alice.example";
            entity.LastSeenUtc = DateTimeOffset.UtcNow.AddDays(-5);

            var product = new Product
            {
                Id = Guid.NewGuid(),
                Sku = "UMBFY.Umbraco.Hub",
                Name = "UMBFY Hub",
                CreatedUtc = DateTimeOffset.UtcNow,
                UpdatedUtc = DateTimeOffset.UtcNow,
            };
            db.Products.Add(product);
            db.Licenses.Add(new License
            {
                Id = Guid.NewGuid(),
                OrganizationId = alice.DefaultOrganizationId,
                ProductId = product.Id,
                Status = LicenseStatus.Active,
                ValidFromUtc = DateTimeOffset.UtcNow.AddDays(-10),
                ValidToUtc = DateTimeOffset.UtcNow.AddDays(7),
                CreatedUtc = DateTimeOffset.UtcNow,
                UpdatedUtc = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        }

        using var aliceClient = _factory.CreateClient();
        aliceClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", alice.AccessToken);

        using HttpResponseMessage dashboard = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/dashboard");
        Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
        using JsonDocument dashDoc = JsonDocument.Parse(await dashboard.Content.ReadAsStringAsync());
        Assert.Equal("NeedsAttention", dashDoc.RootElement.GetProperty("healthStatus").GetString());
        Assert.True(dashDoc.RootElement.GetProperty("attentionItems").GetArrayLength() >= 2);

        using HttpResponseMessage supportCreate = await aliceClient.PostAsJsonAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/support",
            new
            {
                title = "Portal bug",
                description = "Something from portal",
                type = "Bug",
                installationId = installation.InstallationId,
            });
        Assert.Equal(HttpStatusCode.OK, supportCreate.StatusCode);
        SupportDto? support = await supportCreate.Content.ReadFromJsonAsync<SupportDto>(JsonOptions);
        Assert.NotNull(support);

        using HttpResponseMessage supportGet = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/support/{support.Id}");
        Assert.Equal(HttpStatusCode.OK, supportGet.StatusCode);

        using var bobClient = _factory.CreateClient();
        bobClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", bob.AccessToken);

        using HttpResponseMessage bobSupport = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/support/{support.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, bobSupport.StatusCode);

        using HttpResponseMessage bobInstall = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/installations/{installation.InstallationId}");
        Assert.Equal(HttpStatusCode.Forbidden, bobInstall.StatusCode);

        using HttpResponseMessage aliceInstall = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/installations/{installation.InstallationId}");
        Assert.Equal(HttpStatusCode.OK, aliceInstall.StatusCode);

        using HttpResponseMessage packages = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/packages");
        Assert.Equal(HttpStatusCode.OK, packages.StatusCode);

        using HttpResponseMessage licenses = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/licenses");
        Assert.Equal(HttpStatusCode.OK, licenses.StatusCode);
        using JsonDocument licenseDoc = JsonDocument.Parse(await licenses.Content.ReadAsStringAsync());
        Assert.Equal(1, licenseDoc.RootElement.GetArrayLength());
        Assert.Equal("ExpiringSoon", licenseDoc.RootElement[0].GetProperty("humanStatus").GetString());
    }


    [Fact]
    public async Task Portal_Members_Packages_Licenses_CrossOrg_Forbidden()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage registerA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "mem-a@example.com", displayName = "Mem A", password = "Password123!", organizationName = "Alpha Org" });
        Assert.Equal(HttpStatusCode.OK, registerA.StatusCode);
        AuthDto? alice = await registerA.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(alice);

        using HttpResponseMessage registerB = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email = "mem-b@example.com", displayName = "Mem B", password = "Password123!", organizationName = "Beta Org" });
        AuthDto? bob = await registerB.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(bob);

        using var aliceClient = _factory.CreateClient();
        aliceClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", alice.AccessToken);

        using HttpResponseMessage members = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/members");
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        using JsonDocument membersDoc = JsonDocument.Parse(await members.Content.ReadAsStringAsync());
        Assert.Equal(1, membersDoc.RootElement.GetArrayLength());
        Assert.Equal("Owner", membersDoc.RootElement[0].GetProperty("role").GetString());

        using HttpResponseMessage org = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}");
        Assert.Equal(HttpStatusCode.OK, org.StatusCode);
        using JsonDocument orgDoc = JsonDocument.Parse(await org.Content.ReadAsStringAsync());
        Assert.Equal("Alpha Org", orgDoc.RootElement.GetProperty("name").GetString());

        using var bobClient = _factory.CreateClient();
        bobClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", bob.AccessToken);

        using HttpResponseMessage crossMembers = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/members");
        Assert.Equal(HttpStatusCode.Forbidden, crossMembers.StatusCode);

        using HttpResponseMessage crossPackages = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/packages");
        Assert.Equal(HttpStatusCode.Forbidden, crossPackages.StatusCode);

        using HttpResponseMessage crossLicenses = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/licenses");
        Assert.Equal(HttpStatusCode.Forbidden, crossLicenses.StatusCode);

        using HttpResponseMessage healthy = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}/dashboard");
        Assert.Equal(HttpStatusCode.OK, healthy.StatusCode);
        using JsonDocument dash = JsonDocument.Parse(await healthy.Content.ReadAsStringAsync());
        Assert.Equal("Healthy", dash.RootElement.GetProperty("healthStatus").GetString());
        Assert.Equal(0, dash.RootElement.GetProperty("attentionItems").GetArrayLength());
    }

    private sealed class AuthDto
    {
        public Guid UserId { get; set; }

        public string AccessToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }
    }

    private sealed class InstallDto
    {
        public Guid InstallationId { get; set; }

        public Guid OrganizationId { get; set; }
    }

    private sealed class SupportDto
    {
        public Guid Id { get; set; }
    }
}
