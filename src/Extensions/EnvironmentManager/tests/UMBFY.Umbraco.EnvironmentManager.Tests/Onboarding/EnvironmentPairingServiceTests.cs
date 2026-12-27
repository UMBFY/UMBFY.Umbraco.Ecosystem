using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Credentials;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Onboarding;

public sealed class EnvironmentPairingServiceTests
{
    private const string ManagingIdentity = "ACME-LOCAL";

    [Fact]
    public async Task Issue_Embeds_Identity_Endpoint_And_A_Usable_Key()
    {
        Harness harness = Harness.Create();

        PairingIssueResult issued = await harness.Service.IssueAsync(
            new PairingIssueRequest(new Uri("https://staging.example.com/umbraco")),
            "tester");

        PairingCodeDecodeResult decoded = PairingCode.TryDecode(issued.Code, DateTimeOffset.UtcNow);
        Assert.True(decoded.IsValid);
        Assert.Equal(ManagingIdentity, decoded.Payload!.Identity);
        Assert.Equal("https://staging.example.com", decoded.Payload.BaseUrl);
        Assert.False(string.IsNullOrWhiteSpace(decoded.Payload.ApiKey));
        Assert.True(issued.ExpiresUtc > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Issue_Reuses_The_Existing_Inbound_Key_So_Paired_Sites_Keep_Working()
    {
        Harness harness = Harness.Create();

        PairingIssueResult first = await harness.Service.IssueAsync(
            new PairingIssueRequest(new Uri("https://staging.example.com")),
            "tester");
        PairingIssueResult second = await harness.Service.IssueAsync(
            new PairingIssueRequest(new Uri("https://staging.example.com")),
            "tester");

        string firstKey = PairingCode.TryDecode(first.Code, DateTimeOffset.UtcNow).Payload!.ApiKey;
        string secondKey = PairingCode.TryDecode(second.Code, DateTimeOffset.UtcNow).Payload!.ApiKey;
        Assert.Equal(firstKey, secondKey);
        Assert.Contains(second.Warnings, w => w.Contains("existing inbound key", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Issue_HandsOutAKeyThatOnlyReads_UnlessDeploymentsAreAskedFor()
    {
        Harness harness = Harness.Create();
        var baseUrl = new Uri("https://staging.example.com");

        PairingIssueResult read = await harness.Service.IssueAsync(new PairingIssueRequest(baseUrl), "tester");
        Assert.Empty(harness.Settings.Saved);

        PairingIssueResult deploy = await harness.Service.IssueAsync(
            new PairingIssueRequest(baseUrl, AllowDeployments: true),
            "tester");

        Assert.NotEqual(KeyIn(read), KeyIn(deploy));
        Assert.True(Assert.Single(harness.Settings.Saved).AllowInboundDeployments);
        Assert.Contains(deploy.Warnings, w => w.Contains("accepts deployments", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Issue_RefusesADeployCode_WhenConfigurationKeepsDeploymentsOff()
    {
        Harness harness = Harness.Create(settingsError: "pinned in configuration");

        InvalidOperationException refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            harness.Service.IssueAsync(
                new PairingIssueRequest(new Uri("https://staging.example.com"), AllowDeployments: true),
                "tester"));

        Assert.Equal("pinned in configuration", refused.Message);
    }

    private static string KeyIn(PairingIssueResult issued) =>
        PairingCode.TryDecode(issued.Code, DateTimeOffset.UtcNow).Payload!.ApiKey;

    [Fact]
    public async Task Issue_Warns_About_Plain_Http_And_Loopback_Urls()
    {
        Harness harness = Harness.Create();

        PairingIssueResult issued = await harness.Service.IssueAsync(
            new PairingIssueRequest(new Uri("http://localhost:44300")),
            "tester");

        Assert.Contains(issued.Warnings, w => w.Contains("plain-HTTP", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(issued.Warnings, w => w.Contains("loopback", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Redeem_Registers_The_Peer_And_Proves_The_Connection()
    {
        Harness harness = Harness.Create();
        string code = Code(identity: "ACME-STAGING", type: "Staging");

        PairingRedeemResult result = await harness.Service.RedeemAsync(new PairingRedeemRequest(code), "tester");

        Assert.True(result.Succeeded);
        ManagedEnvironment environment = result.Environment!;
        Assert.Equal(EnvironmentType.Staging, environment.Type);
        Assert.Equal("ACME-STAGING", environment.Connection.ExpectedRemoteIdentity);
        Assert.Equal(new Uri("https://staging.example.com"), environment.Endpoint);
        Assert.Equal(AuthenticationType.ApiKey, environment.Connection.AuthenticationType);
        Assert.Equal(ConnectionStatus.Healthy, result.Probe!.Status);
        Assert.False(result.ReplacedExisting);
    }

    [Fact]
    public async Task Redeem_Updates_An_Existing_Registration_Instead_Of_Duplicating_It()
    {
        Harness harness = Harness.Create();
        await harness.Service.RedeemAsync(new PairingRedeemRequest(Code(identity: "ACME-STAGING")), "tester");

        PairingRedeemResult second = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(identity: "ACME-STAGING", baseUrl: "https://staging.example.com")),
            "tester");

        Assert.True(second.Succeeded);
        Assert.True(second.ReplacedExisting);
        IReadOnlyList<ManagedEnvironment> all = await harness.Registry.GetAllAsync();
        Assert.Single(all, e => e.Connection.ExpectedRemoteIdentity == "ACME-STAGING");
    }

    [Fact]
    public async Task Redeem_Can_Create_Promotion_Routes_In_Both_Directions()
    {
        Harness harness = Harness.Create();
        await harness.RegisterLocalAsync();

        PairingRedeemResult result = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(), CreateRouteFromLocal: true, CreateRouteToLocal: true),
            "tester");

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.RouteIds.Count);
        IReadOnlyList<PromotionRoute> routes = await harness.Routes.ListRoutesAsync();
        Assert.Equal(2, routes.Count);
    }

    [Fact]
    public async Task Redeem_Rejects_A_Code_Issued_By_This_Same_Environment()
    {
        Harness harness = Harness.Create();

        PairingRedeemResult result = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(identity: ManagingIdentity)),
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("PairingSelfReference", result.ErrorCode);
    }

    [Fact]
    public async Task Redeem_Applies_The_Endpoint_Policy()
    {
        Harness harness = Harness.Create();

        PairingRedeemResult result = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(baseUrl: "http://staging.example.com")),
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("PairingEndpointRejected", result.ErrorCode);
        Assert.Contains("HTTPS", result.Error);
    }

    [Fact]
    public async Task Redeem_Rejects_An_Expired_Code()
    {
        Harness harness = Harness.Create();

        PairingRedeemResult result = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(expires: DateTimeOffset.UtcNow.AddMinutes(-5))),
            "tester");

        Assert.False(result.Succeeded);
        Assert.Equal("PairingCodeExpired", result.ErrorCode);
    }

    [Fact]
    public async Task Redeem_Honours_A_Name_Override()
    {
        Harness harness = Harness.Create();

        PairingRedeemResult result = await harness.Service.RedeemAsync(
            new PairingRedeemRequest(Code(), NameOverride: "Client staging"),
            "tester");

        Assert.Equal("Client staging", result.Environment!.Name);
    }

    private static string Code(
        string identity = "ACME-STAGING",
        string type = "Staging",
        string baseUrl = "https://staging.example.com",
        DateTimeOffset? expires = null) =>
        PairingCode.Encode(new PairingPayload
        {
            BaseUrl = baseUrl,
            Identity = identity,
            Name = $"{type} ({identity})",
            EnvironmentType = type,
            ApiKey = "remote-api-key",
            ProtocolVersion = ProtocolVersion.Current,
            PackageVersion = "1.0.0",
            ExpiresUnixSeconds = (expires ?? DateTimeOffset.UtcNow.AddMinutes(30)).ToUnixTimeSeconds(),
        });

    private sealed class Harness
    {
        public required EnvironmentPairingService Service { get; init; }

        public required InMemoryEnvironmentRegistry Registry { get; init; }

        public required IPromotionRouteService Routes { get; init; }

        public required RecordingSettingsService Settings { get; init; }

        public static Harness Create(string? settingsError = null)
        {
            var registry = new InMemoryEnvironmentRegistry();
            var credentials = new InMemoryCredentialStore();
            var audits = new InMemoryCredentialAuditStore();
            var options = EnvironmentManagerOptionsFor(new EnvironmentManagerOptions
            {
                LocalIdentity = ManagingIdentity,
                LocalEnvironmentType = "Local",
            });
            var validator = new RemoteEndpointValidator(options);
            var registryService = new EnvironmentRegistryService(
                registry,
                credentials,
                validator,
                new UmbracoVersion(),
                new EnvironmentManagerModule());
            var connections = new EnvironmentConnectionService(
                registry,
                credentials,
                new HealthyRemoteClient(),
                validator);
            var settings = new RecordingSettingsService(settingsError);
            IPromotionRouteService routes = new PromotionRouteService(new InMemoryPromotionRouteStore(), registry);

            return new Harness
            {
                Registry = registry,
                Routes = routes,
                Settings = settings,
                Service = new EnvironmentPairingService(
                    registryService,
                    connections,
                    new CredentialAdministrationService(credentials, audits, registry),
                    credentials,
                    routes,
                    validator,
                    options,
                    settings,
                    new EnvironmentManagerModule(),
                    NullLogger<EnvironmentPairingService>.Instance),
            };
        }

        public Task<ManagedEnvironment> RegisterLocalAsync() =>
            Registry.RegisterAsync(
                new EnvironmentRegistrationRequest(
                    "Local (This instance)",
                    EnvironmentType.Local,
                    null,
                    true,
                    null,
                    AuthenticationType.None,
                    ManagingIdentity),
                EnvironmentConnectionState.Empty,
                "tester");
    }

    /// <summary>Remembers what was saved, or refuses it the way a value pinned in configuration is refused.</summary>
    private sealed class RecordingSettingsService(string? error) : ILocalSettingsService
    {
        public List<LocalSettings> Saved { get; } = [];

        public Task<LocalSettings> GetStoredAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(LocalSettings.Empty);

        public EnvironmentManagerOptions GetEffectiveOptions() => new();

        public IReadOnlyList<EffectiveSetting> DescribeEffectiveSettings() => [];

        public string SuggestLocalIdentity() => ManagingIdentity;

        public Task<LocalSettingsSaveResult> SaveAsync(LocalSettings settings, string actor, CancellationToken cancellationToken = default)
        {
            if (error is not null)
            {
                return Task.FromResult(LocalSettingsSaveResult.Fail(LocalSettings.Empty, "SettingPinnedByConfiguration", error));
            }

            Saved.Add(settings);
            return Task.FromResult(LocalSettingsSaveResult.Ok(settings));
        }
    }

    private sealed class HealthyRemoteClient : IRemoteEnvironmentClient
    {
        public Task<RemoteIdentityResponse> GetIdentityAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RemoteIdentityResponse("ACME-STAGING", "Staging", "Staging", ProtocolVersion.Current, "1.0.0", "17.6.2"));

        public Task<EnvironmentHealthReport> GetHealthAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnvironmentHealthReport(
                HealthState.Healthy,
                [new HealthCheckResult("package", HealthState.Healthy, "ok")],
                DateTimeOffset.UtcNow));

        public Task<RemoteCapabilitiesResponse> GetCapabilitiesAsync(RemoteConnectionRequest request, CancellationToken cancellationToken = default) =>
            Task.FromResult(new RemoteCapabilitiesResponse(ProtocolVersion.Current, ["Health", "Identity", "CapabilityDiscovery"]));

        public Task<EnvironmentSnapshot> GetSnapshotAsync(RemoteConnectionRequest request, ContentScope? scope = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Pairing never reads a snapshot.");
    }

    private sealed class InMemoryCredentialAuditStore : ICredentialAuditStore
    {
        private readonly List<CredentialAuditEntry> _entries = [];

        public Task AppendAsync(CredentialAuditEntry entry, CancellationToken cancellationToken = default)
        {
            _entries.Add(entry);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<CredentialAuditEntry>> ListAsync(
            Guid environmentId,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<CredentialAuditEntry>>(
                _entries.Where(e => e.EnvironmentId == environmentId).Skip(skip).Take(take).ToArray());

        public Task<DateTimeOffset?> GetLastUsedUtcAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult<DateTimeOffset?>(null);

        public Task<CredentialAuditEntry?> GetLatestAsync(
            Guid environmentId,
            CredentialAuditEventKind? kind = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_entries
                .Where(e => e.EnvironmentId == environmentId && (kind is null || e.EventKind == kind))
                .OrderByDescending(e => e.OccurredUtc)
                .FirstOrDefault());
    }

    private sealed class InMemoryPromotionRouteStore : IPromotionRouteStore
    {
        private readonly List<PromotionRoute> _routes = [];

        public Task<IReadOnlyList<PromotionRoute>> ListAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PromotionRoute>>(_routes.ToArray());

        public Task<PromotionRoute?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_routes.FirstOrDefault(r => r.Id == id));

        public Task<PromotionRoute?> FindAsync(
            Guid sourceEnvironmentId,
            Guid targetEnvironmentId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_routes.FirstOrDefault(r =>
                r.SourceEnvironmentId == sourceEnvironmentId && r.TargetEnvironmentId == targetEnvironmentId));

        public Task<PromotionRoute> UpsertAsync(PromotionRoute route, CancellationToken cancellationToken = default)
        {
            _routes.RemoveAll(r => r.Id == route.Id
                || (r.SourceEnvironmentId == route.SourceEnvironmentId && r.TargetEnvironmentId == route.TargetEnvironmentId));
            _routes.Add(route);
            return Task.FromResult(route);
        }

        public Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_routes.RemoveAll(r => r.Id == id) > 0);

        public Task<int> CountAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(_routes.Count);
    }
}
