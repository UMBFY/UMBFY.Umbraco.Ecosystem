using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.UsageStatistics;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Ecosystem.Tests;

/// <summary>Contract: the Hub's anonymous usage report is accepted by the platform and stored under its random id.</summary>
public sealed class HubUsageStatisticsContractTests : IClassFixture<HubEcosystemE2EFactory>
{
    private readonly HubEcosystemE2EFactory _factory;

    public HubUsageStatisticsContractTests(HubEcosystemE2EFactory factory) => _factory = factory;

    [Fact]
    public async Task Opted_In_Site_Report_Is_Stored_Anonymously()
    {
        MemoryStore store = new();
        UmbfyUsageStatisticsService service = new(
            store,
            new UmbfyPackageRegistry([new HubUmbfyPackage()]),
            Options.Create(new UmbfyHubUsageStatisticsOptions { Endpoint = "https://api.umbfy.test/" }),
            Options.Create(new UmbfyEcosystemOptions()),
            new TestServerClients(_factory),
            new Host(),
            NullLogger<UmbfyUsageStatisticsService>.Instance);

        service.SetEnabled(true, DateTimeOffset.UtcNow);
        Guid id = store.Load()!.AnonymousId!.Value;
        Assert.True(await service.SendIfDueAsync(DateTimeOffset.UtcNow));

        await using EcosystemDbContext db = new(
            new DbContextOptionsBuilder<EcosystemDbContext>().UseSqlite($"Data Source={_factory.DbPath}").Options);
        var row = await db.AnonymousUsageReports.AsNoTracking().SingleAsync(x => x.AnonymousId == id);
        Assert.Equal("Production", row.Environment);
        Assert.Contains(HubConstants.PackageId, row.PackagesJson);
        Assert.Equal(1, row.ReportCount);
    }

    private sealed class MemoryStore : IUmbfyUsageConsentStore
    {
        private string? _json;

        public UmbfyUsageConsent? Load() => _json is null ? null : JsonSerializer.Deserialize<UmbfyUsageConsent>(_json);

        public void Save(UmbfyUsageConsent consent) => _json = JsonSerializer.Serialize(consent);
    }

    private sealed class TestServerClients(HubEcosystemE2EFactory factory) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => factory.CreateClient();
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";

        public string ApplicationName { get; set; } = "contract";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
