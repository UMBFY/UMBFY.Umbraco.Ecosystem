using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Hosting;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.EnvironmentManager.Persistence;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Services;
using Xunit;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Onboarding;

public sealed class EnvironmentReadinessServiceTests
{
    [Fact]
    public async Task Fresh_Install_Blocks_On_Registration_And_Routes()
    {
        ReadinessReport report = await Build().RunAsync();

        Assert.False(report.IsReady);
        Assert.Equal(ReadinessStatus.Fail, Status(report, "connectivity.local-registered"));
        Assert.Equal(ReadinessStatus.Warn, Status(report, "connectivity.peers"));
        Assert.Contains("issue", report.Headline);
    }

    [Fact]
    public async Task Placeholder_Identity_Is_A_Warning_Not_A_Blocker()
    {
        ReadinessReport report = await Build(options: Options("ENV-LOCAL", "Local")).RunAsync();

        ReadinessCheck identity = Check(report, "identity.configured");
        Assert.Equal(ReadinessStatus.Warn, identity.Status);
        Assert.False(identity.IsBlocking);
        Assert.Contains("ACME-WEB-PRODUCTION", identity.FixHint);
    }

    [Fact]
    public async Task Local_Type_On_A_Production_Host_Is_Flagged()
    {
        ReadinessReport report = await Build(options: Options("ACME", "Local")).RunAsync();

        Assert.Equal(ReadinessStatus.Warn, Status(report, "identity.type"));
    }

    [Fact]
    public async Task Invalid_Environment_Type_Blocks()
    {
        ReadinessReport report = await Build(options: Options("ACME", "Banana")).RunAsync();

        ReadinessCheck type = Check(report, "identity.type");
        Assert.Equal(ReadinessStatus.Fail, type.Status);
        Assert.True(type.IsBlocking);
        Assert.False(report.IsReady);
    }

    [Fact]
    public async Task Plain_Http_Peer_Over_The_Network_Blocks()
    {
        var registry = new InMemoryEnvironmentRegistry();
        await RegisterAsync(registry, "Staging", EnvironmentType.Staging, "http://staging.example.com", connected: true);

        ReadinessReport report = await Build(registry).RunAsync();

        ReadinessCheck transport = Check(report, "security.peer-transport");
        Assert.Equal(ReadinessStatus.Fail, transport.Status);
        Assert.True(transport.IsBlocking);
        Assert.Contains("Staging", transport.Detail);
    }

    [Fact]
    public async Task Loopback_Http_Peer_Is_Allowed()
    {
        var registry = new InMemoryEnvironmentRegistry();
        await RegisterAsync(registry, "Local dev", EnvironmentType.Development, "http://localhost:44300", connected: true);

        ReadinessReport report = await Build(registry).RunAsync();

        Assert.Equal(ReadinessStatus.Pass, Status(report, "security.peer-transport"));
    }

    [Fact]
    public async Task Registered_But_Never_Connected_Peer_Blocks()
    {
        var registry = new InMemoryEnvironmentRegistry();
        await RegisterAsync(registry, "Staging", EnvironmentType.Staging, "https://staging.example.com", connected: false);

        ReadinessReport report = await Build(registry).RunAsync();

        ReadinessCheck peers = Check(report, "connectivity.peers");
        Assert.Equal(ReadinessStatus.Fail, peers.Status);
        Assert.True(peers.IsBlocking);
        Assert.Equal("view/environments", peers.FixPath);
    }

    [Fact]
    public async Task Development_Switches_Block_Outside_Development()
    {
        EnvironmentManagerOptions options = Options("ACME", "Production");
        options.AllowUnauthenticatedRemoteReads = true;
        options.TrustTestLicenseKey = true;

        ReadinessReport report = await Build(options: options).RunAsync();

        ReadinessCheck switches = Check(report, "security.dev-switches");
        Assert.Equal(ReadinessStatus.Fail, switches.Status);
        Assert.True(switches.IsBlocking);
        Assert.Contains("AllowUnauthenticatedRemoteReads", switches.Detail);
        Assert.Contains("TrustTestLicenseKey", switches.Detail);
    }

