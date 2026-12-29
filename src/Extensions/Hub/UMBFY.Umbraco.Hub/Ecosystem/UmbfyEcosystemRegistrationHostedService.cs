using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

/// <summary>
/// Loads the credentials of a site that connected earlier (ecosystem-install.json, never appsettings) at start-up.
/// It never registers: that happens when an administrator connects, see <see cref="UmbfyInstallationRegistrar"/>.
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
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "The UMBFY installation file could not be read; the site counts as not connected.");
        }
    }
}
