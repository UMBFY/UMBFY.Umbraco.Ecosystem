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
/// Periodically reports installed package versions via the existing Ecosystem heartbeat path.
/// Does not poll aggressively; interval defaults to several hours.
/// </summary>
public sealed class UmbfyEcosystemHeartbeatHostedService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<UmbfyEcosystemHeartbeatHostedService> _logger;

    public UmbfyEcosystemHeartbeatHostedService(
        IServiceProvider services,
        ILogger<UmbfyEcosystemHeartbeatHostedService> logger)
    {
        _services = services ?? throw new ArgumentNullException(nameof(services));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Delay first heartbeat so registration can complete.
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SendHeartbeatAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogDebug(ex, "Ecosystem heartbeat iteration failed.");
            }

            TimeSpan delay = ResolveDelay();
            try
            {
                await Task.Delay(delay, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private TimeSpan ResolveDelay()
    {
        using IServiceScope scope = _services.CreateScope();
        UmbfyEcosystemOptions options = scope.ServiceProvider
            .GetRequiredService<IOptions<UmbfyEcosystemOptions>>().Value;
        int hours = options.HeartbeatIntervalHours <= 0 ? 6 : options.HeartbeatIntervalHours;
        hours = Math.Clamp(hours, 1, 24);
        return TimeSpan.FromHours(hours);
    }

    private async Task SendHeartbeatAsync(CancellationToken cancellationToken)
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
        await installStore.ApplyToOptionsAsync(cancellationToken).ConfigureAwait(false);
        options = optionsAccessor.Value;

        if (options.InstallationId is null
            || options.InstallationKey is null
            || string.IsNullOrWhiteSpace(options.Credential))
        {
            return;
        }

        IUmbfyEcosystemClient client = scope.ServiceProvider.GetRequiredService<IUmbfyEcosystemClient>();
        IUmbfyPackageRegistry registry = scope.ServiceProvider.GetRequiredService<IUmbfyPackageRegistry>();
        IUmbracoVersion? umbracoVersion = scope.ServiceProvider.GetService<IUmbracoVersion>();

        UmbfySubmissionResult result = await client.HeartbeatAsync(
                new UmbfyInstallationHeartbeatRequest
                {
                    UmbracoVersion = umbracoVersion?.SemanticVersion?.ToString(),
                    HubVersion = UmbfyPackageVersion.FromType(typeof(HubUmbfyPackage)),
                    Environment = scope.ServiceProvider.GetService<IHostEnvironment>()?.EnvironmentName ?? "Unknown",
                    Packages = registry.GetAll()
                        .Select(p => new UmbfyInstalledPackageDto
                        {
                            PackageId = p.Id,
                            Version = string.IsNullOrWhiteSpace(p.Version) ? "unknown" : p.Version,
                        })
                        .ToArray(),
                },
                cancellationToken)
            .ConfigureAwait(false);

        if (result.Mode == UmbfySubmissionMode.RemoteSubmitted)
        {
            _logger.LogDebug("Ecosystem heartbeat submitted installed package versions.");
        }
        else
        {
            _logger.LogDebug("Ecosystem heartbeat not submitted: {Message}", result.Message);
        }
    }
}
