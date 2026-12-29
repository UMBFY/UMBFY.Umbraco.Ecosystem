using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.Persistence;
using UMBFY.Umbraco.Hub.Services;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.Feedback;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Xunit;

namespace UMBFY.Umbraco.Hub.Ecosystem.Tests;

public sealed class HubEcosystemE2EFactory : WebApplicationFactory<Program>
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"umbfy-eco-e2e-{Guid.NewGuid():N}.db");

    public string DbPath => _dbPath;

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

public sealed class HubEcosystemE2ETests : IClassFixture<HubEcosystemE2EFactory>
{
    private readonly HubEcosystemE2EFactory _factory;

    public HubEcosystemE2ETests(HubEcosystemE2EFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task FreshSite_FirstConnect_RegistersAndGetsAConfirmationLink()
    {
        // No installation settings at all: what a site has right after installing the package.
        IOptions<UmbfyEcosystemOptions> options = Options.Create(new UmbfyEcosystemOptions { Enabled = true, BaseUrl = "https://ecosystem.test/" });
        var client = new HttpUmbfyEcosystemClient(_factory.CreateClient(), options, NullLogger<HttpUmbfyEcosystemClient>.Instance);
        var registrar = new UmbfyInstallationRegistrar(
            client,
            new UmbfyEcosystemInstallStore(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "ecosystem-install.json"), options),
            new UmbfyPackageRegistry([new HubUmbfyPackage()]),
            options,
            _factory.Services.GetRequiredService<Microsoft.Extensions.Hosting.IHostEnvironment>(),
            NullLogger<UmbfyInstallationRegistrar>.Instance);

        Assert.True(await registrar.EnsureRegisteredAsync());
        UmbfyActivationStartResult started = await client.StartActivationAsync(
            new UmbfyActivationStartRequest { DisplayName = "localhost", Domain = "localhost" });

        Assert.True(started.Succeeded, started.Message);
        Assert.Contains("/activation/", started.ActivationUrl);
        Assert.False((await client.GetActivationStatusAsync()).IsConnected);
    }

    [Fact]
    public async Task FeedbackService_HttpClient_Persists_Remote_And_Marks_Sent()
    {
        HttpClient apiClient = _factory.CreateClient();
        using HttpResponseMessage registerResponse = await apiClient.PostAsJsonAsync(
            "/api/v1/installations/register",
            new
            {
                organizationName = "E2E Org",
                umbracoVersion = "18.1.1",
                hubVersion = "0.1.0",
                environment = "Development",
                packages = new[] { new { packageId = HubConstants.PackageId, version = "0.1.0" } },
            });
        registerResponse.EnsureSuccessStatusCode();
        RegisterDto registration = (await registerResponse.Content.ReadFromJsonAsync<RegisterDto>(
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }))!;

        string tempRoot = Path.Combine(Path.GetTempPath(), $"umbfy-hub-e2e-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempRoot);
        string feedbackFile = Path.Combine(tempRoot, "feedback.json");

        var options = Options.Create(new UmbfyEcosystemOptions
        {
            Enabled = true,
            BaseUrl = apiClient.BaseAddress!.ToString(),
            TimeoutSeconds = 30,
            InstallationId = registration.InstallationId,
            InstallationKey = registration.InstallationKey,
            Credential = registration.Credential,
            OrganizationId = registration.OrganizationId,
        });

        var httpClient = _factory.CreateClient();
        var ecosystemClient = new HttpUmbfyEcosystemClient(
            httpClient,
            options,
            NullLogger<HttpUmbfyEcosystemClient>.Instance);

        var registry = new UmbfyPackageRegistry([new HubUmbfyPackage()]);
        var store = new JsonFileUmbfyFeedbackStore(feedbackFile);
        var diagnostics = new UmbfyDiagnosticsAggregator(
            Array.Empty<UMBFY.Umbraco.Shared.Diagnostics.IUmbfyPackageDiagnosticsProvider>(),
            registry,
            NullLogger<UmbfyDiagnosticsAggregator>.Instance);

        // Remote Enabled with https required for IsEnabled; bypass by constructing Http client directly
        // and feeding FeedbackService a wrapper options that reports Enabled for status Queued path.
        // FeedbackService uses IsEnabled(BaseUrl https). For TestServer use a custom options flag workaround:
        // set BaseUrl to https://example.test but keep HttpClient BaseAddress on TestServer.
        var queuedOptions = Options.Create(new UmbfyEcosystemOptions
        {
            Enabled = true,
            BaseUrl = "https://ecosystem.test",
            InstallationId = registration.InstallationId,
            InstallationKey = registration.InstallationKey,
            Credential = registration.Credential,
            OrganizationId = registration.OrganizationId,
        });

        var feedbackService = new UmbfyFeedbackService(
            store,
            registry,
            diagnostics,
            ecosystemClient,
            queuedOptions,
            NullLogger<UmbfyFeedbackService>.Instance,
            new EmptyServiceProvider());

        UmbfyFeedbackSubmitResult result = await feedbackService.SubmitAsync(new UmbfyFeedbackSubmitRequest
        {
            Type = UmbfyFeedbackType.Bug,
            PackageId = HubConstants.PackageId,
            Title = "E2E bug",
            Description = "End-to-end remote sync",
            StepsToReproduce = "1. Submit feedback\n2. Observe remote id",
            Severity = UmbfyFeedbackSeverity.Medium,
            LocalUserKey = "user-1",
        });

        Assert.True(result.IsValid, string.Join("; ", result.Errors));
        Assert.NotNull(result.Submission);
        Assert.Equal(UmbfyFeedbackStatus.Sent, result.Submission.Status);
        Assert.NotNull(result.Submission.RemoteSubmissionId);
        Assert.Equal(UmbfySubmissionMode.RemoteSubmitted, result.EcosystemResult!.Mode);

        await using var db = new EcosystemDbContext(
            new DbContextOptionsBuilder<EcosystemDbContext>()
                .UseSqlite($"Data Source={_factory.DbPath}")
                .Options);
        var remote = await db.SupportSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == result.Submission.RemoteSubmissionId);
        Assert.NotNull(remote);
        Assert.Equal(result.Submission.Id, remote.ClientSubmissionId);
        Assert.Equal(registration.InstallationId, remote.InstallationId);

        // Local-only mode still works when remote disabled.
        var localService = new UmbfyFeedbackService(
            store,
            registry,
            diagnostics,
            new LocalUmbfyEcosystemClient(),
            Options.Create(new UmbfyEcosystemOptions { Enabled = false }),
            NullLogger<UmbfyFeedbackService>.Instance,
            new EmptyServiceProvider());

        UmbfyFeedbackSubmitResult local = await localService.SubmitAsync(new UmbfyFeedbackSubmitRequest
        {
            Type = UmbfyFeedbackType.GeneralFeedback,
            Title = "Local only",
            Description = "No remote",
            LocalUserKey = "user-1",
        });
        Assert.True(local.IsValid);
        Assert.Equal(UmbfyFeedbackStatus.SubmittedLocally, local.Submission!.Status);
        Assert.Equal(UmbfySubmissionMode.LocalOnly, local.EcosystemResult!.Mode);
    }

    private sealed class RegisterDto
    {
        public Guid InstallationId { get; set; }

        public Guid InstallationKey { get; set; }

        public string Credential { get; set; } = string.Empty;

        public Guid OrganizationId { get; set; }
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }
}
