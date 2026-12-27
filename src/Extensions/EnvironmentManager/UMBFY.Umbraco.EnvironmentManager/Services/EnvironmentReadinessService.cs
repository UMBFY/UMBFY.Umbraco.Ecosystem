using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Cluster;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.EnvironmentManager.Domain.Routes;
using UMBFY.Umbraco.EnvironmentManager.Licensing;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Turns "is my configuration right?" into a list of findings with the fix attached.
/// Read-only: it never mutates settings, registrations, or credentials.
/// </summary>
public sealed class EnvironmentReadinessService : IEnvironmentReadinessService
{
    private const string PlaceholderIdentity = "ENV-LOCAL";

    private readonly ILocalSettingsService _settings;
    private readonly EnvironmentRegistryService _environments;
    private readonly IPromotionRouteService _routes;
    private readonly ISnapshotStore _snapshots;
    private readonly IEnvironmentCredentialStore _credentials;
    private readonly IEnvironmentClusterProvider _cluster;
    private readonly IEnvironmentManagerLicenseService _license;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly ILogger<EnvironmentReadinessService> _logger;

    public EnvironmentReadinessService(
        ILocalSettingsService settings,
        EnvironmentRegistryService environments,
        IPromotionRouteService routes,
        ISnapshotStore snapshots,
        IEnvironmentCredentialStore credentials,
        IEnvironmentClusterProvider cluster,
        IEnvironmentManagerLicenseService license,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IHostEnvironment hostEnvironment,
        ILogger<EnvironmentReadinessService> logger)
    {
        _settings = Ensure.NotNull(settings, nameof(settings));
        _environments = Ensure.NotNull(environments, nameof(environments));
        _routes = Ensure.NotNull(routes, nameof(routes));
        _snapshots = Ensure.NotNull(snapshots, nameof(snapshots));
        _credentials = Ensure.NotNull(credentials, nameof(credentials));
        _cluster = Ensure.NotNull(cluster, nameof(cluster));
        _license = Ensure.NotNull(license, nameof(license));
        _options = Ensure.NotNull(options, nameof(options));
        _hostEnvironment = Ensure.NotNull(hostEnvironment, nameof(hostEnvironment));
        _logger = Ensure.NotNull(logger, nameof(logger));
    }

    public async Task<ReadinessReport> RunAsync(CancellationToken cancellationToken = default)
    {
        EnvironmentManagerOptions options = _options.CurrentValue;
        var checks = new List<ReadinessCheck>
        {
            CheckEnabled(options),
            CheckIdentity(options),
            CheckEnvironmentType(options),
        };

        IReadOnlyList<ManagedEnvironment> environments = await SafeAsync<IReadOnlyList<ManagedEnvironment>>(
                async () => await _environments.ListAsync(cancellationToken).ConfigureAwait(false),
                Array.Empty<ManagedEnvironment>())
            .ConfigureAwait(false);

        checks.Add(await CheckInboundCredentialAsync(options, cancellationToken).ConfigureAwait(false));
        checks.Add(CheckLocalRegistration(environments, options));
        checks.Add(CheckPeers(environments));
        checks.Add(CheckPeerTransport(environments));
        checks.Add(await CheckRoutesAsync(environments, cancellationToken).ConfigureAwait(false));
        checks.Add(await CheckBaselineSnapshotAsync(environments, cancellationToken).ConfigureAwait(false));
        checks.Add(await CheckClusterAsync(options, cancellationToken).ConfigureAwait(false));
        checks.Add(await CheckLicenseAsync(cancellationToken).ConfigureAwait(false));
        checks.Add(CheckDevelopmentOnlySwitches(options));

        return new ReadinessReport(checks, DateTimeOffset.UtcNow);
    }

    private static ReadinessCheck CheckEnabled(EnvironmentManagerOptions options) =>
        options.Enabled
            ? new ReadinessCheck(
                "package.enabled",
                "Identity",
                "Package enabled",
                ReadinessStatus.Pass,
                "Environment Manager is enabled on this installation.")
            : new ReadinessCheck(
                "package.enabled",
                "Identity",
                "Package enabled",
                ReadinessStatus.Fail,
                "Environment Manager is disabled, so no comparison or promotion can run.",
                $"Set {EnvironmentManagerOptions.SectionName}:Enabled to true.",
                DocsPath: "getting-started/installation.md",
                IsBlocking: true);

