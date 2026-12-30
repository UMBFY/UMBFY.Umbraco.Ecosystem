using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Registers this installation with the platform the first time an administrator connects the account. It is the only
/// place that registers, so a site nobody connected has sent nothing.
/// </summary>
public sealed class UmbfyInstallationRegistrar
{
    private readonly IUmbfyEcosystemClient _client;
    private readonly UmbfyEcosystemInstallStore _installStore;
    private readonly IUmbfyPackageRegistry _registry;
    private readonly IOptions<UmbfyEcosystemOptions> _options;
    private readonly IHostEnvironment _host;
    private readonly ILogger<UmbfyInstallationRegistrar> _logger;
    private readonly IUmbracoVersion? _umbracoVersion;
    private readonly SemaphoreSlim _gate = new(1, 1);

    public UmbfyInstallationRegistrar(
        IUmbfyEcosystemClient client,
        UmbfyEcosystemInstallStore installStore,
        IUmbfyPackageRegistry registry,
        IOptions<UmbfyEcosystemOptions> options,
        IHostEnvironment host,
        ILogger<UmbfyInstallationRegistrar> logger,
        IUmbracoVersion? umbracoVersion = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _installStore = installStore ?? throw new ArgumentNullException(nameof(installStore));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _umbracoVersion = umbracoVersion;
    }

    /// <summary>Whether the installation has credentials, registering it when it has none yet.</summary>
    public async Task<bool> EnsureRegisteredAsync(CancellationToken cancellationToken = default)
    {
        // Two administrators (or a double click) must not create two installations.
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!HttpUmbfyEcosystemClient.IsEnabled(_options.Value))
            {
                return false;
            }

            if (HttpUmbfyEcosystemClient.HasCredentials(_options.Value))
            {
                return true;
            }

            // Another server on the same disk, or a start-up that could not read the file, may already have them.
            await _installStore.ApplyToOptionsAsync(cancellationToken).ConfigureAwait(false);
            if (HttpUmbfyEcosystemClient.HasCredentials(_options.Value))
            {
                return true;
            }

            // Not cancelled with the browser request: the platform may have created the installation by then, and
            // losing its credential would orphan it. The client's own timeout still bounds the wait.
            UmbfyInstallationRegistrationResult result = await _client.RegisterInstallationAsync(
                    new UmbfyInstallationRegistrationRequest
                    {
                        OrganizationName = null,
                        UmbracoVersion = _umbracoVersion?.SemanticVersion?.ToString(),
                        HubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)),
                        Environment = _host.EnvironmentName,
                        Packages = _registry.GetAll()
                            .Select(p => new UmbfyInstalledPackageDto { PackageId = p.Id, Version = p.Version })
                            .ToArray(),
                    },
                    CancellationToken.None)
                .ConfigureAwait(false);

            if (!result.Succeeded
                || result.InstallationId is null
                || result.InstallationKey is null
                || string.IsNullOrWhiteSpace(result.Credential)
                || result.OrganizationId is null)
            {
                _logger.LogWarning("Ecosystem installation registration failed: {Message}", result.Message);
                return false;
            }

            await _installStore.SaveAsync(
                    new UmbfyEcosystemInstallState
                    {
                        InstallationId = result.InstallationId.Value,
                        InstallationKey = result.InstallationKey.Value,
                        Credential = result.Credential,
                        OrganizationId = result.OrganizationId.Value,
                    },
                    CancellationToken.None)
                .ConfigureAwait(false);

            _logger.LogInformation("Registered Hub installation {InstallationId} with Ecosystem.", result.InstallationId);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            _logger.LogError(ex, "The UMBFY installation file could not be read or written.");
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }
}
