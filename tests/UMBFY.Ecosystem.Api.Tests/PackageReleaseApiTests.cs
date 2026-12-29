using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Services;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

public sealed class PackageReleaseApiTests : IClassFixture<EcosystemApiFactory>
{
    private readonly EcosystemApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public PackageReleaseApiTests(EcosystemApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Publish_List_And_Installation_Updates()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage unauthorized = await client.PostAsJsonAsync(
            "/api/ecosystem/v1/releases",
            new
            {
                packageId = "UMBFY.Umbraco.ContentGuard",
                version = "3.0.0",
                supportedUmbracoRange = "[17.0.0,19.0.0)",
                publishImmediately = true,
            });
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

        using var publisher = _factory.CreateClient();
        publisher.DefaultRequestHeaders.Add("X-UMBFY-Release-Token", "dev-release-publish-token");
        using HttpResponseMessage publish = await publisher.PostAsJsonAsync(
            "/api/ecosystem/v1/releases",
            new
            {
                packageId = "UMBFY.Umbraco.ContentGuard",
                version = "1.2.0",
                channel = "Stable",
                supportedUmbracoRange = "[17.0.0,19.0.0)",
                summary = "Release API test",
                changesMarkdown = "- API coverage",
                publishImmediately = true,
            });
        Assert.Equal(HttpStatusCode.OK, publish.StatusCode);

        using HttpResponseMessage list = await client.GetAsync(
            "/api/ecosystem/v1/packages/UMBFY.Umbraco.ContentGuard/releases");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        JsonElement releases = await list.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.True(releases.GetArrayLength() >= 1);

        using HttpResponseMessage registerResponse = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Release Updates Org",
                umbracoVersion = "17.1.0",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[]
                {
                    new { packageId = "UMBFY.Umbraco.ContentGuard", version = "1.0.0" },
                },
            });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        RegisterResult? registration = await registerResponse.Content.ReadFromJsonAsync<RegisterResult>(JsonOptions);
        Assert.NotNull(registration);

        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", registration.InstallationKey.ToString("D"));
        authed.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", registration.Credential);

        using HttpResponseMessage updates = await authed.GetAsync(
            $"/api/v1/installations/{registration.InstallationId}/updates");
        Assert.Equal(HttpStatusCode.OK, updates.StatusCode);
        JsonElement body = await updates.Content.ReadFromJsonAsync<JsonElement>(JsonOptions);
        Assert.True(body.GetProperty("updateStatusAvailable").GetBoolean());
        Assert.True(body.GetProperty("packages").GetArrayLength() >= 1);
    }

    private sealed class RegisterResult
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string Credential { get; set; } = string.Empty;
    }
}

[Collection(PortalApiTestCollection.Name)]
public sealed class PortalPackageReleaseApiTests
{
    private readonly PortalApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public PortalPackageReleaseApiTests(PortalApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Portal_Updates_Are_Tenant_Isolated()
    {
        HttpClient client = _factory.CreateClient();

        AuthResult alice = await RegisterLoginAsync(client, "alice-updates@example.com", "Alice Updates", "Alice Updates Org");
        AuthResult bob = await RegisterLoginAsync(client, "bob-updates@example.com", "Bob Updates", "Bob Updates Org");

        using HttpResponseMessage registerResponse = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "Alice Updates Org",
                umbracoVersion = "17.1.0",
                hubVersion = "0.1.0",
                environment = "Production",
                packages = new[]
                {
                    new { packageId = "UMBFY.Umbraco.ContentGuard", version = "1.0.0" },
                },
            });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        RegisterResult? installation = await registerResponse.Content.ReadFromJsonAsync<RegisterResult>(JsonOptions);
        Assert.NotNull(installation);

        Guid installationId = installation.InstallationId;

        using var bobClient = _factory.CreateClient();
        bobClient.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", bob.AccessToken);

        using HttpResponseMessage bobUpdates = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/installations/{installationId}/updates");
        Assert.Equal(HttpStatusCode.Forbidden, bobUpdates.StatusCode);

        using HttpResponseMessage bobReleases = await bobClient.GetAsync(
            $"/api/portal/v1/organizations/{alice.DefaultOrganizationId}/packages/UMBFY.Umbraco.ContentGuard/releases");
        Assert.Equal(HttpStatusCode.Forbidden, bobReleases.StatusCode);
    }

    private static async Task<AuthResult> RegisterLoginAsync(
        HttpClient client,
        string email,
        string displayName,
        string orgName)
    {
        DevelopmentEmailSender.LastMessage = null;
        using HttpResponseMessage register = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/register",
            new
            {
                email,
                displayName,
                password = "Password12345!",
                organizationName = orgName,
            });
        Assert.Equal(HttpStatusCode.OK, register.StatusCode);
        EmailMessage? message = DevelopmentEmailSender.LastMessageTo(email);
        Assert.NotNull(message);
        Match match = Regex.Match(message.PlainTextBody, @"token=([A-Za-z0-9_\-]+)");
        Assert.True(match.Success);
        string token = Uri.UnescapeDataString(match.Groups[1].Value);

        using HttpResponseMessage verify = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/verify-email",
            new { email, token });
        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);

        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/portal/v1/auth/login",
            new { email, password = "Password12345!" });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        AuthResult? auth = await login.Content.ReadFromJsonAsync<AuthResult>(JsonOptions);
        Assert.NotNull(auth);
        return auth;
    }

    private sealed class AuthResult
    {
        public string AccessToken { get; set; } = string.Empty;

        public Guid DefaultOrganizationId { get; set; }
    }

    private sealed class RegisterResult
    {
        public Guid InstallationId { get; set; }
    }
}
