using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Hub.HubRegistration;
using UMBFY.Umbraco.Shared.Ecosystem;
using UMBFY.Umbraco.Shared.PackageRegistry;
using Umbraco.Cms.Core.Configuration;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Registers this Hub installation with the remote Ecosystem API when Enabled and credentials are missing.
/// Secrets are written to ecosystem-install.json (not appsettings).
/// </summary>
public sealed class UmbfyEcosystemRegistrationHostedService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyEcosystemRegistrationHostedService> _logger;

    public UmbfyEcosystemRegistrationHostedService(
        IServiceProvider services,
        ILogger<UmbfyEcosystemRegistrationHostedService> logger)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            using IServiceScope scope = _services.CreateScope();
            IOptions<UmbfyEcosystemOptions> optionsAccessor =
                scope.ServiceProvider.GetRequiredService<IOptions<UmbfyEcosystemOptions>>();
            UmbfyEcosystemOptions options = optionsAccessor.Value;
            if (!HttpUmbfyEcosystemClient.IsEnabled(options))
            {
                return;
            }

            UmbfyEcosystemInstallStore installStore =
                scope.ServiceProvider.GetRequiredService<UmbfyEcosystemInstallStore>();
            await installStore.ApplyToOptionsAsync(stoppingToken).ConfigureAwait(false);
            options = optionsAccessor.Value;

            if (options.InstallationKey is { } existingKey
                && existingKey != Guid.Empty
                && !string.IsNullOrWhiteSpace(options.Credential))
            {
                return;
            }

            IUmbfyEcosystemClient client = scope.ServiceProvider.GetRequiredService<IUmbfyEcosystemClient>();
            IUmbfyPackageRegistry registry = scope.ServiceProvider.GetRequiredService<IUmbfyPackageRegistry>();
            IUmbracoVersion? umbracoVersion = scope.ServiceProvider.GetService<IUmbracoVersion>();

            UmbfyInstallationRegistrationResult result = await client.RegisterInstallationAsync(
                    new UmbfyInstallationRegistrationRequest
                    {
                        OrganizationName = null,
                        UmbracoVersion = umbracoVersion?.SemanticVersion?.ToString(),
                        HubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)),
                        Environment = scope.ServiceProvider.GetService<IHostEnvironment>()?.EnvironmentName ?? "Unknown",
                        Packages = registry.GetAll()
                            .Select(p => new UmbfyInstalledPackageDto { PackageId = p.Id, Version = p.Version })
                            .ToArray(),
                    },
                    stoppingToken)
                .ConfigureAwait(false);

            if (!result.Succeeded
                || result.InstallationId is null
                || result.InstallationKey is null
                || string.IsNullOrWhiteSpace(result.Credential)
                || result.OrganizationId is null)
            {
                _logger.LogWarning("Ecosystem installation registration failed: {Message}", result.Message);
                return;
            }

            await installStore.SaveAsync(
                    new UmbfyEcosystemInstallState
                    {
                        InstallationId = result.InstallationId.Value,
                        InstallationKey = result.InstallationKey.Value,
                        Credential = result.Credential,
                        OrganizationId = result.OrganizationId.Value,
                    },
                    stoppingToken)
                .ConfigureAwait(false);

            _logger.LogInformation(
                "Registered Hub installation {InstallationId} with Ecosystem.",
                result.InstallationId);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Ecosystem installation registration crashed.");
        }
    }
}