    [Fact]
    public async Task Development_Switches_Are_Only_A_Warning_On_A_Developer_Machine()
    {
        EnvironmentManagerOptions options = Options("ACME", "Local");
        options.AllowUnauthenticatedRemoteReads = true;

        ReadinessReport report = await Build(options: options, environmentName: "Development").RunAsync();

        ReadinessCheck switches = Check(report, "security.dev-switches");
        Assert.Equal(ReadinessStatus.Warn, switches.Status);
        Assert.False(switches.IsBlocking);
    }

    [Fact]
    public async Task Disabled_Package_Blocks_Everything_Downstream()
    {
        EnvironmentManagerOptions options = Options("ACME", "Production");
        options.Enabled = false;

        ReadinessReport report = await Build(options: options).RunAsync();

        Assert.Equal(ReadinessStatus.Fail, Status(report, "package.enabled"));
        Assert.False(report.IsReady);
    }

    [Fact]
    public async Task Partial_Cluster_Topology_Blocks_While_The_Guard_Is_On()
    {
        ReadinessReport report = await Build(cluster: new StubClusterProvider(nodes: 3, TopologyConfidence.Partial)).RunAsync();

        ReadinessCheck cluster = Check(report, "operations.cluster");
        Assert.Equal(ReadinessStatus.Fail, cluster.Status);
        Assert.True(cluster.IsBlocking);
    }

    [Fact]
    public async Task Partial_Cluster_Topology_Is_A_Warning_When_The_Guard_Is_Off()
    {
        EnvironmentManagerOptions options = Options("ACME", "Production");
        options.RequireConfirmedClusterTopologyForMutation = false;

        ReadinessReport report = await Build(
                options: options,
                cluster: new StubClusterProvider(nodes: 3, TopologyConfidence.Partial))
            .RunAsync();

        ReadinessCheck cluster = Check(report, "operations.cluster");
        Assert.Equal(ReadinessStatus.Warn, cluster.Status);
        Assert.False(cluster.IsBlocking);
    }

    [Fact]
    public async Task Expired_Licence_Is_Reported_Without_Blocking_Promotion()
    {
        ReadinessReport report = await Build(
                license: new StubLicenseService(DateTimeOffset.UtcNow.AddDays(-1)))
            .RunAsync();

        ReadinessCheck licence = Check(report, "licensing.status");
        Assert.Equal(ReadinessStatus.Fail, licence.Status);
        Assert.False(licence.IsBlocking);
    }

    [Fact]
    public async Task Licence_Near_Expiry_Warns()
    {
        ReadinessReport report = await Build(
                license: new StubLicenseService(DateTimeOffset.UtcNow.AddDays(10)))
            .RunAsync();

        Assert.Equal(ReadinessStatus.Warn, Status(report, "licensing.status"));
    }

    [Fact]
    public async Task A_Failing_Probe_Degrades_One_Check_Not_The_Report()
    {
        ReadinessReport report = await Build(cluster: new ThrowingClusterProvider()).RunAsync();

        Assert.Equal(ReadinessStatus.Skipped, Status(report, "operations.cluster"));
        Assert.NotEmpty(report.Checks);
    }

    [Fact]
    public async Task A_Fully_Configured_Environment_Is_Ready()
    {
        var registry = new InMemoryEnvironmentRegistry();
        ManagedEnvironment local = await RegisterAsync(registry, "Local", EnvironmentType.Local, null, connected: false, identity: "ACME");
        ManagedEnvironment staging = await RegisterAsync(
            registry,
            "Staging",
            EnvironmentType.Staging,
            "https://staging.example.com",
            connected: true);

        var routes = new StubRouteService((local.Id, staging.Id));
        var credentials = new InMemoryCredentialStore();
        await credentials.SaveApiKeyAsync(EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId, "inbound");
        var snapshots = new StubSnapshotCounter(local.Id, 3);

        ReadinessReport report = await Build(registry, routes: routes, credentials: credentials, snapshots: snapshots).RunAsync();

        Assert.True(report.IsReady);
        Assert.Equal(0, report.FailCount);
        Assert.Equal("Environment Manager is configured and ready.", report.Headline);
    }