    private ReadinessCheck CheckIdentity(EnvironmentManagerOptions options)
    {
        string identity = options.LocalIdentity?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(identity))
        {
            return new ReadinessCheck(
                "identity.configured",
                "Identity",
                "Environment identity",
                ReadinessStatus.Fail,
                "This installation has no logical identity, so peers cannot tell it apart.",
                $"Set an identity in Settings (suggested: {_settings.SuggestLocalIdentity()}).",
                FixPath: "view/settings",
                DocsPath: "getting-started/first-time-setup.md",
                IsBlocking: true);
        }

        if (string.Equals(identity, PlaceholderIdentity, StringComparison.OrdinalIgnoreCase))
        {
            return new ReadinessCheck(
                "identity.configured",
                "Identity",
                "Environment identity",
                ReadinessStatus.Warn,
                $"Still using the placeholder identity '{identity}'.",
                $"Give this environment a real identity in Settings (suggested: {_settings.SuggestLocalIdentity()}). Licensing counts logical environments by identity.",
                FixPath: "view/settings",
                DocsPath: "licensing/SITE-COUNTING.md");
        }

        return new ReadinessCheck(
            "identity.configured",
            "Identity",
            "Environment identity",
            ReadinessStatus.Pass,
            $"This installation identifies itself as '{identity}'.");
    }

    private ReadinessCheck CheckEnvironmentType(EnvironmentManagerOptions options)
    {
        if (!Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, ignoreCase: true, out EnvironmentType type))
        {
            return new ReadinessCheck(
                "identity.type",
                "Identity",
                "Environment type",
                ReadinessStatus.Fail,
                $"'{options.LocalEnvironmentType}' is not a valid environment type.",
                $"Choose a type in Settings. Valid values: {string.Join(", ", Enum.GetNames<EnvironmentType>())}.",
                FixPath: "view/settings",
                IsBlocking: true);
        }

        bool productionLikeHost = !_hostEnvironment.IsDevelopment();
        if (type == EnvironmentType.Local && productionLikeHost)
        {
            return new ReadinessCheck(
                "identity.type",
                "Identity",
                "Environment type",
                ReadinessStatus.Warn,
                $"Type is 'Local' while ASPNETCORE_ENVIRONMENT is '{_hostEnvironment.EnvironmentName}'.",
                "Set the real type (Staging, Production, …) so production acknowledgements and approval gates apply.",
                FixPath: "view/settings");
        }

        return new ReadinessCheck(
            "identity.type",
            "Identity",
            "Environment type",
            ReadinessStatus.Pass,
            $"This installation is explicitly typed as {type}.");
    }

    private async Task<ReadinessCheck> CheckInboundCredentialAsync(
        EnvironmentManagerOptions options,
        CancellationToken cancellationToken)
    {
        bool configuredKey = !string.IsNullOrWhiteSpace(options.RemoteApiKey);
        StoredCredentialMetadata? stored = await SafeAsync<StoredCredentialMetadata?>(
                async () => await _credentials.GetMetadataAsync(
                    EnvironmentManagerConstants.LocalInboundCredentialEnvironmentId,
                    cancellationToken).ConfigureAwait(false),
                null)
            .ConfigureAwait(false);

        StoredCredentialMetadata? storedRead = await SafeAsync<StoredCredentialMetadata?>(
                async () => await _credentials.GetMetadataAsync(
                    EnvironmentManagerConstants.LocalInboundReadCredentialEnvironmentId,
                    cancellationToken).ConfigureAwait(false),
                null)
            .ConfigureAwait(false);

        bool hasStored = stored is { HasSecret: true } || storedRead is { HasSecret: true };
        if (configuredKey || hasStored)
        {
            string source = configuredKey && hasStored
                ? "configuration and a generated key"
                : configuredKey
                    ? "configuration"
                    : "a key generated in the backoffice";
            return new ReadinessCheck(
                "security.inbound-key",
                "Security",
                "Inbound access key",
                ReadinessStatus.Pass,
                $"Peers can authenticate against this environment using {source}. "
                    + (options.AllowInboundDeployments
                        ? "It accepts deployments from peers that hold a deploy key."
                        : "It does not accept deployments, so they can only compare."));
        }

        if (options.AllowUnauthenticatedRemoteReads)
        {
            return new ReadinessCheck(
                "security.inbound-key",
                "Security",
                "Inbound access key",
                ReadinessStatus.Fail,
                "No inbound key exists and unauthenticated remote reads are enabled, so this environment's schema is readable by anyone who can reach it.",
                "Generate an inbound key in Settings and turn AllowUnauthenticatedRemoteReads off.",
                FixPath: "view/settings",
                DocsPath: "security.md",
                IsBlocking: true);
        }

        return new ReadinessCheck(
            "security.inbound-key",
            "Security",
            "Inbound access key",
            ReadinessStatus.Warn,
            "No inbound key is configured, so other environments cannot read this one.",
            "Generate a pairing code (or an inbound key) in Settings — only needed on environments other sites must read.",
            FixPath: "view/settings",
            DocsPath: "getting-started/first-time-setup.md");
    }

    private static ReadinessCheck CheckLocalRegistration(
        IReadOnlyList<ManagedEnvironment> environments,
        EnvironmentManagerOptions options)
    {
        ManagedEnvironment? local = environments.FirstOrDefault(e => e.Type == EnvironmentType.Local);
        if (local is null)
        {
            return new ReadinessCheck(
                "connectivity.local-registered",
                "Connectivity",
                "This environment registered",
                ReadinessStatus.Fail,
                "This installation is not in the registry, so it cannot be a promotion source or target.",
                "Run setup, or use 'Register this environment' in Environments.",
                FixPath: "view/environments",
                IsBlocking: true);
        }

        string expected = local.Connection.ExpectedRemoteIdentity ?? local.Name;
        if (!string.Equals(expected, options.LocalIdentity?.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return new ReadinessCheck(
                "connectivity.local-registered",
                "Connectivity",
                "This environment registered",
                ReadinessStatus.Warn,
                $"The local registry row expects identity '{expected}' but this installation now reports '{options.LocalIdentity}'.",
                "Update the local registration (or revert the identity) so comparisons attribute changes to the right environment.",
                FixPath: "view/environments");
        }

        return new ReadinessCheck(
            "connectivity.local-registered",
            "Connectivity",
            "This environment registered",
            ReadinessStatus.Pass,
            $"Registered as '{local.Name}'.");
    }

    private static ReadinessCheck CheckPeers(IReadOnlyList<ManagedEnvironment> environments)
    {
        ManagedEnvironment[] peers = environments.Where(e => e.Type != EnvironmentType.Local).ToArray();
        if (peers.Length == 0)
        {
            return new ReadinessCheck(
                "connectivity.peers",
                "Connectivity",
                "Connected environments",
                ReadinessStatus.Warn,
                "No other environment is connected yet.",
                "Generate a pairing code on the other site, then paste it into 'Connect environment'.",
                FixPath: "view/environments",
                DocsPath: "getting-started/first-time-setup.md");
        }

        ManagedEnvironment[] proven = peers
            .Where(p => p.Connection.LastSuccessfulConnectionUtc is not null)
            .ToArray();

        if (proven.Length == 0)
        {
            return new ReadinessCheck(
                "connectivity.peers",
                "Connectivity",
                "Connected environments",
                ReadinessStatus.Fail,
                $"{peers.Length} environment(s) are registered but none has ever connected successfully.",
                "Open Environments and run 'Test connection'. The result names the exact failure (DNS, TLS, key, identity mismatch).",
                FixPath: "view/environments",
                DocsPath: "troubleshooting.md",
                IsBlocking: true);
        }

        ManagedEnvironment[] unproven = peers.Except(proven).ToArray();
        return unproven.Length == 0
            ? new ReadinessCheck(
                "connectivity.peers",
                "Connectivity",
                "Connected environments",
                ReadinessStatus.Pass,
                $"{proven.Length} environment(s) connected and verified.")
            : new ReadinessCheck(
                "connectivity.peers",
                "Connectivity",
                "Connected environments",
                ReadinessStatus.Warn,
                $"{proven.Length} of {peers.Length} environments have connected; {string.Join(", ", unproven.Select(u => u.Name))} not yet.",
                "Test the remaining connections before relying on them in a promotion plan.",
                FixPath: "view/environments");
    }

    private static ReadinessCheck CheckPeerTransport(IReadOnlyList<ManagedEnvironment> environments)
    {
        ManagedEnvironment[] insecure = environments
            .Where(e => e.Type != EnvironmentType.Local
                && e.Endpoint is not null
                && e.Endpoint.Scheme == Uri.UriSchemeHttp
                && !RemoteEndpointIsLoopback(e.Endpoint))
            .ToArray();

        return insecure.Length == 0
            ? new ReadinessCheck(
                "security.peer-transport",
                "Security",
                "Peer transport",
                ReadinessStatus.Pass,
                "All non-local peers are reached over HTTPS or loopback.")
            : new ReadinessCheck(
                "security.peer-transport",
                "Security",
                "Peer transport",
                ReadinessStatus.Fail,
                $"These peers use plain HTTP over the network: {string.Join(", ", insecure.Select(i => i.Name))}.",
                "Switch the endpoint to HTTPS. API keys and schema payloads must not cross a network in clear text.",
                FixPath: "view/environments",
                DocsPath: "security.md",
                IsBlocking: true);
    }

    private async Task<ReadinessCheck> CheckRoutesAsync(
        IReadOnlyList<ManagedEnvironment> environments,
        CancellationToken cancellationToken)
    {
        if (environments.Count(e => e.Type != EnvironmentType.Local) == 0)
        {
            return new ReadinessCheck(
                "operations.routes",
                "Operations",
                "Promotion routes",
                ReadinessStatus.Skipped,
                "No peers connected yet, so routes cannot be defined.");
        }

        IReadOnlyList<PromotionRoute> routes = await SafeAsync<IReadOnlyList<PromotionRoute>>(
                async () => await _routes.ListRoutesAsync(cancellationToken).ConfigureAwait(false),
                Array.Empty<PromotionRoute>())
            .ConfigureAwait(false);

        PromotionRoute[] enabled = routes.Where(r => r.IsEnabled).ToArray();
        return enabled.Length > 0
            ? new ReadinessCheck(
                "operations.routes",
                "Operations",
                "Promotion routes",
                ReadinessStatus.Pass,
                $"{enabled.Length} promotion route(s) defined.")
            : new ReadinessCheck(
                "operations.routes",
                "Operations",
                "Promotion routes",
                ReadinessStatus.Fail,
                "No promotion route is defined, so every promotion will be refused.",
                "Add at least one source → target route in Settings (for example Staging → Production).",
                FixPath: "view/settings",
                DocsPath: "environments/registration.md",
                IsBlocking: true);
    }

    private async Task<ReadinessCheck> CheckBaselineSnapshotAsync(
        IReadOnlyList<ManagedEnvironment> environments,
        CancellationToken cancellationToken)
    {
        ManagedEnvironment? local = environments.FirstOrDefault(e => e.Type == EnvironmentType.Local);
        if (local is null)
        {
            return new ReadinessCheck(
                "operations.baseline",
                "Operations",
                "Baseline snapshot",
                ReadinessStatus.Skipped,
                "This environment is not registered yet, so no snapshot can exist.");
        }

        int count = await SafeAsync(() => _snapshots.CountAsync(local.Id, cancellationToken), 0).ConfigureAwait(false);
        return count > 0
            ? new ReadinessCheck(
                "operations.baseline",
                "Operations",
                "Baseline snapshot",
                ReadinessStatus.Pass,
                $"{count} snapshot(s) captured for this environment.")
            : new ReadinessCheck(
                "operations.baseline",
                "Operations",
                "Baseline snapshot",
                ReadinessStatus.Warn,
                "No snapshot has been captured for this environment.",
                "Capture one from Environments. Drift detection needs a baseline to compare against.",
                FixPath: "view/environments");
    }

    private async Task<ReadinessCheck> CheckClusterAsync(
        EnvironmentManagerOptions options,
        CancellationToken cancellationToken)
    {
        ClusterTopologyResult? topology = await SafeAsync<ClusterTopologyResult?>(
                async () => await _cluster.DiscoverAsync(cancellationToken).ConfigureAwait(false),
                null)
            .ConfigureAwait(false);

        if (topology is null)
        {
            return new ReadinessCheck(
                "operations.cluster",
                "Operations",
                "Cluster topology",
                ReadinessStatus.Skipped,
                "Topology could not be determined.");
        }

        if (topology.Nodes.Count <= 1)
        {
            return new ReadinessCheck(
                "operations.cluster",
                "Operations",
                "Cluster topology",
                ReadinessStatus.Pass,
                "Single application node detected; no load-balancer coordination required.");
        }

        if (topology.Confidence == TopologyConfidence.Confirmed)
        {
            return new ReadinessCheck(
                "operations.cluster",
                "Operations",
                "Cluster topology",
                ReadinessStatus.Pass,
                $"{topology.Nodes.Count} nodes with confirmed topology ({topology.ClusterMode}).");
        }

        bool blocking = options.RequireConfirmedClusterTopologyForMutation;
        return new ReadinessCheck(
            "operations.cluster",
            "Operations",
            "Cluster topology",
            blocking ? ReadinessStatus.Fail : ReadinessStatus.Warn,
            $"{topology.Nodes.Count} nodes detected with {topology.Confidence} confidence. {topology.Detail}".Trim(),
            blocking
                ? "Every node needs the same identity, shared SQL, and shared Data Protection keys so heartbeats agree. Promotion stays blocked while confidence is partial."
                : "Confirm node heartbeats before relying on coordinated promotion.",
            DocsPath: "environments/load-balancing.md",
            IsBlocking: blocking);
    }

    private async Task<ReadinessCheck> CheckLicenseAsync(CancellationToken cancellationToken)
    {
        EnvironmentManagerLicenseStatus? status = await SafeAsync<EnvironmentManagerLicenseStatus?>(
                async () => await _license.GetStatusAsync(cancellationToken).ConfigureAwait(false),
                null)
            .ConfigureAwait(false);

        if (status is null)
        {
            return new ReadinessCheck(
                "licensing.status",
                "Licensing",
                "Licence",
                ReadinessStatus.Skipped,
                "Licence status is unavailable.");
        }

        if (status.ExpiresUtc is { } expires && expires <= DateTimeOffset.UtcNow)
        {
            return new ReadinessCheck(
                "licensing.status",
                "Licensing",
                "Licence",
                ReadinessStatus.Fail,
                $"The {status.Edition} licence expired {expires:u}; paid capabilities are disabled.",
                "Activate a current licence in Settings → Licensing.",
                FixPath: "view/licensing",
                DocsPath: "licensing.md");
        }

        if (status.ExpiresUtc is { } soon && soon <= DateTimeOffset.UtcNow.AddDays(30))
        {
            return new ReadinessCheck(
                "licensing.status",
                "Licensing",
                "Licence",
                ReadinessStatus.Warn,
                $"The {status.Edition} licence expires {soon:u}.",
                "Renew before expiry; paid capabilities stop at the expiry date even offline.",
                FixPath: "view/licensing",
                DocsPath: "licensing.md");
        }

        return new ReadinessCheck(
            "licensing.status",
            "Licensing",
            "Licence",
            ReadinessStatus.Pass,
            $"{status.Edition} edition{(status.Activated ? " (activated)" : string.Empty)}. {status.GrantedCapabilities.Count} capabilities granted.");
    }

    private ReadinessCheck CheckDevelopmentOnlySwitches(EnvironmentManagerOptions options)
    {
        var risky = new List<string>();
        if (options.AllowUnauthenticatedRemoteReads)
        {
            risky.Add("AllowUnauthenticatedRemoteReads");
        }

        if (options.TrustTestLicenseKey)
        {
            risky.Add("TrustTestLicenseKey");
        }

        if (options.LiveValidation.Enabled)
        {
            risky.Add("LiveValidation:Enabled");
        }

        if (risky.Count == 0)
        {
            return new ReadinessCheck(
                "security.dev-switches",
                "Security",
                "Development-only switches",
                ReadinessStatus.Pass,
                "No development-only switches are enabled.");
        }

        bool development = _hostEnvironment.IsDevelopment();
        return new ReadinessCheck(
            "security.dev-switches",
            "Security",
            "Development-only switches",
            development ? ReadinessStatus.Warn : ReadinessStatus.Fail,
            $"Enabled: {string.Join(", ", risky)}.",
            development
                ? "Fine for local work. Make sure these never ship in staging or production configuration."
                : $"Remove these from configuration on a non-development host (ASPNETCORE_ENVIRONMENT is '{_hostEnvironment.EnvironmentName}').",
            DocsPath: "security.md",
            IsBlocking: !development);
    }

    private static bool RemoteEndpointIsLoopback(Uri endpoint) =>
        Security.RemoteEndpointValidator.IsLoopbackHost(endpoint.Host);

    /// <summary>A failing probe degrades one check; it never fails the whole readiness report.</summary>
    private async Task<T> SafeAsync<T>(Func<Task<T>> operation, T fallback)
    {
        try
        {
            return await operation().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Environment Manager preflight check could not complete; reporting fallback.");
            return fallback;
        }
    }
}
