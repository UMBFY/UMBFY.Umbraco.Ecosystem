using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>POST /api/v1/public/support-reports: reports from websites that are not connected to UMBFY.</summary>
public sealed class PublicSupportReportApiTests : IClassFixture<EcosystemApiFactory>
{
    private readonly EcosystemApiFactory _factory;

    public PublicSupportReportApiTests(EcosystemApiFactory factory) => _factory = factory;

    private static object Report(Guid id, string? email = "editor@example.com") => new
    {
        clientSubmissionId = id,
        type = "Bug",
        title = "Hero video does not play",
        description = "The Hero video stays black on Safari 18.",
        severity = "High",
        packageId = "UMBFY.Umbraco.StarterKit",
        packageVersion = "0.103.0",
        umbracoVersion = "18.0.1",
        hubVersion = "1.0.0",
        installedPackages = new[] { "UMBFY.Umbraco.StarterKit@0.103.0" },
        contactEmail = email,
        diagnosticsIncluded = true,
        diagnosticsJson = "{\"connectionString\":\"Server=x;Password=secret\",\"os\":\"Linux\"}",
    };

    [Fact]
    public async Task Anonymous_Report_Is_Stored_Without_Installation_And_Is_Idempotent()
    {
        HttpClient client = _factory.CreateClient();
        Guid clientId = Guid.NewGuid();

        using HttpResponseMessage first = await client.PostAsJsonAsync("/api/v1/public/support-reports", Report(clientId));
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        Guid id = doc.RootElement.GetProperty("id").GetGuid();

        using HttpResponseMessage again = await client.PostAsJsonAsync("/api/v1/public/support-reports", Report(clientId));
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        using JsonDocument doc2 = JsonDocument.Parse(await again.Content.ReadAsStringAsync());
        Assert.Equal(id, doc2.RootElement.GetProperty("id").GetGuid());

        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        List<SupportSubmission> stored = await db.SupportSubmissions.AsNoTracking().Where(x => x.ClientSubmissionId == clientId).ToListAsync();
        SupportSubmission s = Assert.Single(stored);
        Assert.Null(s.InstallationId);
        Assert.Null(s.OrganizationId);
        Assert.Equal("UMBFY.Umbraco.StarterKit", s.PackageId);
        Assert.StartsWith("Source: public report", s.Description);
        Assert.Contains("Reply to: editor@example.com", s.Description);
        Assert.True(s.DiagnosticsIncluded);
        Assert.DoesNotContain("secret", s.DiagnosticsJson);
    }

    [Fact]
    public async Task Invalid_Report_Is_Rejected_And_Not_Stored()
    {
        HttpClient client = _factory.CreateClient();
        Guid clientId = Guid.NewGuid();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/public/support-reports", new
        {
            clientSubmissionId = clientId,
            type = "Bug",
            title = "x",
            description = "short",
            contactEmail = "not-an-email",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        Assert.False(await db.SupportSubmissions.AnyAsync(x => x.ClientSubmissionId == clientId));
    }

    [Fact]
    public async Task Connected_Support_Endpoint_Still_Requires_An_Installation()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage response = await client.PostAsJsonAsync("/api/v1/support/submissions", Report(Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