    private static ReadinessCheck Check(ReadinessReport report, string id) =>
        report.Checks.Single(c => c.Id == id);

    private static ReadinessStatus Status(ReadinessReport report, string id) => Check(report, id).Status;

    private static EnvironmentManagerOptions Options(string identity, string type) =>
        new() { LocalIdentity = identity, LocalEnvironmentType = type };

    private static async Task<ManagedEnvironment> RegisterAsync(
        InMemoryEnvironmentRegistry registry,
        string name,
        EnvironmentType type,
        string? endpoint,
        bool connected,
        string? identity = null)
    {
        var connection = new EnvironmentConnectionState(
            endpoint is null ? AuthenticationType.None : AuthenticationType.ApiKey,
            credentialReference: null,
            identity ?? name.ToUpperInvariant(),
            connected ? identity ?? name.ToUpperInvariant() : null,
            connected ? ConnectionStatus.Healthy : ConnectionStatus.Unknown,
            connected ? DateTimeOffset.UtcNow : null,
            connected ? DateTimeOffset.UtcNow : null,
            null,
            null,
            null,
            null,
            connected ? "Healthy" : "Not yet tested.",
            Array.Empty<string>());

        return await registry.RegisterAsync(
            new EnvironmentRegistrationRequest(
                name,
                type,
                endpoint is null ? null : new Uri(endpoint),
                true,
                null,
                connection.AuthenticationType,
                identity ?? name.ToUpperInvariant()),
            connection,
            "tester");
    }

    private static EnvironmentReadinessService Build(
        InMemoryEnvironmentRegistry? registry = null,
        EnvironmentManagerOptions? options = null,
        IPromotionRouteService? routes = null,
        IEnvironmentCredentialStore? credentials = null,
        ISnapshotStore? snapshots = null,
        IEnvironmentClusterProvider? cluster = null,
        IEnvironmentManagerLicenseService? license = null,
        string environmentName = "Production")
    {
        registry ??= new InMemoryEnvironmentRegistry();
        options ??= Options("ACME", "Production");
        credentials ??= new InMemoryCredentialStore();
        var monitor = EnvironmentManagerOptionsFor(options);
        var validator = new RemoteEndpointValidator(monitor);
        var host = new FakeHostEnvironment { EnvironmentName = environmentName };

        var settings = new LocalSettingsService(
            new EmptyLocalSettingsStore(),
            new LocalSettingsOverlay(new EmptyServiceProvider(), NullLogger<LocalSettingsOverlay>.Instance),
            new EnvironmentManagerConfiguredKeys(new ConfigurationBuilder().Build()),
            monitor,
            host);

        return new EnvironmentReadinessService(
            settings,
            new EnvironmentRegistryService(
                registry,
                credentials,
                validator,
                new UmbracoVersion(),
                new EnvironmentManagerModule()),
            routes ?? new StubRouteService(),
            snapshots ?? new StubSnapshotCounter(Guid.Empty, 0),
            credentials,
            cluster ?? new StubClusterProvider(nodes: 1, TopologyConfidence.Confirmed),
            license ?? new StubLicenseService(DateTimeOffset.UtcNow.AddYears(1)),
            monitor,
            host,
            NullLogger<EnvironmentReadinessService>.Instance);
    }

    private sealed class EmptyLocalSettingsStore : ILocalSettingsStore
    {
        public Task<LocalSettings> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(LocalSettings.Empty);

        public Task<LocalSettings> SaveAsync(LocalSettings settings, CancellationToken cancellationToken = default) =>
            Task.FromResult(settings);
    }

    private sealed class EmptyServiceProvider : IServiceProvider
    {
        public object? GetService(Type serviceType) => null;
    }

    private sealed class StubRouteService : IPromotionRouteService
    {
        private readonly List<PromotionRoute> _routes = [];

