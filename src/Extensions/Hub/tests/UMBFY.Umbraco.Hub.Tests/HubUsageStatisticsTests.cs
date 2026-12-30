using System.Net;
using System.Text.Json;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Hub.UsageStatistics;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Sync;
using Xunit;

namespace UMBFY.Umbraco.Hub.Tests;

/// <summary>"Share anonymous usage statistics": off until chosen, weekly, one server, no identifying data.</summary>
public sealed class HubUsageStatisticsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Off_ByDefault_AndNothingIsDue()
    {
        (UmbfyUsageStatisticsService service, MemoryStore store, _) = Create();
        UmbfyUsageStatus status = service.GetStatus();
        Assert.False(status.Decided);
        Assert.False(status.Enabled);
        Assert.False(UmbfyUsageStatisticsService.IsDue(store.Load(), Now, 7));
    }

    [Fact]
    public void TurningOn_MakesAnId_TurningOff_ForgetsIt_AndOnAgain_MakesANewOne()
    {
        (UmbfyUsageStatisticsService service, MemoryStore store, _) = Create();
        service.SetEnabled(true, Now);
        Guid first = store.Load()!.AnonymousId!.Value;
        service.SetEnabled(false, Now);
        Assert.Null(store.Load()!.AnonymousId);
        Assert.True(service.GetStatus().Decided);
        service.SetEnabled(true, Now);
        Assert.NotEqual(first, store.Load()!.AnonymousId);
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(6, false)]
    [InlineData(7, true)]
    public void Due_AfterTheInterval(int? daysSinceLastSent, bool due)
    {
        UmbfyUsageConsent consent = new()
        {
            Enabled = true,
            AnonymousId = Guid.NewGuid(),
            LastSentUtc = daysSinceLastSent is { } d ? Now.AddDays(-d) : null,
        };
        Assert.Equal(due, UmbfyUsageStatisticsService.IsDue(consent, Now, 7));
    }

    [Fact]
    public async Task Sends_WhenOnAndDue_ThenWaitsAWeek()
    {
        (UmbfyUsageStatisticsService service, MemoryStore store, RecordingHandler http) = Create();
        service.SetEnabled(true, Now);

        Assert.True(await service.SendIfDueAsync(Now));
        Assert.Equal(1, http.Calls);
        Assert.Equal("https://api.umbfy.test/api/v1/public/usage", http.LastUri);
        Assert.Equal(Now, store.Load()!.LastSentUtc);

        Assert.False(await service.SendIfDueAsync(Now.AddDays(1)));
        Assert.Equal(1, http.Calls);
    }

    [Fact]
    public async Task NeverSends_WhenOff_NotAllowed_OrConnected()
    {
        (UmbfyUsageStatisticsService off, _, RecordingHandler offHttp) = Create();
        Assert.False(await off.SendIfDueAsync(Now));

        (UmbfyUsageStatisticsService notAllowed, _, RecordingHandler naHttp) = Create(new UmbfyHubUsageStatisticsOptions { Allowed = false, Endpoint = "https://api.umbfy.test/" });
        notAllowed.SetEnabled(true, Now);
        Assert.False(await notAllowed.SendIfDueAsync(Now));

        (UmbfyUsageStatisticsService connected, _, RecordingHandler cHttp) = Create(ecosystem: new UmbfyEcosystemOptions { Enabled = true, BaseUrl = "https://eco.test/", InstallationKey = Guid.NewGuid(), Credential = "c" });
        connected.SetEnabled(true, Now);
        Assert.False(await connected.SendIfDueAsync(Now));

        Assert.Equal(0, offHttp.Calls + naHttp.Calls + cHttp.Calls);
    }

    [Fact]
    public async Task StillSends_WhenTheSiteCouldConnectButHasNot()
    {
        (UmbfyUsageStatisticsService service, _, RecordingHandler http) = Create(ecosystem: new UmbfyEcosystemOptions { Enabled = true, BaseUrl = "https://eco.test/" });
        service.SetEnabled(true, Now);
        Assert.True(await service.SendIfDueAsync(Now));
        Assert.Equal(1, http.Calls);
    }

    [Fact]
    public async Task Rejected_OrUnreachable_DoesNotMarkSent()
    {
        (UmbfyUsageStatisticsService service, MemoryStore store, RecordingHandler http) = Create();
        http.Status = HttpStatusCode.TooManyRequests;
        service.SetEnabled(true, Now);
        Assert.False(await service.SendIfDueAsync(Now));
        Assert.Null(store.Load()!.LastSentUtc);

        http.Throw = true;
        Assert.False(await service.SendIfDueAsync(Now));
    }

    [Fact]
    public void Body_HasOnlyVersionsAndPackages()
    {
        (UmbfyUsageStatisticsService service, _, _) = Create();
        using JsonDocument doc = JsonDocument.Parse(JsonSerializer.Serialize(service.BuildBody(Guid.NewGuid())));
        Assert.Equal(
            ["anonymousId", "environment", "hubVersion", "packages", "umbracoVersion"],
            doc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal));
        Assert.Equal("Production", doc.RootElement.GetProperty("environment").GetString());
        Assert.Contains(doc.RootElement.GetProperty("packages").EnumerateArray(), p => p.GetProperty("id").GetString() == HubConstants.PackageId);
    }

    [Theory]
    [InlineData(ServerRole.Single, true)]
    [InlineData(ServerRole.SchedulingPublisher, true)]
    [InlineData(ServerRole.Subscriber, false)]
    [InlineData(ServerRole.Unknown, false)]
    public void Sends_FromOneServerOnly(ServerRole role, bool runs) =>
        Assert.Equal(runs, UmbfyUsageStatisticsHostedService.ShouldRun(role));

    [Theory]
    [InlineData("Production", "Production")]
    [InlineData("staging", "Staging")]
    [InlineData("QA-Box-17", "Unknown")]
    public void Environment_IsNeverFreeText(string name, string expected) =>
        Assert.Equal(expected, UmbfyUsageStatisticsService.NormalizeEnvironment(name));

    private static (UmbfyUsageStatisticsService Service, MemoryStore Store, RecordingHandler Http) Create(
        UmbfyHubUsageStatisticsOptions? options = null,
        UmbfyEcosystemOptions? ecosystem = null)
    {
        MemoryStore store = new();
        RecordingHandler http = new();
        UmbfyUsageStatisticsService service = new(
            store,
            new UmbfyPackageRegistry([new HubUmbfyPackage()]),
            Options.Create(options ?? new UmbfyHubUsageStatisticsOptions { Endpoint = "https://api.umbfy.test/" }),
            Options.Create(ecosystem ?? new UmbfyEcosystemOptions()),
            new Clients(http),
            new Host(),
            NullLogger<UmbfyUsageStatisticsService>.Instance);
        return (service, store, http);
    }

    private sealed class MemoryStore : IUmbfyUsageConsentStore
    {
        private string? _json;

        public UmbfyUsageConsent? Load() => _json is null ? null : JsonSerializer.Deserialize<UmbfyUsageConsent>(_json);

        public void Save(UmbfyUsageConsent consent) => _json = JsonSerializer.Serialize(consent);
    }

    private sealed class RecordingHandler : HttpMessageHandler
    {
        public int Calls { get; private set; }

        public string? LastUri { get; private set; }

        public HttpStatusCode Status { get; set; } = HttpStatusCode.NoContent;

        public bool Throw { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            LastUri = request.RequestUri?.ToString();
            if (Throw)
            {
                throw new HttpRequestException("unreachable");
            }

            return Task.FromResult(new HttpResponseMessage(Status));
        }
    }

    private sealed class Clients(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class Host : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";

        public string ApplicationName { get; set; } = "test";

        public string ContentRootPath { get; set; } = Path.GetTempPath();

        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
