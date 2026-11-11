using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>POST /api/v1/public/usage (anonymous, opt-in) and Admin › Usage aggregates.</summary>
[Collection(AdminApiTestCollection.Name)]
public sealed class AnonymousUsageApiTests
{
    private readonly AdminApiFactory _factory;

    public AnonymousUsageApiTests(AdminApiFactory factory) => _factory = factory;

    private static object Report(Guid id, string umbraco, params (string Id, string Version)[] packages) => new
    {
        anonymousId = id,
        umbracoVersion = umbraco,
        hubVersion = "1.0.0",
        environment = "Production",
        packages = packages.Select(p => new { id = p.Id, version = p.Version }).ToArray(),
    };

    [Fact]
    public async Task Reports_Are_Upserted_Per_Anonymous_Id_And_Aggregated_For_Operators()
    {
        HttpClient anonymous = _factory.CreateClient();
        string tag = "Pkg" + Guid.NewGuid().ToString("N")[..8];
        Guid a = Guid.NewGuid();
        Guid b = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/v1/public/usage", Report(a, "17.6.2", (tag, "1.0.0")))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/v1/public/usage", Report(a, "18.0.1", (tag, "1.1.0")))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await anonymous.PostAsJsonAsync("/api/v1/public/usage", Report(b, "18.0.1", (tag, "1.1.0")))).StatusCode);

        using (IServiceScope scope = _factory.Services.CreateScope())
        {
            EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
            AnonymousUsageReport row = await db.AnonymousUsageReports.AsNoTracking().SingleAsync(x => x.AnonymousId == a);
            Assert.Equal(2, row.ReportCount);
            Assert.Equal("18.0.1", row.UmbracoVersion);
            Assert.Contains("1.1.0", row.PackagesJson);
        }

        using HttpClient admin = await AdminClientAsync();
        using HttpResponseMessage summary = await admin.GetAsync("/api/admin/v1/usage?days=30");
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await summary.Content.ReadAsStringAsync());
        JsonElement root = doc.RootElement;
        Assert.True(root.GetProperty("activeSites").GetInt32() >= 2);
        JsonElement pkg = root.GetProperty("packages").EnumerateArray().Single(p => p.GetProperty("packageId").GetString() == tag);
        Assert.Equal(2, pkg.GetProperty("sites").GetInt32());
        JsonElement version = Assert.Single(pkg.GetProperty("versions").EnumerateArray());
        Assert.Equal("1.1.0", version.GetProperty("name").GetString());
        Assert.Equal(2, version.GetProperty("count").GetInt32());
        Assert.Contains(root.GetProperty("umbracoMajors").EnumerateArray(), m => m.GetProperty("name").GetString() == "18");
    }

    [Fact]
    public async Task Invalid_Report_Is_Rejected()
    {
        HttpClient anonymous = _factory.CreateClient();
        using HttpResponseMessage response = await anonymous.PostAsJsonAsync("/api/v1/public/usage", new
        {
            anonymousId = Guid.NewGuid(),
            packages = new[] { new { id = "https://acme.example/", version = "1.0.0" } },
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Summary_Is_For_Operators_Only()
    {
        HttpClient anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/admin/v1/usage")).StatusCode);
    }

    private async Task<HttpClient> AdminClientAsync()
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
