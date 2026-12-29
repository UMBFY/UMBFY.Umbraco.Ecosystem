using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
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

[Collection(PortalApiTestCollection.Name)]
public sealed class PortalApiTests
{
    private readonly PortalApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public PortalApiTests(PortalApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Portal_Register_Verify_Login_And_CrossOrg_Forbidden()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;

        using HttpResponseMessage registerA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email = "alice@example.com",
                displayName = "Alice",
                password = "Password12345!",
                organizationName = "Alice Org",
            });
        Assert.Equal(HttpStatusCode.OK, registerA.StatusCode);
        using JsonDocument regDoc = JsonDocument.Parse(await registerA.Content.ReadAsStringAsync());
        Assert.True(regDoc.RootElement.GetProperty("verificationRequired").GetBoolean());
        Assert.False(regDoc.RootElement.TryGetProperty("accessToken", out _));

        string tokenA = ExtractTokenFromLastEmail("alice@example.com");
        using HttpResponseMessage verifyA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email = "alice@example.com", token = tokenA });
        Assert.Equal(HttpStatusCode.OK, verifyA.StatusCode);

        using HttpResponseMessage loginA = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "alice@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, loginA.StatusCode);
        AuthDto? alice = await loginA.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(alice);
        Assert.False(string.IsNullOrWhiteSpace(alice.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(alice.RefreshToken));
        Assert.NotEqual(Guid.Empty, alice.DefaultOrganizationId);

        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage registerB = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email = "bob@example.com",
                displayName = "Bob",
                password = "Password12345!",
                organizationName = "Bob Org",
            });
        Assert.Equal(HttpStatusCode.OK, registerB.StatusCode);
        string tokenB = ExtractTokenFromLastEmail("bob@example.com");
        await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email = "bob@example.com", token = tokenB });
        using HttpResponseMessage loginB = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "bob@example.com", password = "Password12345!" });
        AuthDto? bob = await loginB.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(bob);

        using var aliceClient = _factory.CreateClient();
        aliceClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", alice.AccessToken);

        using HttpResponseMessage me = await aliceClient.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using HttpResponseMessage crossOrg = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}");
        Assert.Equal(HttpStatusCode.Forbidden, crossOrg.StatusCode);

        using HttpResponseMessage crossDash = await aliceClient.GetAsync(
            $"/api/portal/v1/organizations/{bob.DefaultOrganizationId}/dashboard");
        Assert.Equal(HttpStatusCode.Forbidden, crossDash.StatusCode);

        using HttpResponseMessage unauth = await client.GetAsync("/api/portal/v1/organizations");
        Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);
    }

    [Fact]
    public async Task Portal_Login_Lockout_And_Password_Reset_Invalidates_Session()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;

        await RegisterAndVerifyAsync(client, "lock@example.com", "Lock User", "Org Lock", "Password12345!");

        for (int i = 0; i < 5; i++)
        {
            using HttpResponseMessage fail = await client.PostAsJsonAsync(
                "/api/portal/v1/auth/login",
                new { email = "lock@example.com", password = "WrongPassword!!" });
            Assert.True(
                fail.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
                $"unexpected {fail.StatusCode}");
        }

        using HttpResponseMessage locked = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "lock@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.Forbidden, locked.StatusCode);

        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage forgot = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/forgot-password",
            new { email = "lock@example.com" });
        Assert.Equal(HttpStatusCode.OK, forgot.StatusCode);
        string resetToken = ExtractTokenFromLastEmail("lock@example.com");

        // Unlock via admin-less path: wait not needed if reset clears lockout.
        using HttpResponseMessage reset = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/reset-password",
            new { email = "lock@example.com", token = resetToken, newPassword = "NewPassword12345!" });
        Assert.Equal(HttpStatusCode.OK, reset.StatusCode);

        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "lock@example.com", password = "NewPassword12345!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);

        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        using HttpResponseMessage me = await authed.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);

        using HttpResponseMessage sessions = await authed.GetAsync("/api/portal/v1/auth/sessions");
        Assert.Equal(HttpStatusCode.OK, sessions.StatusCode);
        string sessionsBody = await sessions.Content.ReadAsStringAsync();
        Assert.Contains(auth.SessionId.ToString("D"), sessionsBody, StringComparison.OrdinalIgnoreCase);

        await authed.PostAsJsonAsync(
            "/api/portal/v1/auth/change-password",
            new { currentPassword = "NewPassword12345!", newPassword = "NewerPassword123!" });

        using HttpResponseMessage meAfter = await authed.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meAfter.StatusCode);
    }

    [Fact]
    public async Task Portal_Dashboard_Support_And_Installation_Isolation()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(
            client,
            "owner-a@example.com",
            "Owner A",
            "Org A",
            "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(
            client,
            "owner-b@example.com",
            "Owner B",
            "Org B",
            "Password12345!");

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
                Code = "hub",
                Sku = "UMBFY.Umbraco.Hub",
                Name = "UMBFY Hub",
                Status = ProductCatalogStatus.Active,
                PackageId = "UMBFY.Umbraco.Hub",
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
    }

    [Fact]
    public async Task Portal_Weak_Password_And_Duplicate_Email_Rejected()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage weak = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email = "weak@example.com",
                displayName = "Weak",
                password = "short",
                organizationName = "Weak Org",
            });
        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        await RegisterAndVerifyAsync(client, "dup@example.com", "Dup", "Dup Org", "Password12345!");
        using HttpResponseMessage dup = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email = "dup@example.com",
                displayName = "Dup2",
                password = "Password12345!",
                organizationName = "Dup Org 2",
            });
        Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
    }

    [Fact]
    public async Task Portal_Unverified_Login_Token_Reuse_And_Concurrent_Duplicate_Email()
    {
        HttpClient client = _factory.CreateClient();
        DevelopmentEmailSender.LastMessage = null;

        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email = "pending@example.com",
                displayName = "Pending",
                password = "Password12345!",
                organizationName = "Pending Org",
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string token = ExtractTokenFromLastEmail("pending@example.com");

        using HttpResponseMessage loginPending = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "pending@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.Forbidden, loginPending.StatusCode);

        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email = "pending@example.com", token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        using HttpResponseMessage reuse = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email = "pending@example.com", token });
        Assert.Equal(HttpStatusCode.BadRequest, reuse.StatusCode);

        string concurrentEmail = $"race-{Guid.NewGuid():N}@example.com";
        Task<HttpResponseMessage>[] tasks = Enumerable.Range(0, 8)
            .Select(i => client.PostAsJsonAsync(
                "/api/portal/v1/auth/register",
                new
                {
                    email = concurrentEmail,
                    displayName = $"Race {i}",
                    password = "Password12345!",
                    organizationName = $"Race Org {i}",
                }))
            .ToArray();
        HttpResponseMessage[] results = await Task.WhenAll(tasks);
        int ok = results.Count(r => r.StatusCode == HttpStatusCode.OK);
        int conflict = results.Count(r => r.StatusCode == HttpStatusCode.Conflict);
        Assert.Equal(1, ok);
        Assert.Equal(7, conflict);
        foreach (HttpResponseMessage r in results)
        {
            r.Dispose();
        }
    }

    [Fact]
    public async Task Portal_Suspended_And_Disabled_Cannot_Login()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            "suspend@example.com",
            "Suspend",
            "Suspend Org",
            "Password12345!");

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PortalUser user = await db.PortalUsers.FirstAsync(x => x.Email == "suspend@example.com");
            user.Status = PortalUserStatus.Suspended;
            await db.SaveChangesAsync();
        }

        using var suspendedClient = _factory.CreateClient();
        suspendedClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        using HttpResponseMessage meSuspended = await suspendedClient.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meSuspended.StatusCode);

        using HttpResponseMessage suspended = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "suspend@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.Unauthorized, suspended.StatusCode);
        string suspendedBody = await suspended.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Suspended", suspendedBody, StringComparison.OrdinalIgnoreCase);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            PortalUser user = await db.PortalUsers.FirstAsync(x => x.Email == "suspend@example.com");
            user.Status = PortalUserStatus.Disabled;
            await db.SaveChangesAsync();
        }

        using HttpResponseMessage disabled = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email = "suspend@example.com", password = "Password12345!" });
        Assert.Equal(HttpStatusCode.Unauthorized, disabled.StatusCode);
        string disabledBody = await disabled.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Disabled", disabledBody, StringComparison.OrdinalIgnoreCase);

        using HttpResponseMessage meDisabled = await suspendedClient.GetAsync("/api/portal/v1/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, meDisabled.StatusCode);
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string org,
        string password)
    {
        await RegisterAndVerifyAsync(client, email, displayName, org, password);
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private async Task RegisterAndVerifyAsync(
        HttpClient client,
        string email,
        string displayName,
        string org,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName = org });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string token = ExtractTokenFromLastEmail(email);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
    }

    private static string ExtractTokenFromLastEmail(string email)
    {
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success, "verification/reset token missing from email body");
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private sealed class AuthDto
    {
        public Guid UserId { get; set; }

        public string AccessToken { get; set; } = string.Empty;

        public string RefreshToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }

        public Guid SessionId { get; set; }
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
