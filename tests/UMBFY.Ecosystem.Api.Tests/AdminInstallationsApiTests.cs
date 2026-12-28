using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Ecosystem.Infrastructure.Seeding;
using Xunit;

namespace UMBFY.Ecosystem.Api.Tests;

/// <summary>Admin › Installations: licence state per website, licence and package filters.</summary>
[Collection(AdminApiTestCollection.Name)]
public sealed class AdminInstallationsApiTests
{
    private readonly AdminApiFactory _factory;

    public AdminInstallationsApiTests(AdminApiFactory factory) => _factory = factory;

    [Fact]
    public async Task List_Shows_Licence_State_And_Filters_By_Licence_And_Package()
    {
        string tag = $"lic{Guid.NewGuid():N}"[..14];
        (Guid licensed, Guid trial, Guid expired, Guid none) = await SeedAsync(tag);
        using HttpClient admin = await AdminClientAsync();

        Dictionary<Guid, JsonElement> all = await ListAsync(admin, $"query={tag}");
        Assert.Equal(4, all.Count);
        Assert.Equal("Licensed", all[licensed].GetProperty("licenseState").GetString());
        Assert.Equal("Trial", all[trial].GetProperty("licenseState").GetString());
        Assert.Equal("Expired", all[expired].GetProperty("licenseState").GetString());
        Assert.Equal("None", all[none].GetProperty("licenseState").GetString());
        Assert.Equal(
            ["UMBFY.Umbraco.StarterKit"],
            all[licensed].GetProperty("licensedPackageIds").EnumerateArray().Select(x => x.GetString()!).ToArray());
        Assert.Contains(
            all[licensed].GetProperty("packages").EnumerateArray(),
            p => p.GetProperty("packageId").GetString() == "UMBFY.Umbraco.StarterKit" && p.GetProperty("version").GetString() == "0.103.0");

        Assert.Equal([licensed], (await ListAsync(admin, $"query={tag}&license=Licensed")).Keys);
        Assert.Equal([none], (await ListAsync(admin, $"query={tag}&license=none")).Keys);
        Assert.Equal(
            new[] { expired, none }.OrderBy(x => x),
            (await ListAsync(admin, $"query={tag}&license=Unlicensed")).Keys.OrderBy(x => x));

        // Which websites run the Starter Kit, and which of those have no usable licence.
        Assert.Equal(
            new[] { licensed, expired, none }.OrderBy(x => x),
            (await ListAsync(admin, $"query={tag}&packageId=umbfy.umbraco.starterkit")).Keys.OrderBy(x => x));
        Assert.Equal(
            new[] { expired, none }.OrderBy(x => x),
            (await ListAsync(admin, $"query={tag}&packageId=UMBFY.Umbraco.StarterKit&license=Unlicensed")).Keys.OrderBy(x => x));

        using HttpResponseMessage detail = await admin.GetAsync($"/api/admin/v1/installations/{trial:D}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await detail.Content.ReadAsStringAsync());
        Assert.Equal("Trial", doc.RootElement.GetProperty("summary").GetProperty("licenseState").GetString());
    }

    [Fact]
    public async Task List_Requires_An_Operator()
    {
        using HttpClient anonymous = _factory.CreateClient();
        using HttpResponseMessage response = await anonymous.GetAsync("/api/admin/v1/installations?license=None");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<(Guid Licensed, Guid Trial, Guid Expired, Guid None)> SeedAsync(string tag)
    {
        using IServiceScope scope = _factory.Services.CreateScope();
        EcosystemDbContext db = scope.ServiceProvider.GetRequiredService<EcosystemDbContext>();
        DateTimeOffset now = DateTimeOffset.UtcNow;

        Organization paying = new() { Id = Guid.NewGuid(), Name = $"{tag} Paying" };
        Organization free = new() { Id = Guid.NewGuid(), Name = $"{tag} Free" };
        Product product = new() { Id = Guid.NewGuid(), Sku = $"{tag}-sku", Code = $"{tag}-code", Name = $"{tag} Starter Kit" };
        db.AddRange(paying, free, product);

        Installation Make(Organization org, string name, params (string Id, string Version)[] packages)
        {
            Installation i = new()
            {
                Id = Guid.NewGuid(),
                OrganizationId = org.Id,
                InstallationKey = Guid.NewGuid(),
                DisplayName = $"{tag} {name}",
                Domain = $"{name}.{tag}.example",
                Environment = InstallationEnvironment.Production,
                CredentialHash = "x",
                CredentialSalt = "y",
                CreatedUtc = now,
                LastSeenUtc = now,
            };
            foreach ((string id, string version) in packages)
            {
                i.Packages.Add(new InstallationPackage { InstallationId = i.Id, PackageId = id, Version = version, FirstSeenUtc = now, LastSeenUtc = now });
            }

            db.Add(i);
            return i;
        }

        Installation licensed = Make(paying, "licensed", ("UMBFY.Umbraco.StarterKit", "0.103.0"), ("UMBFY.Umbraco.Hub", "1.0.0"));
        Installation trial = Make(paying, "trial", ("UMBFY.Umbraco.MediaOrder", "2.0.0"));
        Installation expired = Make(free, "expired", ("UMBFY.Umbraco.StarterKit", "0.102.0"));
        Installation none = Make(free, "none", ("UMBFY.Umbraco.StarterKit", "0.103.0"));

        db.AddRange(
            new License { Id = Guid.NewGuid(), OrganizationId = paying.Id, ProductId = product.Id, InstallationId = licensed.Id, PackageId = "UMBFY.Umbraco.StarterKit", Status = LicenseStatus.Active, ValidToUtc = now.AddYears(1), CreatedUtc = now, UpdatedUtc = now },
            new License { Id = Guid.NewGuid(), OrganizationId = paying.Id, ProductId = product.Id, InstallationId = trial.Id, PackageId = "UMBFY.Umbraco.MediaOrder", Status = LicenseStatus.Trial, ValidToUtc = now.AddDays(14), CreatedUtc = now, UpdatedUtc = now },
            new License { Id = Guid.NewGuid(), OrganizationId = free.Id, ProductId = product.Id, InstallationId = expired.Id, PackageId = "UMBFY.Umbraco.StarterKit", Status = LicenseStatus.Active, ValidToUtc = now.AddDays(-3), CreatedUtc = now, UpdatedUtc = now });
        await db.SaveChangesAsync();
        return (licensed.Id, trial.Id, expired.Id, none.Id);
    }

    private static async Task<Dictionary<Guid, JsonElement>> ListAsync(HttpClient admin, string query)
    {
        using HttpResponseMessage response = await admin.GetAsync($"/api/admin/v1/installations?take=100&{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return doc.RootElement.GetProperty("items").EnumerateArray()
            .ToDictionary(x => x.GetProperty("id").GetGuid(), x => x.Clone());
    }

    private async Task<HttpClient> AdminClientAsync()
    {
        HttpClient client = _factory.CreateClient();
        using HttpResponseMessage login = await client.PostAsJsonAsync(
            "/api/admin/v1/auth/login",
            new { email = AdminOperatorSeeder.DemoEmail, password = AdminOperatorSeeder.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using JsonDocument doc = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        string token = doc.RootElement.GetProperty("accessToken").GetString()!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
