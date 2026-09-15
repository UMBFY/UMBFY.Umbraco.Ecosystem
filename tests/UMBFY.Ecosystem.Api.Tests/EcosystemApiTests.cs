using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

public sealed class EcosystemApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"umbfy-eco-api-{Guid.NewGuid():N}.db");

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

public sealed class EcosystemApiTests : IClassFixture<EcosystemApiFactory>
{
    private readonly EcosystemApiFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public EcosystemApiTests(EcosystemApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Register_Heartbeat_Support_Rating_And_Auth_Guards()
    {
        HttpClient client = _factory.CreateClient();

        using HttpResponseMessage registerResponse = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "ApiTest Org",
                umbracoVersion = "18.1.1",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = "UMBFY.Umbraco.Hub", version = "0.1.0" } },
            });
        Assert.Equal(HttpStatusCode.OK, registerResponse.StatusCode);
        RegisterDto? registration = await registerResponse.Content.ReadFromJsonAsync<RegisterDto>(JsonOptions);
        Assert.NotNull(registration);
        Assert.NotEqual(Guid.Empty, registration.InstallationId);
        Assert.False(string.IsNullOrWhiteSpace(registration.Credential));

        using var authed = _factory.CreateClient();
        authed.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", registration.InstallationKey.ToString("D"));
        authed.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", registration.Credential);

        using HttpResponseMessage heartbeat = await authed.PostAsJsonAsync(
            $"/api/v1/installations/{registration.InstallationId}/heartbeat",
            new
            {
                umbracoVersion = "18.1.1",
                hubVersion = "0.1.0",
                packages = new[] { new { packageId = "UMBFY.Umbraco.Hub", version = "0.1.1" } },
            });
        Assert.Equal(HttpStatusCode.NoContent, heartbeat.StatusCode);

        Guid clientSubmissionId = Guid.NewGuid();
        using HttpResponseMessage support1 = await authed.PostAsJsonAsync(
            "/api/v1/support/submissions",
            new
            {
                clientSubmissionId,
                type = "Bug",
                title = "Broken thing",
                description = "Details here",
                diagnosticsIncluded = false,
            });
        Assert.Equal(HttpStatusCode.OK, support1.StatusCode);
        SupportDto? created = await support1.Content.ReadFromJsonAsync<SupportDto>(JsonOptions);
        Assert.NotNull(created);

        using HttpResponseMessage support2 = await authed.PostAsJsonAsync(
            "/api/v1/support/submissions",
            new
            {
                clientSubmissionId,
                type = "Bug",
                title = "Broken thing again",
                description = "Should be idempotent",
            });
        SupportDto? duplicate = await support2.Content.ReadFromJsonAsync<SupportDto>(JsonOptions);
        Assert.NotNull(duplicate);
        Assert.Equal(created.Id, duplicate.Id);

        using HttpResponseMessage rating = await authed.PutAsJsonAsync(
            "/api/v1/ratings/UMBFY.Umbraco.Hub",
            new { userKeyHash = "abc123", score = 5, comment = "Great" });
        Assert.Equal(HttpStatusCode.OK, rating.StatusCode);

        using HttpResponseMessage denied = await client.PostAsJsonAsync(
            $"/api/v1/installations/{registration.InstallationId}/heartbeat",
            new { hubVersion = "0.1.0" });
        Assert.Equal(HttpStatusCode.Unauthorized, denied.StatusCode);

        using HttpResponseMessage registerB = await client.PostAsJsonAsync(
            "/api/v1/installations/register",
            new { organizationName = "Other", hubVersion = "0.1.0" });
        RegisterDto? other = await registerB.Content.ReadFromJsonAsync<RegisterDto>(JsonOptions);
        Assert.NotNull(other);

        using var otherClient = _factory.CreateClient();
        otherClient.DefaultRequestHeaders.Add("X-UMBFY-Installation-Key", other.InstallationKey.ToString("D"));
        otherClient.DefaultRequestHeaders.Add("X-UMBFY-Installation-Credential", other.Credential);

        using HttpResponseMessage cross = await otherClient.GetAsync($"/api/v1/support/submissions/{created.Id}");
        Assert.Equal(HttpStatusCode.Forbidden, cross.StatusCode);

        using HttpResponseMessage admin = await client.GetAsync("/api/admin/v1/dashboard");
        Assert.Equal(HttpStatusCode.Unauthorized, admin.StatusCode);

        using HttpResponseMessage aggregate = await authed.GetAsync("/api/v1/ratings/UMBFY.Umbraco.Hub/aggregate");
        Assert.Equal(HttpStatusCode.OK, aggregate.StatusCode);
        using JsonDocument aggregateDoc = JsonDocument.Parse(await aggregate.Content.ReadAsStringAsync());
        Assert.True(aggregateDoc.RootElement.GetProperty("count").GetInt32() >= 1);
        Assert.Equal(1, aggregateDoc.RootElement.GetProperty("distribution").GetProperty("score5").GetInt32());

        using HttpResponseMessage live = await client.GetAsync("/health/live");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        using HttpResponseMessage ready = await client.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);
    }

    private sealed class RegisterDto
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string Credential { get; set; } = string.Empty;

        public Guid OrganizationId { get; set; }
    }

    private sealed class SupportDto
    {
        public Guid Id { get; set; }
    }
}
