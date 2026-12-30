using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.Ecosystem;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using UMBFY.Umbraco.Shared.Ratings;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

public sealed class UmbfyEcosystemDefaultsTests
{
    [Fact]
    public void FreshInstall_CanConnect_ButIsNotConnected()
    {
        UmbfyEcosystemOptions options = Read();

        Assert.Equal("https://api.umbfy.com/", options.BaseUrl);
        Assert.Equal("https://portal.umbfy.com/", options.PublicPortalBaseUrl);
        Assert.True(HttpUmbfyEcosystemClient.IsEnabled(options));
        Assert.False(HttpUmbfyEcosystemClient.IsConnected(options));
    }

    [Fact]
    public void EnabledFalse_StillTurnsTheLinkOff()
    {
        UmbfyEcosystemOptions options = Read(("Enabled", "false"));

        Assert.False(HttpUmbfyEcosystemClient.IsEnabled(options));
        Assert.Null(options.PublicPortalBaseUrl);
    }

    [Fact]
    public void AnotherApi_NeverGetsTheLivePortal()
    {
        UmbfyEcosystemOptions options = Read(("BaseUrl", "https://api.staging.test/"));

        Assert.Equal("https://api.staging.test/", options.BaseUrl);
        Assert.Null(options.PublicPortalBaseUrl);
        Assert.Equal(
            "https://portal.staging.test/",
            Read(("BaseUrl", "https://api.staging.test/"), ("PublicPortalBaseUrl", "https://portal.staging.test/")).PublicPortalBaseUrl);
    }

    [Fact]
    public void TheOldAppsettings_KeepWorking_AndEmptyValuesMeanTheDefault()
    {
        Assert.Equal("https://portal.umbfy.com/", Read(("Enabled", "true"), ("BaseUrl", "https://api.umbfy.com")).PublicPortalBaseUrl);
        Assert.Equal("https://api.umbfy.com/", Read(("BaseUrl", "")).BaseUrl);
        Assert.Equal(30, Read(("LicenseCacheMinutes", "30")).LicenseCacheMinutes);
    }

    [Fact]
    public async Task StartUp_AndUnconnectedUse_SendNothing()
    {
        RecordingHandler http = new();
        IOptions<UmbfyEcosystemOptions> options = Options.Create(Read());
        using HttpClient httpClient = new(http);
        HttpUmbfyEcosystemClient client = new(httpClient, options, NullLogger<HttpUmbfyEcosystemClient>.Instance);
        await using ServiceProvider services = new ServiceCollection()
            .AddSingleton(options)
            .AddSingleton<IUmbfyEcosystemClient>(client)
            .AddSingleton<IUmbfyPackageRegistry>(new UmbfyPackageRegistry([new HubUmbfyPackage()]))
            .AddSingleton(new UmbfyEcosystemInstallStore(
                Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "ecosystem-install.json"), options))
            .BuildServiceProvider();

        using UmbfyEcosystemRegistrationHostedService startUp = new(services, NullLogger<UmbfyEcosystemRegistrationHostedService>.Instance);
        await startUp.StartAsync(CancellationToken.None);
        await startUp.ExecuteTask!;

        Assert.Empty(await client.GetInstallationLicensesAsync());
        Assert.False((await client.GetInstallationUpdatesAsync()).UpdateStatusAvailable);
        Assert.False((await client.GetActivationStatusAsync()).IsConnected);
        UmbfySubmissionResult rating = await client.SubmitRatingAsync(new UmbfyPackageRating
        {
            PackageId = "UMBFY.Umbraco.Hub",
            LocalUserKey = "u",
            Stars = 5,
            CreatedUtc = DateTimeOffset.UtcNow,
        });
        Assert.Equal(UmbfySubmissionMode.LocalOnly, rating.Mode);
        Assert.Equal(0, http.Calls);
    }

    private static UmbfyEcosystemOptions Read(params (string Key, string Value)[] settings)
    {
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(s => new KeyValuePair<string, string?>($"UMBFY:Ecosystem:{s.Key}", s.Value)))
            .Build();
        UmbfyEcosystemOptions options = new();
        UmbfyEcosystemDefaults.Apply(options, configuration.GetSection(UmbfyEcosystemOptions.SectionName));
        return options;
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK));
        }
    }
}
