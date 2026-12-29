using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

[Collection(PortalApiTestCollection.Name)]
public sealed class InstallationActivationApiTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private readonly PortalApiFactory _factory;

    public InstallationActivationApiTests(PortalApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Activation_Handshake_Confirm_Poll_Connected_Without_DbSurgery()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"activate-{Guid.NewGuid():N}@example.com",
            "Activate User",
            "Activate Org",
            "Password12345!");

        InstallDto installation = await RegisterInstallationAsync(client);
        using HttpClient hub = InstallationClient(installation);

        using (HttpResponseMessage statusBefore = await hub.GetAsync("/api/v1/installations/activation/status"))
        {
            Assert.Equal(HttpStatusCode.OK, statusBefore.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await statusBefore.Content.ReadAsStringAsync());
            Assert.False(doc.RootElement.GetProperty("isConnected").GetBoolean());
            Assert.Equal("Unclaimed", doc.RootElement.GetProperty("status").GetString());
        }

        using HttpResponseMessage start = await hub.PostAsJsonAsync(
            "/api/v1/installations/activation/start",
            new { displayName = "Prod Site", domain = "prod.example.com" });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using JsonDocument startDoc = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        string activationUrl = startDoc.RootElement.GetProperty("activationUrl").GetString()!;
        Assert.Contains("/activation/", activationUrl, StringComparison.Ordinal);
        string code = activationUrl.Split("/activation/", StringSplitOptions.None)[^1];
        Assert.False(string.IsNullOrWhiteSpace(code));

        using HttpClient portal = Authed(auth.AccessToken);
        using HttpResponseMessage preview = await portal.GetAsync($"/api/portal/v1/activation/{Uri.EscapeDataString(code)}");
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        using JsonDocument previewDoc = JsonDocument.Parse(await preview.Content.ReadAsStringAsync());
        Assert.Equal(installation.InstallationId, previewDoc.RootElement.GetProperty("installationId").GetGuid());
        Assert.Equal("Prod Site", previewDoc.RootElement.GetProperty("displayName").GetString());

        using HttpResponseMessage confirm = await portal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = auth.DefaultOrganizationId, displayName = "Prod Site" });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        using (HttpResponseMessage statusAfter = await hub.GetAsync("/api/v1/installations/activation/status"))
        {
            Assert.Equal(HttpStatusCode.OK, statusAfter.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await statusAfter.Content.ReadAsStringAsync());
            Assert.True(doc.RootElement.GetProperty("isConnected").GetBoolean());
            Assert.Equal("Connected", doc.RootElement.GetProperty("status").GetString());
            Assert.Equal(auth.DefaultOrganizationId, doc.RootElement.GetProperty("organizationId").GetGuid());
        }

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            Installation entity = await db.Installations.SingleAsync(x => x.Id == installation.InstallationId);
            Assert.Equal(auth.DefaultOrganizationId, entity.OrganizationId);
            Assert.Equal(InstallationStatus.Active, entity.Status);
            Assert.Equal("Prod Site", entity.DisplayName);
            Assert.False(string.IsNullOrWhiteSpace(entity.CredentialHash));
        }

        // Credentials still authenticate after claim.
        using HttpResponseMessage heartbeat = await hub.PostAsJsonAsync(
            $"/api/v1/installations/{installation.InstallationId:D}/heartbeat",
            new { hubVersion = "0.1.1", packages = Array.Empty<object>() });
        Assert.Equal(HttpStatusCode.NoContent, heartbeat.StatusCode);
    }

    [Fact]
    public async Task Linking_A_Website_Gives_It_The_Free_Plan_And_Its_Pages_Are_Counted()
    {
        string packageId = await SeedFreePlanAsync(limit: 2);
        string allowances = $"packages/{packageId}/allowances";
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"free-{Guid.NewGuid():N}@example.com",
            "Free User",
            "Free Org",
            "Password12345!");
        InstallDto installation = await RegisterInstallationAsync(client);
        InstallDto stranger = await RegisterInstallationAsync(client);
        using HttpClient hub = InstallationClient(installation);
        string root = $"/api/v1/installations/{installation.InstallationId:D}/";
        var heartbeat = new { hubVersion = "1.1.0", packages = new[] { new { packageId, version = "1.0.0" } } };

        // Not linked: the heartbeat gives nothing, and nothing may be created.
        (await hub.PostAsJsonAsync(root + "heartbeat", heartbeat)).EnsureSuccessStatusCode();
        await DrainOutboxAsync();
        Assert.Equal("not-licensed", (await ReserveAsync("a")).GetProperty("reason").GetString());

        using HttpResponseMessage start = await hub.PostAsJsonAsync(
            "/api/v1/installations/activation/start",
            new { displayName = "Free site", domain = "free.example.com" });
        using JsonDocument startDoc = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        string code = startDoc.RootElement.GetProperty("activationUrl").GetString()!.Split("/activation/")[^1];
        using HttpClient portal = Authed(auth.AccessToken);
        (await portal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = auth.DefaultOrganizationId })).EnsureSuccessStatusCode();
        await DrainOutboxAsync();

        string licences = await hub.GetStringAsync(root + "licenses");
        Assert.Contains(packageId, licences, StringComparison.Ordinal);
        JsonElement two = await ReserveAsync("a", "b");
        Assert.True(two.GetProperty("allowed").GetBoolean());
        Assert.Equal(0, two.GetProperty("remaining").GetInt32());
        Assert.Equal("limit-reached", (await ReserveAsync("c")).GetProperty("reason").GetString());

        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(hub, "confirm", "a"));
        Assert.Equal(HttpStatusCode.NoContent, await PostAsync(hub, "release", "b"));
        using JsonDocument left = JsonDocument.Parse(await hub.GetStringAsync(root + allowances));
        Assert.Equal(1, left.RootElement.GetProperty("allowances")[0].GetProperty("remaining").GetInt32());

        // Bad input, no credentials, and another website's credentials.
        Assert.Equal(HttpStatusCode.BadRequest, await PostAsync(hub, "reserve"));
        Assert.Equal(HttpStatusCode.Unauthorized, await PostAsync(client, "reserve", "x"));
        using HttpClient other = InstallationClient(stranger);
        Assert.Equal(HttpStatusCode.Forbidden, await PostAsync(other, "reserve", "x"));
        Assert.Equal(HttpStatusCode.Forbidden, await PostAsync(other, "release", "a"));
        Assert.Equal(HttpStatusCode.Forbidden, (await other.GetAsync(root + allowances)).StatusCode);

        async Task<JsonElement> ReserveAsync(params string[] references)
        {
            using HttpResponseMessage response = await hub.PostAsJsonAsync($"{root}{allowances}/test.pages/reserve", new { references });
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            return doc.RootElement.Clone();
        }

        async Task<HttpStatusCode> PostAsync(HttpClient http, string action, params string[] references)
        {
            using HttpResponseMessage response = await http.PostAsJsonAsync($"{root}{allowances}/test.pages/{action}", new { references });
            return response.StatusCode;
        }
    }

    private async Task DrainOutboxAsync()
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ICommercialOutboxProcessor>().ProcessPendingAsync();
    }

    private async Task<string> SeedFreePlanAsync(int limit)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        string suffix = Guid.NewGuid().ToString("N")[..10];
        Product product = new()
        {
            Id = Guid.NewGuid(),
            Code = $"free-{suffix}",
            Sku = $"FREE-{suffix}",
            // Other tests in this collection take the first active product by name.
            Name = $"zz Free Product {suffix}",
            PackageId = $"UMBFY.Umbraco.Free{suffix}",
            Status = ProductCatalogStatus.Active,
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        };
        db.Products.Add(product);
        db.ProductPlans.Add(new ProductPlan
        {
            Id = Guid.NewGuid(),
            ProductId = product.Id,
            Code = "free",
            Name = "Free",
            EntitlementType = "free",
            BillingType = BillingType.Free,
            InstallationLimit = 1,
            Status = ProductPlanStatus.Active,
            AllowancesJson = $$"""{"test.pages":{{limit}}}""",
            CreatedUtc = DateTimeOffset.UtcNow,
            UpdatedUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
        return product.PackageId!;
    }

    [Fact]
    public async Task Activation_Replay_And_CrossTenant_Rejected()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto alice = await RegisterVerifyLoginAsync(
            client,
            $"alice-act-{Guid.NewGuid():N}@example.com",
            "Alice",
            "Alice Org",
            "Password12345!");
        AuthDto bob = await RegisterVerifyLoginAsync(
            client,
            $"bob-act-{Guid.NewGuid():N}@example.com",
            "Bob",
            "Bob Org",
            "Password12345!");

        InstallDto installation = await RegisterInstallationAsync(client);
        using HttpClient hub = InstallationClient(installation);
        using HttpResponseMessage start = await hub.PostAsJsonAsync(
            "/api/v1/installations/activation/start",
            new { displayName = "Shared" });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using JsonDocument startDoc = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        string code = startDoc.RootElement.GetProperty("activationUrl").GetString()!.Split("/activation/")[^1];

        using HttpClient bobPortal = Authed(bob.AccessToken);
        using HttpResponseMessage cross = await bobPortal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = alice.DefaultOrganizationId });
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);

        using HttpClient alicePortal = Authed(alice.AccessToken);
        using HttpResponseMessage confirm = await alicePortal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = alice.DefaultOrganizationId });
        Assert.Equal(HttpStatusCode.OK, confirm.StatusCode);

        using HttpResponseMessage replay = await alicePortal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = alice.DefaultOrganizationId });
        Assert.Equal(HttpStatusCode.BadRequest, replay.StatusCode);
    }

    [Fact]
    public async Task Activation_Expired_Code_Rejected()
    {
        HttpClient client = _factory.CreateClient();
        AuthDto auth = await RegisterVerifyLoginAsync(
            client,
            $"expire-{Guid.NewGuid():N}@example.com",
            "Expire User",
            "Expire Org",
            "Password12345!");

        InstallDto installation = await RegisterInstallationAsync(client);
        using HttpClient hub = InstallationClient(installation);
        using HttpResponseMessage start = await hub.PostAsJsonAsync(
            "/api/v1/installations/activation/start",
            new { });
        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        using JsonDocument startDoc = JsonDocument.Parse(await start.Content.ReadAsStringAsync());
        string code = startDoc.RootElement.GetProperty("activationUrl").GetString()!.Split("/activation/")[^1];

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            InstallationActivationRequest request = await db.InstallationActivationRequests
                .SingleAsync(x => x.InstallationId == installation.InstallationId
                    && x.Status == InstallationActivationStatus.Pending);
            request.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using HttpClient portal = Authed(auth.AccessToken);
        using HttpResponseMessage preview = await portal.GetAsync($"/api/portal/v1/activation/{Uri.EscapeDataString(code)}");
        Assert.Equal(HttpStatusCode.NotFound, preview.StatusCode);

        using HttpResponseMessage confirm = await portal.PostAsJsonAsync(
            $"/api/portal/v1/activation/{Uri.EscapeDataString(code)}/confirm",
            new { organizationId = auth.DefaultOrganizationId });
        Assert.Equal(HttpStatusCode.BadRequest, confirm.StatusCode);
    }

    private HttpClient InstallationClient(InstallDto installation)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", installation.InstallationKey.ToString("D"));
        client.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", installation.Credential);
        return client;
    }

    private HttpClient Authed(string accessToken)
    {
        HttpClient client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<InstallDto> RegisterInstallationAsync(HttpClient client)
    {
        using HttpResponseMessage installReg = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Pending Claim Org",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.Hub", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, installReg.StatusCode);
        InstallDto? installation = await installReg.Content.ReadFromJsonAsync<InstallDto>(JsonOptions);
        Assert.NotNull(installation);
        return installation;
    }

    private async Task<AuthDto> RegisterVerifyLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string organizationName,
        string password)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new { email, displayName, password, organizationName });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        string token = ExtractTokenFromLastEmail(email);
        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthDto? auth = await login.Content.ReadFromJsonAsync<AuthDto>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private static string ExtractTokenFromLastEmail(string email)
    {
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        return Uri.UnescapeDataString(match.Groups[1].Value);
    }

    private sealed class AuthDto
    {
        public string AccessToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }
    }

    private sealed class InstallDto
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string Credential { get; set; } = string.Empty;
    }
}
