using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Umbraco.Hub.Configuration;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;
using HubEcosystem = UMBFY.Umbraco.Hub.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem.Tests;

/// <summary>
/// Contract: a report from a website that is not connected, ticked "Also send this report to UMBFY", reaches the
/// platform's public endpoint exactly as the Hub sends it, and lands in Admin › Support without an installation.
/// </summary>
public sealed class HubPublicReportContractTests : IClassFixture<HubEcosystemE2EFactory>
{
    private readonly HubEcosystemE2EFactory _factory;

    public HubPublicReportContractTests(HubEcosystemE2EFactory factory) => _factory = factory;

    [Fact]
    public async Task Unconnected_Site_Report_Reaches_Platform_Without_Installation()
    {
        string root = Path.Combine(Path.GetTempPath(), "umbfy-public-contract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        UmbfyPackageRegistry registry = new([new HubUmbfyPackage()]);
        JsonFileUmbfyFeedbackStore store = new(Path.Combine(root, "feedback.json"));
        UmbfyDiagnosticsAggregator diagnostics = new(
            Array.Empty<UMBFY.Umbraco.Shared.Diagnostics.IUmbfyPackageDiagnosticsProvider>(),
            registry,
            NullLogger<UmbfyDiagnosticsAggregator>.Instance);
        HubEcosystem.UmbfyPublicReportClient publicClient = new(
            new TestServerClients(_factory),
            Options.Create(new UmbfyHubPublicReportOptions { Endpoint = "https://api.umbfy.test/" }),
            NullLogger<HubEcosystem.UmbfyPublicReportClient>.Instance);
        UmbfyFeedbackService service = new(
            store,
            registry,
            diagnostics,
            new HubEcosystem.LocalUmbfyEcosystemClient(),
            Options.Create(new UmbfyEcosystemOptions { Enabled = false }),
            NullLogger<UmbfyFeedbackService>.Instance,
            new NoServices(),
            publicClient);

        Assert.True(service.CanSendPublicReport);
        UmbfyFeedbackSubmitResult result = await service.SubmitAsync(new UmbfyFeedbackSubmitRequest
        {
            Type = UmbfyFeedbackType.Bug,
            PackageId = HubConstants.PackageId,
            Title = "Public contract bug",
            Description = "Sent from a site that is not connected.",
            StepsToReproduce = "1. Open UMBFY\n2. Submit",
            Severity = UmbfyFeedbackSeverity.Medium,
            LocalUserKey = "user-1",
            SendToUmbfy = true,
            ContactEmail = "editor@example.com",
        });

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.Equal(UmbfySubmissionMode.RemoteSubmitted, result.EcosystemResult!.Mode);
        Assert.Equal(UmbfyFeedbackStatus.Sent, result.Submission!.Status);

        await using EcosystemDbContext db = new(
            new DbContextOptionsBuilder<EcosystemDbContext>().UseSqlite($"Data Source={_factory.DbPath}").Options);
        var remote = await db.SupportSubmissions.AsNoTracking().SingleAsync(x => x.ClientSubmissionId == result.Submission.Id);
        Assert.Null(remote.InstallationId);
        Assert.Null(remote.OrganizationId);
        Assert.Equal(HubConstants.PackageId, remote.PackageId);
        Assert.Equal(result.Submission.RemoteSubmissionId, remote.Id);
        Assert.Contains("Reply to: editor@example.com", remote.Description);
        Assert.Contains("Steps: 1. Open UMBFY", remote.Description);
    }

    private sealed class TestServerClients(HubEcosystemE2EFactory factory) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => factory.CreateClient();
    }

    private sealed class NoServices : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