        public StubRouteService(params (Guid Source, Guid Target)[] pairs)
        {
            foreach ((Guid source, Guid target) in pairs)
            {
                _routes.Add(new PromotionRoute(Guid.NewGuid(), source, target, true, DateTimeOffset.UtcNow));
            }
        }

        public Task<IReadOnlyList<PromotionRoute>> ListRoutesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<PromotionRoute>>(_routes.ToArray());

        public Task<PromotionRoute> UpsertRouteAsync(
            Guid sourceEnvironmentId,
            Guid targetEnvironmentId,
            bool isEnabled,
            string? actor = null,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<bool> DeleteRouteAsync(Guid id, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<PromotionRouteValidation> ValidateRouteAsync(
            Guid sourceEnvironmentId,
            Guid targetEnvironmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubSnapshotCounter : ISnapshotStore
    {
        private readonly Guid _environmentId;
        private readonly int _count;

        public StubSnapshotCounter(Guid environmentId, int count)
        {
            _environmentId = environmentId;
            _count = count;
        }

        public Task<int> CountAsync(Guid environmentId, CancellationToken cancellationToken = default) =>
            Task.FromResult(environmentId == _environmentId ? _count : 0);

        public Task<EnvironmentSnapshot> SaveAsync(
            EnvironmentSnapshot snapshot,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetByIdAsync(
            Guid environmentId,
            Guid snapshotId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetBySnapshotIdAsync(
            Guid snapshotId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
            Guid environmentId,
            ContentScope? scope,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<EnvironmentSnapshot?> GetLatestSuccessfulAsync(
            Guid environmentId,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<SnapshotListEntry>> ListAsync(
            Guid environmentId,
            int skip = 0,
            int take = 50,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubClusterProvider : IEnvironmentClusterProvider
    {
        private readonly int _nodes;
        private readonly TopologyConfidence _confidence;

        public StubClusterProvider(int nodes, TopologyConfidence confidence)
        {
            _nodes = nodes;
            _confidence = confidence;
        }

        public Task<ClusterTopologyResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new ClusterTopologyResult(
                "ACME",
                _nodes > 1 ? ClusterMode.MultiNode : ClusterMode.SingleNode,
                _confidence,
                HostingProvider.Unknown,
                Enumerable.Range(0, _nodes)
                    .Select(i => new EnvironmentNode(
                        $"node-{i}",
                        $"machine-{i}",
                        $"instance-{i}",
                        i == 0 ? NodeRole.SchedulingPublisher : NodeRole.Subscriber,
                        null,
                        null,
                        null,
                        DateTimeOffset.UtcNow,
                        NodeHealthStatus.Healthy,
                        null,
                        HostingProvider.Unknown,
                        NodeObservationKind.Confirmed))
                    .ToArray(),
                "node-0",
                "Heartbeats observed."));

        public Task<ClusterHealthResult> CheckHealthAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class ThrowingClusterProvider : IEnvironmentClusterProvider
    {
        public Task<ClusterTopologyResult> DiscoverAsync(CancellationToken cancellationToken = default) =>
            throw new InvalidOperationException("topology unavailable");

        public Task<ClusterHealthResult> CheckHealthAsync(CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class StubLicenseService : IEnvironmentManagerLicenseService
    {
        private readonly DateTimeOffset? _expires;

        public StubLicenseService(DateTimeOffset? expires) => _expires = expires;

        public Task<EnvironmentManagerLicenseStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new EnvironmentManagerLicenseStatus(
                "Professional",
                true,
                "lic-1",
                _expires,
                "NotConfigured",
                false,
                DateTimeOffset.UtcNow,
                "Offline",
                ["Compare", "Promote"],
                [],
                null,
                "v1",
                3,
                "LogicalEnvironments",
                []));

        public Task<LicenseActivationResult> ActivateAsync(
            string envelope,
            string actor,
            CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task ClearAsync(string actor, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }

    private sealed class FakeHostEnvironment : IHostEnvironment
    {
        public string ApplicationName { get; set; } = "Acme.Web";
        public string EnvironmentName { get; set; } = "Production";
        public string ContentRootPath { get; set; } = "/";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
